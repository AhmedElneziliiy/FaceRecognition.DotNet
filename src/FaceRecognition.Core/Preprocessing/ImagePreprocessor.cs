using OpenCvSharp;

namespace FaceRecognition.Core.Preprocessing;

/// <summary>
/// Image preprocessing operations (CLAHE, Gamma correction, etc.)
/// </summary>
public class ImagePreprocessor
{
    /// <summary>
    /// Apply CLAHE (Contrast Limited Adaptive Histogram Equalization) on Y channel
    /// </summary>
    /// <param name="bgr">Input BGR image</param>
    /// <returns>Processed BGR image with enhanced contrast</returns>
    public static Mat ApplyCLAHE(Mat bgr)
    {
        // Convert BGR to YCrCb color space
        using var ycrcb = new Mat();
        Cv2.CvtColor(bgr, ycrcb, ColorConversionCodes.BGR2YCrCb);

        // Split channels
        var channels = Cv2.Split(ycrcb);
        var y = channels[0];
        var cr = channels[1];
        var cb = channels[2];

        // Apply CLAHE to Y channel
        using var clahe = Cv2.CreateCLAHE(clipLimit: 2.0, tileGridSize: new Size(8, 8));
        clahe.Apply(y, y);

        // Merge back
        Cv2.Merge(new[] { y, cr, cb }, ycrcb);

        // Convert back to BGR
        var result = new Mat();
        Cv2.CvtColor(ycrcb, result, ColorConversionCodes.YCrCb2BGR);

        // Cleanup
        foreach (var ch in channels) ch.Dispose();

        return result;
    }

    /// <summary>
    /// Apply gamma correction to image
    /// </summary>
    /// <param name="bgr">Input BGR image</param>
    /// <param name="gamma">Gamma value (< 1 = darker, > 1 = brighter)</param>
    /// <returns>Gamma-corrected image</returns>
    public static Mat ApplyGamma(Mat bgr, float gamma)
    {
        gamma = Math.Max(gamma, 1e-6f); // Avoid division by zero

        // Build lookup table
        byte[] lut = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            float normalized = i / 255.0f;
            float corrected = MathF.Pow(normalized, 1.0f / gamma);
            lut[i] = (byte)Math.Clamp(corrected * 255.0f, 0, 255);
        }

        // Apply LUT
        using var lutMat = new Mat(256, 1, MatType.CV_8UC1, lut);
        var result = new Mat();
        Cv2.LUT(bgr, lutMat, result);

        return result;
    }

    /// <summary>
    /// Calculate auto gamma value based on image brightness
    /// </summary>
    /// <param name="bgr">Input BGR image</param>
    /// <param name="lo">Lower bound for gamma (default: 0.7)</param>
    /// <param name="hi">Upper bound for gamma (default: 1.5)</param>
    /// <returns>Calculated gamma value</returns>
    public static float CalculateAutoGamma(Mat bgr, float lo = 0.7f, float hi = 1.5f)
    {
        using var gray = new Mat();
        Cv2.CvtColor(bgr, gray, ColorConversionCodes.BGR2GRAY);

        Scalar meanScalar = Cv2.Mean(gray);
        float mean = (float)(meanScalar.Val0 / 255.0);

        float gamma = 0.9f / Math.Max(mean, 1e-3f);
        return Math.Clamp(gamma, lo, hi);
    }

    /// <summary>
    /// Create two gamma-corrected variants (darker and brighter) for robust detection
    /// </summary>
    /// <param name="bgr">Input BGR image (should already have CLAHE applied)</param>
    /// <returns>Tuple of (darker variant, brighter variant)</returns>
    public static (Mat darker, Mat brighter) CreateGammaVariants(Mat bgr)
    {
        float autoGamma = CalculateAutoGamma(bgr);

        float gammaLow = Math.Max(0.6f, autoGamma * 0.8f);
        float gammaHigh = Math.Min(1.8f, autoGamma * 1.2f);

        var darker = ApplyGamma(bgr, gammaLow);
        var brighter = ApplyGamma(bgr, gammaHigh);

        return (darker, brighter);
    }

    /// <summary>
    /// Handle EXIF orientation (rotate images from phones/cameras)
    /// </summary>
    /// <param name="mat">Input image</param>
    /// <returns>Correctly oriented image</returns>
    public static Mat CorrectOrientation(Mat mat)
    {
        // Note: This is a simplified version. Full EXIF handling requires reading metadata
        // For now, this is a placeholder. In practice, you'd use SixLabors.ImageSharp
        // to read EXIF and apply rotation before converting to Mat
        return mat;
    }

    /// <summary>
    /// Resize image if needed for detection
    /// </summary>
    /// <param name="bgr">Input image</param>
    /// <param name="maxSide">Maximum dimension (default: 1280)</param>
    /// <returns>Resized image if too large, otherwise original</returns>
    public static Mat ResizeIfNeeded(Mat bgr, int maxSide = 1280)
    {
        int maxDim = Math.Max(bgr.Width, bgr.Height);
        if (maxDim <= maxSide)
            return bgr;

        float scale = (float)maxSide / maxDim;
        var newSize = new Size((int)(bgr.Width * scale), (int)(bgr.Height * scale));

        var resized = new Mat();
        Cv2.Resize(bgr, resized, newSize, interpolation: InterpolationFlags.Cubic);

        return resized;
    }
}
