using FaceRecognition.Core.Configuration;
using FaceRecognition.Core.Detection;
using FaceRecognition.Core.Models;
using FaceRecognition.Core.Preprocessing;
using FaceRecognition.Core.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenCvSharp;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.PixelFormats;

namespace FaceRecognition.Core.Services;

/// <summary>
/// Main face verification service with robust fallback detection
/// Uses OpenCV DNN for detection and ONNX for recognition
/// </summary>
public class FaceVerificationService : IFaceVerificationService
{
    private readonly OnnxInferenceService _onnxService;
    private readonly OpenCvDnnDetector _dnnDetector;
    private readonly HaarCascadeDetector _haarDetector;
    private readonly LandmarkDetector _landmarkDetector;
    private readonly FaceRecognitionOptions _options;
    private readonly ILogger<FaceVerificationService> _logger;

    public FaceVerificationService(
        OnnxInferenceService onnxService,
        OpenCvDnnDetector dnnDetector,
        HaarCascadeDetector haarDetector,
        LandmarkDetector landmarkDetector,
        IOptions<FaceRecognitionOptions> options,
        ILogger<FaceVerificationService> logger)
    {
        _onnxService = onnxService;
        _dnnDetector = dnnDetector;
        _haarDetector = haarDetector;
        _landmarkDetector = landmarkDetector;
        _options = options.Value;
        _logger = logger;

        _logger.LogInformation("Using InsightFace recognition model (w600k_r50)");
    }

    public async Task<VerificationResult> VerifyAsync(byte[] image1Bytes, byte[] image2Bytes, CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            try
            {
                using var bgr1 = LoadImageFromBytes(image1Bytes);
                using var bgr2 = LoadImageFromBytes(image2Bytes);

                var (faces1, methods1) = DetectWithFallback(bgr1);
                var (faces2, methods2) = DetectWithFallback(bgr2);

                // Prepare result with details
                var result = new VerificationResult
                {
                    Details = new VerificationDetails
                    {
                        Threshold = _options.Thresholds.SimilarityPercent,
                        Image1 = new ImageDetails
                        {
                            FaceDetected = faces1.Count > 0,
                            AttemptedMethods = methods1
                        },
                        Image2 = new ImageDetails
                        {
                            FaceDetected = faces2.Count > 0,
                            AttemptedMethods = methods2
                        }
                    }
                };

                if (faces1.Count == 0 || faces2.Count == 0)
                {
                    result.Success = false;
                    result.Error = faces1.Count == 0 ? "No face detected in image 1" : "No face detected in image 2";
                    return result;
                }

                // Get biggest faces
                var face1 = faces1.OrderByDescending(f => f.BoundingBox.Area).First();
                var face2 = faces2.OrderByDescending(f => f.BoundingBox.Area).First();

                result.Details.Image1.BoundingBox = face1.BoundingBox;
                result.Details.Image1.DetectionMethod = face1.DetectionMethod;
                result.Details.Image2.BoundingBox = face2.BoundingBox;
                result.Details.Image2.DetectionMethod = face2.DetectionMethod;

                // Extract aligned faces and embeddings (BETTER THAN PYTHON)
                Mat? aligned1 = null;
                Mat? aligned2 = null;
                float[]? emb1 = null;
                float[]? emb2 = null;

                try
                {
                    // Align face 1 or use simple crop
                    if (_options.UseLandmarkAlignment && _landmarkDetector.IsAvailable)
                    {
                        var landmarks1 = _landmarkDetector.DetectLandmarks(bgr1, face1.BoundingBox);
                        if (landmarks1 != null)
                        {
                            var refPoints = LandmarkDetector.GetReferencePoints();
                            aligned1 = Utils.FaceAlignment.AlignFace(bgr1, landmarks1, refPoints);
                        }
                    }

                    if (aligned1 == null)
                    {
                        aligned1 = ExtractFaceCrop(bgr1, face1.BoundingBox);
                    }

                    // Align face 2 or use simple crop
                    if (_options.UseLandmarkAlignment && _landmarkDetector.IsAvailable)
                    {
                        var landmarks2 = _landmarkDetector.DetectLandmarks(bgr2, face2.BoundingBox);
                        if (landmarks2 != null)
                        {
                            var refPoints = LandmarkDetector.GetReferencePoints();
                            aligned2 = Utils.FaceAlignment.AlignFace(bgr2, landmarks2, refPoints);
                        }
                    }

                    if (aligned2 == null)
                    {
                        aligned2 = ExtractFaceCrop(bgr2, face2.BoundingBox);
                    }

                    // Extract embeddings using InsightFace model
                    if (_options.UseEnsembleEmbedding)
                    {
                        _logger.LogDebug("Using ensemble embeddings - InsightFace");
                        emb1 = _onnxService.GetEnsembleEmbedding(aligned1);
                        emb2 = _onnxService.GetEnsembleEmbedding(aligned2);
                    }
                    else
                    {
                        _logger.LogDebug("Using single embeddings - InsightFace (512-d)");
                        emb1 = _onnxService.GetEmbedding(aligned1, _options.EnhanceQuality);
                        emb2 = _onnxService.GetEmbedding(aligned2, _options.EnhanceQuality);
                    }

                    if (emb1 == null || emb2 == null)
                    {
                        result.Success = false;
                        result.Error = "Failed to extract embeddings";
                        return result;
                    }

                    // Calculate similarity
                    float cosineSim = EmbeddingHelpers.CosineSimilarity(emb1, emb2);
                    float simPercent = EmbeddingHelpers.SimilarityToPercent(cosineSim);

                    result.Success = true;
                    result.SimilarityPercent = MathF.Round(simPercent, 2);
                    result.SamePerson = simPercent >= _options.Thresholds.SimilarityPercent;
                    result.Details.RawCosineSimilarity = MathF.Round(cosineSim, 4);

                    return result;
                }
                finally
                {
                    aligned1?.Dispose();
                    aligned2?.Dispose();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during verification");
                return new VerificationResult
                {
                    Success = false,
                    Error = $"Exception: {ex.Message}"
                };
            }
        }, cancellationToken);
    }

    public async Task<EmbeddingResult> ExtractEmbeddingAsync(byte[] imageBytes, CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            try
            {
                using var bgr = LoadImageFromBytes(imageBytes);
                var (faces, attemptedMethods) = DetectWithFallback(bgr);

                if (faces.Count == 0)
                {
                    return new EmbeddingResult
                    {
                        Success = false,
                        ErrorMessage = "No face detected in image",
                        FaceCount = 0
                    };
                }

                if (faces.Count > 1)
                {
                    return new EmbeddingResult
                    {
                        Success = false,
                        ErrorMessage = $"Multiple faces detected ({faces.Count}). Please provide image with exactly one face.",
                        FaceCount = faces.Count
                    };
                }

                var face = faces[0];

                // Extract face crop
                Mat? alignedFace = null;
                try
                {
                    if (_options.UseLandmarkAlignment && _landmarkDetector.IsAvailable)
                    {
                        var landmarks = _landmarkDetector.DetectLandmarks(bgr, face.BoundingBox);
                        if (landmarks != null)
                        {
                            var refPoints = LandmarkDetector.GetReferencePoints();
                            alignedFace = Utils.FaceAlignment.AlignFace(bgr, landmarks, refPoints);
                        }
                    }

                    if (alignedFace == null)
                    {
                        var bbox = face.BoundingBox;
                        int x = (int)Math.Max(0, bbox.X1);
                        int y = (int)Math.Max(0, bbox.Y1);
                        int w = (int)Math.Min(bbox.Width, bgr.Width - x);
                        int h = (int)Math.Min(bbox.Height, bgr.Height - y);
                        alignedFace = new Mat(bgr, new Rect(x, y, w, h));
                    }

                    // Extract embedding
                    float[]? embedding;
                    if (_options.UseEnsembleEmbedding)
                    {
                        embedding = _onnxService.GetEnsembleEmbedding(alignedFace);
                    }
                    else
                    {
                        embedding = _onnxService.GetEmbedding(alignedFace, _options.EnhanceQuality);
                    }

                    if (embedding == null)
                    {
                        return new EmbeddingResult
                        {
                            Success = false,
                            ErrorMessage = "Failed to extract face embedding",
                            FaceCount = 1
                        };
                    }

                    return new EmbeddingResult
                    {
                        Success = true,
                        Embedding = embedding,
                        FaceCount = 1,
                        BoundingBox = face.BoundingBox,
                        DetectionMethod = face.DetectionMethod
                    };
                }
                finally
                {
                    alignedFace?.Dispose();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error extracting embedding");
                return new EmbeddingResult
                {
                    Success = false,
                    ErrorMessage = $"Exception: {ex.Message}"
                };
            }
        }, cancellationToken);
    }

    public SimilarityResult CompareSimilarity(float[] embedding1, float[] embedding2)
    {
        if (embedding1 == null || embedding2 == null)
        {
            throw new ArgumentNullException(embedding1 == null ? nameof(embedding1) : nameof(embedding2));
        }

        if (embedding1.Length != embedding2.Length)
        {
            throw new ArgumentException($"Embeddings must have the same length. Got {embedding1.Length} and {embedding2.Length}");
        }

        // Calculate cosine similarity
        double dot = 0, magA = 0, magB = 0;
        for (int i = 0; i < embedding1.Length; i++)
        {
            dot += embedding1[i] * embedding2[i];
            magA += embedding1[i] * embedding1[i];
            magB += embedding2[i] * embedding2[i];
        }

        double cosineSim = dot / (Math.Sqrt(magA) * Math.Sqrt(magB));
        double similarityPercent = (cosineSim + 1) * 50; // Convert from [-1,1] to [0,100]

        double threshold = _options.Thresholds.SimilarityPercent;
        bool isMatch = similarityPercent >= threshold;

        string matchLevel;
        if (similarityPercent >= 95) matchLevel = "Excellent";
        else if (similarityPercent >= 90) matchLevel = "Very Good";
        else if (similarityPercent >= threshold) matchLevel = "Good";
        else if (similarityPercent >= threshold - 10) matchLevel = "Fair";
        else matchLevel = "Poor";

        return new SimilarityResult
        {
            Similarity = Math.Round(similarityPercent, 2),
            IsMatch = isMatch,
            Threshold = threshold,
            MatchLevel = matchLevel
        };
    }

    public async Task<VerificationResult> VerifyAgainstEmbeddingAsync(byte[] liveImageBytes, float[] storedEmbedding, CancellationToken cancellationToken = default)
    {
        var extractResult = await ExtractEmbeddingAsync(liveImageBytes, cancellationToken);

        if (!extractResult.Success)
        {
            return new VerificationResult
            {
                Success = false,
                SamePerson = false,
                Error = extractResult.ErrorMessage,
                SimilarityPercent = 0
            };
        }

        var similarityResult = CompareSimilarity(extractResult.Embedding!, storedEmbedding);

        return new VerificationResult
        {
            Success = true,
            SamePerson = similarityResult.IsMatch,
            SimilarityPercent = (float)similarityResult.Similarity,
            Details = new VerificationDetails
            {
                Threshold = (float)similarityResult.Threshold,
                RawCosineSimilarity = (float)((similarityResult.Similarity / 50.0) - 1), // Convert back to [-1,1]
                Image1 = new ImageDetails
                {
                    FaceDetected = true,
                    BoundingBox = extractResult.BoundingBox,
                    DetectionMethod = extractResult.DetectionMethod
                },
                Image2 = new ImageDetails
                {
                    FaceDetected = true,
                    DetectionMethod = "stored-embedding"
                }
            }
        };
    }

    /// <summary>
    /// Robust face detection with multiple fallback strategies
    /// Uses OpenCV DNN (primary) and Haar Cascade (fallback)
    /// </summary>
    private (List<FaceDetectionResult> faces, List<string> attemptedMethods) DetectWithFallback(Mat bgr)
    {
        var attemptedMethods = new List<string>();

        // Step 1: Apply CLAHE preprocessing
        using var clahe = ImagePreprocessor.ApplyCLAHE(bgr);

        // Step 2: Try baseline OpenCV DNN detection (fast path)
        if (_dnnDetector.IsAvailable)
        {
            var faces = _dnnDetector.Detect(clahe, _options.Thresholds.BaseDetection);
            attemptedMethods.Add("opencv-dnn-baseline");

            if (faces.Count > 0)
            {
                _logger.LogDebug("Found {Count} faces with DNN baseline detection", faces.Count);
                return (faces, attemptedMethods);
            }
        }

        // Step 3: Multi-scale with gamma variants
        _logger.LogDebug("Baseline failed, trying multi-scale + gamma variants");
        var allFaces = new List<FaceDetectionResult>();

        float[] scales = [0.9f, 1.0f];

        foreach (var scale in scales)
        {
            using var scaled = scale == 1.0f ? clahe.Clone() : new Mat();

            if (scale != 1.0f)
                Cv2.Resize(clahe, scaled, new OpenCvSharp.Size(), scale, scale, InterpolationFlags.Cubic);

            // Try plain scaled image with DNN
            if (_dnnDetector.IsAvailable)
            {
                var facesPlain = _dnnDetector.Detect(scaled, _options.Thresholds.BaseDetection);
                attemptedMethods.Add($"opencv-dnn-scale-{scale:F1}");
                allFaces.AddRange(facesPlain);
            }

            // Try gamma variants
            var (darker, brighter) = ImagePreprocessor.CreateGammaVariants(scaled);
            using (darker)
            using (brighter)
            {
                if (_dnnDetector.IsAvailable)
                {
                    var facesDarker = _dnnDetector.Detect(darker, _options.Thresholds.FallbackDetection);
                    var facesBrighter = _dnnDetector.Detect(brighter, _options.Thresholds.FallbackDetection);

                    attemptedMethods.Add($"opencv-dnn-gamma-dark-{scale:F1}");
                    attemptedMethods.Add($"opencv-dnn-gamma-bright-{scale:F1}");

                    allFaces.AddRange(facesDarker);
                    allFaces.AddRange(facesBrighter);
                }
            }

            // If we found faces, no need to continue
            if (allFaces.Count > 0)
                break;
        }

        // Step 4: Optional upscaling (if enabled and no faces found yet)
        if (_options.EnableUpscaling && allFaces.Count == 0 && _dnnDetector.IsAvailable)
        {
            int maxDim = Math.Max(clahe.Width, clahe.Height);
            if (maxDim < _options.UpscaleMaxSide)
            {
                _logger.LogDebug("Trying upscaled detection");

                using var upscaled = new Mat();
                Cv2.Resize(clahe, upscaled, new OpenCvSharp.Size(), _options.UpscaleFactor, _options.UpscaleFactor, InterpolationFlags.Cubic);

                var facesUp = _dnnDetector.Detect(upscaled, _options.Thresholds.FallbackDetection);
                attemptedMethods.Add("opencv-dnn-upscale");
                allFaces.AddRange(facesUp);

                var (darkUp, brightUp) = ImagePreprocessor.CreateGammaVariants(upscaled);
                using (darkUp)
                using (brightUp)
                {
                    var facesDarkUp = _dnnDetector.Detect(darkUp, _options.Thresholds.FallbackDetection);
                    var facesBrightUp = _dnnDetector.Detect(brightUp, _options.Thresholds.FallbackDetection);

                    attemptedMethods.Add("opencv-dnn-upscale-gamma-dark");
                    attemptedMethods.Add("opencv-dnn-upscale-gamma-bright");

                    allFaces.AddRange(facesDarkUp);
                    allFaces.AddRange(facesBrightUp);
                }
            }
        }

        // Step 5: Fallback to Haar Cascade if DNN found nothing
        if (allFaces.Count == 0 && _haarDetector.IsAvailable)
        {
            _logger.LogDebug("DNN detection failed, trying Haar Cascade");
            var haarFaces = _haarDetector.Detect(clahe);
            attemptedMethods.Add("haar-cascade");
            allFaces.AddRange(haarFaces);
        }

        // Step 6: Apply NMS to remove duplicates
        if (allFaces.Count > 0)
        {
            var filtered = NMS.Apply(allFaces, _options.Thresholds.NmsIou);
            _logger.LogDebug("Found {Total} faces, after NMS: {Filtered}", allFaces.Count, filtered.Count);
            return (filtered, attemptedMethods);
        }

        _logger.LogWarning("No faces detected after all fallback attempts");
        return (new List<FaceDetectionResult>(), attemptedMethods);
    }

    /// <summary>
    /// Load image from bytes with EXIF orientation correction
    /// </summary>
    private Mat LoadImageFromBytes(byte[] imageBytes)
    {
        // Use ImageSharp to handle EXIF rotation
        using var image = Image.Load<Rgb24>(imageBytes);

        // Auto-orient based on EXIF
        image.Mutate(x => x.AutoOrient());

        // Convert to OpenCV Mat (BGR format)
        var mat = new Mat(image.Height, image.Width, MatType.CV_8UC3);

        image.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < accessor.Height; y++)
            {
                var pixelRow = accessor.GetRowSpan(y);
                for (int x = 0; x < accessor.Width; x++)
                {
                    var pixel = pixelRow[x];
                    // OpenCV uses BGR, ImageSharp uses RGB
                    mat.Set(y, x, new Vec3b(pixel.B, pixel.G, pixel.R));
                }
            }
        });

        return mat;
    }

    /// <summary>
    /// Extract face crop from image with bounds checking
    /// </summary>
    private Mat ExtractFaceCrop(Mat bgr, BoundingBox bbox)
    {
        int x = (int)Math.Max(0, bbox.X1);
        int y = (int)Math.Max(0, bbox.Y1);
        int w = (int)Math.Min(bbox.Width, bgr.Width - x);
        int h = (int)Math.Min(bbox.Height, bgr.Height - y);

        return new Mat(bgr, new Rect(x, y, w, h));
    }
}
