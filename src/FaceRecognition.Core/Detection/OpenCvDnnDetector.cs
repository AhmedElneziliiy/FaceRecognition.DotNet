using OpenCvSharp;
using OpenCvSharp.Dnn;
using FaceRecognition.Core.Configuration;
using FaceRecognition.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FaceRecognition.Core.Detection;

/// <summary>
/// OpenCV DNN-based face detector (Res10 SSD)
/// </summary>
public class OpenCvDnnDetector
{
    private readonly Net? _net;
    private readonly ILogger<OpenCvDnnDetector> _logger;
    private readonly bool _isAvailable;

    public bool IsAvailable => _isAvailable;

    public OpenCvDnnDetector(IOptions<FaceRecognitionOptions> options, ILogger<OpenCvDnnDetector> logger)
    {
        _logger = logger;

        var opencvPath = options.Value.OpenCvModelsPath ?? "Models/opencv";
        var prototxtPath = Path.Combine(opencvPath, "deploy.prototxt");
        var caffeModelPath = Path.Combine(opencvPath, "res10_300x300_ssd_iter_140000.caffemodel");

        if (!File.Exists(prototxtPath) || !File.Exists(caffeModelPath))
        {
            _logger.LogWarning("OpenCV DNN models not found at {Path}. Detector will not be available.", opencvPath);
            _isAvailable = false;
            return;
        }

        try
        {
            _net = CvDnn.ReadNetFromCaffe(prototxtPath, caffeModelPath);
            _isAvailable = true;
            _logger.LogInformation("OpenCV DNN detector loaded from {Path}", opencvPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load OpenCV DNN detector");
            _isAvailable = false;
        }
    }

    /// <summary>
    /// Detect faces using OpenCV DNN (Res10 SSD)
    /// </summary>
    public List<FaceDetectionResult> Detect(Mat image, float confidenceThreshold = 0.5f)
    {
        if (!_isAvailable || _net == null)
            return new List<FaceDetectionResult>();

        try
        {
            int h = image.Height;
            int w = image.Width;

            // Create blob from image (resize to 300x300, normalize)
            using var blob = CvDnn.BlobFromImage(
                image,
                scaleFactor: 1.0,
                size: new Size(300, 300),
                mean: new Scalar(104, 177, 123),
                swapRB: false,
                crop: false);

            _net.SetInput(blob);

            // Forward pass
            using var detections = _net.Forward();

            var results = new List<FaceDetectionResult>();

            // Parse detections: shape is [1, 1, num_detections, 7]
            // Each detection: [image_id, label, confidence, x1, y1, x2, y2]
            for (int i = 0; i < detections.Size(2); i++)
            {
                float confidence = detections.At<float>(0, 0, i, 2);

                if (confidence < confidenceThreshold)
                    continue;

                // Get bounding box coordinates (normalized to [0, 1])
                float x1 = detections.At<float>(0, 0, i, 3) * w;
                float y1 = detections.At<float>(0, 0, i, 4) * h;
                float x2 = detections.At<float>(0, 0, i, 5) * w;
                float y2 = detections.At<float>(0, 0, i, 6) * h;

                // Clip to image bounds
                x1 = Math.Max(0, Math.Min(x1, w - 1));
                y1 = Math.Max(0, Math.Min(y1, h - 1));
                x2 = Math.Max(0, Math.Min(x2, w - 1));
                y2 = Math.Max(0, Math.Min(y2, h - 1));

                // Validate box
                if (x2 <= x1 || y2 <= y1)
                    continue;

                results.Add(new FaceDetectionResult
                {
                    BoundingBox = new BoundingBox
                    {
                        X1 = x1,
                        Y1 = y1,
                        X2 = x2,
                        Y2 = y2
                    },
                    DetectionScore = confidence,
                    DetectionMethod = "opencv-dnn"
                });
            }

            _logger.LogDebug("OpenCV DNN detected {Count} faces", results.Count);
            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during OpenCV DNN detection");
            return new List<FaceDetectionResult>();
        }
    }
}
