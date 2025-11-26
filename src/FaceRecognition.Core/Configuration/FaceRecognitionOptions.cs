namespace FaceRecognition.Core.Configuration;

/// <summary>
/// Configuration options for face recognition service
/// </summary>
public class FaceRecognitionOptions
{
    /// <summary>
    /// Path to the folder containing ONNX models (buffalo_l folder)
    /// </summary>
    public string ModelsPath { get; set; } = "Models/buffalo_l";

    /// <summary>
    /// Path to OpenCV DNN models (optional fallback detector)
    /// </summary>
    public string? OpenCvModelsPath { get; set; }

    /// <summary>
    /// Detection input size [width, height]. Default: [640, 640]
    /// </summary>
    public int[] DetectionSize { get; set; } = [640, 640];

    /// <summary>
    /// Threshold settings
    /// </summary>
    public ThresholdOptions Thresholds { get; set; } = new();

    /// <summary>
    /// Enable upscaling for small/difficult images (slower but more accurate)
    /// </summary>
    public bool EnableUpscaling { get; set; } = false;

    /// <summary>
    /// Upscale factor when EnableUpscaling is true
    /// </summary>
    public float UpscaleFactor { get; set; } = 1.3f;

    /// <summary>
    /// Maximum image dimension before upscaling is skipped
    /// </summary>
    public int UpscaleMaxSide { get; set; } = 1200;

    /// <summary>
    /// Use ensemble embedding extraction (3 variants averaged)
    /// WARNING: Can cause false positives with selfies - set to false for production
    /// </summary>
    public bool UseEnsembleEmbedding { get; set; } = false;

    /// <summary>
    /// Apply quality enhancement to face crops before embedding extraction
    /// </summary>
    public bool EnhanceQuality { get; set; } = true;

    /// <summary>
    /// Use landmark-based face alignment (true) or simple crop (false)
    /// Set to false to match Python's simpler approach
    /// </summary>
    public bool UseLandmarkAlignment { get; set; } = true;
}

public class ThresholdOptions
{
    /// <summary>
    /// Base detection threshold (stricter, faster). Default: 0.22
    /// </summary>
    public float BaseDetection { get; set; } = 0.22f;

    /// <summary>
    /// Fallback detection threshold (more permissive). Default: 0.18
    /// </summary>
    public float FallbackDetection { get; set; } = 0.18f;

    /// <summary>
    /// NMS (Non-Maximum Suppression) IoU threshold. Default: 0.50
    /// </summary>
    public float NmsIou { get; set; } = 0.50f;

    /// <summary>
    /// Similarity percentage threshold for face matching. Default: 85.0
    /// </summary>
    public float SimilarityPercent { get; set; } = 85.0f;
}
