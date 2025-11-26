using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;
using FaceRecognition.Core.Configuration;
using FaceRecognition.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FaceRecognition.Core.Detection;

/// <summary>
/// Facial landmark detector using InsightFace 2d106det model
/// Detects 106 2D facial landmarks (5 key points for alignment)
/// </summary>
public class LandmarkDetector : IDisposable
{
    private readonly InferenceSession? _session;
    private readonly ILogger<LandmarkDetector> _logger;
    private readonly bool _isAvailable;
    private bool _disposed;

    public bool IsAvailable => _isAvailable;

    // Standard reference landmarks for face alignment (112x112 face)
    // These are the ideal positions for 5 key points in aligned face
    private static readonly float[,] ReferencePoints = new float[,]
    {
        { 38.2946f, 51.6963f },  // Left eye
        { 73.5318f, 51.5014f },  // Right eye
        { 56.0252f, 71.7366f },  // Nose tip
        { 41.5493f, 92.3655f },  // Left mouth corner
        { 70.7299f, 92.2041f }   // Right mouth corner
    };

    public LandmarkDetector(IOptions<FaceRecognitionOptions> options, ILogger<LandmarkDetector> logger)
    {
        _logger = logger;

        try
        {
            var modelPath = Path.Combine(options.Value.ModelsPath, "2d106det.onnx");

            if (!File.Exists(modelPath))
            {
                _logger.LogWarning("Landmark model not found at {Path}. Alignment will not be available.", modelPath);
                _isAvailable = false;
                return;
            }

            var sessionOptions = new SessionOptions
            {
                ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
                GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
            };

            _session = new InferenceSession(modelPath, sessionOptions);
            _isAvailable = true;
            _logger.LogInformation("Landmark detector loaded from {Path}", modelPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load landmark detector");
            _isAvailable = false;
        }
    }

    /// <summary>
    /// Detect facial landmarks and return the 5 key points for alignment
    /// </summary>
    /// <param name="image">Full image (BGR)</param>
    /// <param name="bbox">Face bounding box</param>
    /// <returns>5 key points (left eye, right eye, nose, left mouth, right mouth) or null if failed</returns>
    public Point2f[]? DetectLandmarks(Mat image, BoundingBox bbox)
    {
        if (!_isAvailable || _session == null)
            return null;

        try
        {
            // Extract face region with some padding
            int x = (int)Math.Max(0, bbox.X1);
            int y = (int)Math.Max(0, bbox.Y1);
            int w = (int)Math.Min(bbox.Width, image.Width - x);
            int h = (int)Math.Min(bbox.Height, image.Height - y);

            using var faceCrop = new Mat(image, new Rect(x, y, w, h));

            // Resize to 192x192 (model input size)
            const int inputSize = 192;
            using var resized = new Mat();
            Cv2.Resize(faceCrop, resized, new Size(inputSize, inputSize));

            // Convert to RGB
            using var rgb = new Mat();
            Cv2.CvtColor(resized, rgb, ColorConversionCodes.BGR2RGB);

            // Create input tensor [1, 3, 192, 192] in CHW format
            var inputTensor = new DenseTensor<float>(new[] { 1, 3, inputSize, inputSize });

            // Normalize: (pixel / 127.5) - 1.0 (same as recognition)
            for (int py = 0; py < inputSize; py++)
            {
                for (int px = 0; px < inputSize; px++)
                {
                    var pixel = rgb.At<Vec3b>(py, px);
                    inputTensor[0, 0, py, px] = (pixel.Item0 / 127.5f) - 1.0f; // R
                    inputTensor[0, 1, py, px] = (pixel.Item1 / 127.5f) - 1.0f; // G
                    inputTensor[0, 2, py, px] = (pixel.Item2 / 127.5f) - 1.0f; // B
                }
            }

            // Run inference
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(_session.InputNames[0], inputTensor)
            };

            using var results = _session.Run(inputs);
            var output = results.FirstOrDefault()?.AsTensor<float>().ToArray();

            if (output == null || output.Length < 212) // 106 landmarks * 2 = 212
            {
                _logger.LogWarning("Invalid landmark output");
                return null;
            }

            // Extract the 5 key points (indices: 38, 88, 54, 76, 92 in 106-point model)
            // These correspond to: left eye, right eye, nose, left mouth, right mouth
            var keyIndices = new[] { 38, 88, 54, 76, 92 };
            var keyPoints = new Point2f[5];

            for (int i = 0; i < 5; i++)
            {
                int idx = keyIndices[i];
                // Landmarks are normalized to [0, 1] relative to the crop
                float normX = output[idx * 2];
                float normY = output[idx * 2 + 1];

                // Convert back to original image coordinates
                keyPoints[i] = new Point2f(
                    x + normX * w,
                    y + normY * h
                );
            }

            _logger.LogDebug("Detected 5 facial landmarks");
            return keyPoints;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting landmarks");
            return null;
        }
    }

    /// <summary>
    /// Get the standard reference points for face alignment (112x112)
    /// </summary>
    public static Point2f[] GetReferencePoints()
    {
        var points = new Point2f[5];
        for (int i = 0; i < 5; i++)
        {
            points[i] = new Point2f(ReferencePoints[i, 0], ReferencePoints[i, 1]);
        }
        return points;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _session?.Dispose();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
