using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;
using FaceRecognition.Core.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace FaceRecognition.Core.Services;

/// <summary>
/// Handles ONNX model inference for face recognition (embeddings only)
/// Detection is now handled by OpenCV DNN / Haar
/// </summary>
public class OnnxInferenceService : IDisposable
{
    private readonly InferenceSession _recognitionSession;
    private readonly FaceRecognitionOptions _options;
    private readonly ILogger<OnnxInferenceService> _logger;
    private bool _disposed;

    public OnnxInferenceService(
        IOptions<FaceRecognitionOptions> options,
        ILogger<OnnxInferenceService> logger)
    {
        _options = options.Value;
        _logger = logger;

        var recognitionModelPath = Path.Combine(_options.ModelsPath, "w600k_r50.onnx");

        if (!File.Exists(recognitionModelPath))
            throw new FileNotFoundException($"Recognition model not found: {recognitionModelPath}");

        // Create session options (CPU)
        var sessionOptions = new SessionOptions
        {
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
        };

        _recognitionSession = new InferenceSession(recognitionModelPath, sessionOptions);
        _logger.LogInformation("ONNX recognition model loaded: {Path}", recognitionModelPath);
    }


    /// <summary>
    /// Extract face embedding from an aligned face (112x112 BGR)
    /// For best results, face should be pre-aligned using landmark-based transform
    /// </summary>
    /// <param name="alignedFace">Aligned face image (BGR, ideally 112x112)</param>
    /// <param name="enhanceQuality">Apply quality enhancement (sharpening)</param>
    /// <returns>512-dimensional normalized embedding</returns>
    public float[]? GetEmbedding(Mat alignedFace, bool enhanceQuality = false)
    {
        try
        {
            // Recognition model expects 112x112 input
            const int targetSize = 112;

            // Resize if not already 112x112
            using var resized = alignedFace.Size() == new Size(targetSize, targetSize)
                ? alignedFace.Clone()
                : new Mat();

            if (resized.Empty())
                Cv2.Resize(alignedFace, resized, new Size(targetSize, targetSize), interpolation: InterpolationFlags.Cubic);

            // Optional quality enhancement
            Mat processed = resized;
            if (enhanceQuality)
            {
                processed = EnhanceFaceQuality(resized);
            }

            try
            {
                // Convert to RGB
                using var rgb = new Mat();
                Cv2.CvtColor(processed, rgb, ColorConversionCodes.BGR2RGB);

                // Create input tensor [1, 3, 112, 112] in CHW format
                var inputTensor = new DenseTensor<float>(new[] { 1, 3, targetSize, targetSize });

                // InsightFace normalization: (pixel / 127.5) - 1.0
                // This maps [0, 255] → [-1, 1]
                for (int y = 0; y < targetSize; y++)
                {
                    for (int x = 0; x < targetSize; x++)
                    {
                        var pixel = rgb.At<Vec3b>(y, x);
                        inputTensor[0, 0, y, x] = (pixel.Item0 / 127.5f) - 1.0f; // R
                        inputTensor[0, 1, y, x] = (pixel.Item1 / 127.5f) - 1.0f; // G
                        inputTensor[0, 2, y, x] = (pixel.Item2 / 127.5f) - 1.0f; // B
                    }
                }

                // Run inference
                var inputs = new List<NamedOnnxValue>
                {
                    NamedOnnxValue.CreateFromTensor(_recognitionSession.InputNames[0], inputTensor)
                };

                using var results = _recognitionSession.Run(inputs);

                // Get embedding output
                var embeddingOutput = results.FirstOrDefault()?.AsTensor<float>().ToArray();

                if (embeddingOutput == null || embeddingOutput.Length == 0)
                {
                    _logger.LogWarning("No embedding output from recognition model");
                    return null;
                }

                // L2 normalize the embedding
                var normalized = Utils.EmbeddingHelpers.L2Normalize(embeddingOutput);
                _logger.LogDebug("Extracted {Length}-d embedding", normalized.Length);

                return normalized;
            }
            finally
            {
                if (enhanceQuality && processed != resized)
                    processed.Dispose();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extracting embedding");
            return null;
        }
    }

    /// <summary>
    /// Enhance face image quality before embedding extraction
    /// Applies adaptive sharpening and contrast enhancement
    /// </summary>
    private Mat EnhanceFaceQuality(Mat face)
    {
        // Convert to LAB color space for better quality enhancement
        using var lab = new Mat();
        Cv2.CvtColor(face, lab, ColorConversionCodes.BGR2Lab);

        // Split channels
        var channels = Cv2.Split(lab);
        var l = channels[0];
        var a = channels[1];
        var b = channels[2];

        try
        {
            // Apply adaptive histogram equalization to L channel (lightness)
            using var clahe = Cv2.CreateCLAHE(clipLimit: 2.0, tileGridSize: new Size(4, 4));
            clahe.Apply(l, l);

            // Merge back
            using var enhanced = new Mat();
            Cv2.Merge(new[] { l, a, b }, enhanced);

            // Convert back to BGR
            var result = new Mat();
            Cv2.CvtColor(enhanced, result, ColorConversionCodes.Lab2BGR);

            // Apply subtle sharpening using unsharp mask
            using var blurred = new Mat();
            Cv2.GaussianBlur(result, blurred, new Size(0, 0), 1.0);

            // Unsharp mask: original + amount * (original - blurred)
            const double amount = 0.5;
            Cv2.AddWeighted(result, 1.0 + amount, blurred, -amount, 0, result);

            return result;
        }
        finally
        {
            foreach (var ch in channels)
                ch.Dispose();
        }
    }

    /// <summary>
    /// Extract multiple embeddings using slight variations and average them
    /// This improves robustness and slightly increases accuracy
    /// </summary>
    /// <param name="alignedFace">Aligned face (112x112 BGR)</param>
    /// <returns>Averaged embedding</returns>
    public float[]? GetEnsembleEmbedding(Mat alignedFace)
    {
        var embeddings = new List<float[]>();

        // 1. Original
        var emb1 = GetEmbedding(alignedFace, enhanceQuality: false);
        if (emb1 != null) embeddings.Add(emb1);

        // 2. Enhanced quality
        var emb2 = GetEmbedding(alignedFace, enhanceQuality: true);
        if (emb2 != null) embeddings.Add(emb2);

        // 3. Slight horizontal flip (if face is symmetric enough)
        using var flipped = new Mat();
        Cv2.Flip(alignedFace, flipped, FlipMode.Y);
        var emb3 = GetEmbedding(flipped, enhanceQuality: false);
        if (emb3 != null) embeddings.Add(emb3);

        if (embeddings.Count == 0)
            return null;

        // Average all embeddings
        int dim = embeddings[0].Length;
        var averaged = new float[dim];

        for (int i = 0; i < dim; i++)
        {
            float sum = 0;
            foreach (var emb in embeddings)
                sum += emb[i];
            averaged[i] = sum / embeddings.Count;
        }

        // Re-normalize after averaging
        return Utils.EmbeddingHelpers.L2Normalize(averaged);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _recognitionSession?.Dispose();

        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
