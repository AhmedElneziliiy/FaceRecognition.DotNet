using OpenCvSharp;
using FaceRecognition.Core.Models;
using Microsoft.Extensions.Logging;

namespace FaceRecognition.Core.Detection;

/// <summary>
/// Haar Cascade face detector (fallback option)
/// </summary>
public class HaarCascadeDetector
{
    private readonly CascadeClassifier _cascade;
    private readonly ILogger<HaarCascadeDetector> _logger;
    private readonly bool _isAvailable;

    public bool IsAvailable => _isAvailable;

    public HaarCascadeDetector(ILogger<HaarCascadeDetector> logger)
    {
        _logger = logger;

        try
        {
            // Use built-in Haar cascade from OpenCV
            string cascadePath = Path.Combine(
                Path.GetDirectoryName(typeof(Cv2).Assembly.Location) ?? "",
                "haarcascade_frontalface_default.xml");

            _cascade = new CascadeClassifier(cascadePath);

            if (_cascade.Empty())
            {
                _logger.LogWarning("Haar cascade not loaded");
                _isAvailable = false;
            }
            else
            {
                _isAvailable = true;
                _logger.LogInformation("Haar cascade detector loaded successfully");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load Haar cascade");
            _cascade = new CascadeClassifier();
            _isAvailable = false;
        }
    }

    /// <summary>
    /// Detect faces using Haar Cascade
    /// </summary>
    public List<FaceDetectionResult> Detect(Mat image)
    {
        if (!_isAvailable || _cascade.Empty())
            return new List<FaceDetectionResult>();

        try
        {
            using var gray = new Mat();
            Cv2.CvtColor(image, gray, ColorConversionCodes.BGR2GRAY);

            var rects = _cascade.DetectMultiScale(
                gray,
                scaleFactor: 1.1,
                minNeighbors: 4,
                flags: HaarDetectionTypes.ScaleImage,
                minSize: new Size(80, 80));

            var results = new List<FaceDetectionResult>();

            foreach (var rect in rects)
            {
                results.Add(new FaceDetectionResult
                {
                    BoundingBox = new BoundingBox
                    {
                        X1 = rect.X,
                        Y1 = rect.Y,
                        X2 = rect.X + rect.Width,
                        Y2 = rect.Y + rect.Height
                    },
                    DetectionScore = 1.0f, // Haar doesn't provide confidence
                    DetectionMethod = "haar"
                });
            }

            _logger.LogDebug("Haar cascade detected {Count} faces", results.Count);
            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during Haar cascade detection");
            return new List<FaceDetectionResult>();
        }
    }
}
