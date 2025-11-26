using OpenCvSharp;

namespace FaceRecognition.Core.Utils;

/// <summary>
/// Face alignment using similarity transform from detected landmarks
/// </summary>
public static class FaceAlignment
{
    /// <summary>
    /// Align face using similarity transform (rotation, scale, translation)
    /// This normalizes face pose to a standard position
    /// </summary>
    /// <param name="image">Source image (BGR)</param>
    /// <param name="landmarks">Detected facial landmarks (5 points)</param>
    /// <param name="referencePoints">Target reference points</param>
    /// <param name="outputSize">Output face size (default 112x112)</param>
    /// <returns>Aligned face crop</returns>
    public static Mat AlignFace(Mat image, Point2f[] landmarks, Point2f[] referencePoints, int outputSize = 112)
    {
        if (landmarks.Length != 5 || referencePoints.Length != 5)
            throw new ArgumentException("Requires exactly 5 landmarks");

        // Compute similarity transform matrix
        var transformMatrix = EstimateSimilarityTransform(landmarks, referencePoints);

        // Apply affine transformation
        var aligned = new Mat();
        Cv2.WarpAffine(image, aligned, transformMatrix, new Size(outputSize, outputSize),
            InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));

        return aligned;
    }

    /// <summary>
    /// Estimate similarity transform (scale + rotation + translation) from source to destination points
    /// Using least squares method
    /// </summary>
    private static Mat EstimateSimilarityTransform(Point2f[] src, Point2f[] dst)
    {
        // Use OpenCV's estimateAffinePartial2D which finds optimal similarity transform
        // This is better than full affine as it preserves angles (only scale, rotate, translate)
        var srcPoints = InputArray.Create(src);
        var dstPoints = InputArray.Create(dst);

        var matrix = Cv2.EstimateAffinePartial2D(srcPoints, dstPoints);

        if (matrix == null || matrix.Empty())
        {
            // Fallback to identity transform if estimation fails
            var translation = new Mat(2, 3, MatType.CV_64F);
            translation.At<double>(0, 0) = 1.0; translation.At<double>(0, 1) = 0.0; translation.At<double>(0, 2) = 0.0;
            translation.At<double>(1, 0) = 0.0; translation.At<double>(1, 1) = 1.0; translation.At<double>(1, 2) = 0.0;
            return translation;
        }

        return matrix;
    }

    /// <summary>
    /// Calculate face quality score based on alignment confidence
    /// Higher score = better quality/alignment
    /// </summary>
    /// <param name="landmarks">Detected landmarks</param>
    /// <returns>Quality score 0-1</returns>
    public static float CalculateAlignmentQuality(Point2f[] landmarks)
    {
        if (landmarks.Length != 5)
            return 0f;

        // Check if landmarks form a reasonable face shape
        var leftEye = landmarks[0];
        var rightEye = landmarks[1];
        var nose = landmarks[2];
        var leftMouth = landmarks[3];
        var rightMouth = landmarks[4];

        // Eye distance (should be reasonable)
        float eyeDist = (float)Point2f.Distance(leftEye, rightEye);
        if (eyeDist < 10f || eyeDist > 200f)
            return 0.3f; // Unusual eye distance

        // Nose should be between eyes (roughly)
        float noseX = nose.X;
        float eyeCenterX = (leftEye.X + rightEye.X) / 2f;
        float noseOffset = MathF.Abs(noseX - eyeCenterX) / eyeDist;
        if (noseOffset > 0.5f)
            return 0.5f; // Nose too far from center (strong head rotation)

        // Mouth should be below nose
        float mouthY = (leftMouth.Y + rightMouth.Y) / 2f;
        if (mouthY <= nose.Y)
            return 0.4f; // Inverted face or extreme pose

        // Mouth distance (should be similar to eye distance)
        float mouthDist = (float)Point2f.Distance(leftMouth, rightMouth);
        float mouthEyeRatio = mouthDist / eyeDist;
        if (mouthEyeRatio < 0.5f || mouthEyeRatio > 1.5f)
            return 0.6f; // Unusual mouth/eye ratio

        // Calculate symmetry score
        float leftSymmetry = MathF.Abs(leftEye.X - leftMouth.X);
        float rightSymmetry = MathF.Abs(rightEye.X - rightMouth.X);
        float maxSym = MathF.Max(leftSymmetry, rightSymmetry);
        float symmetryRatio = maxSym > 0 ? MathF.Min(leftSymmetry, rightSymmetry) / maxSym : 1.0f;

        // Good alignment: high symmetry, reasonable proportions
        return 0.7f + (symmetryRatio * 0.3f);
    }

    /// <summary>
    /// Calculate face blur score using Laplacian variance
    /// Higher score = sharper image
    /// </summary>
    /// <param name="faceCrop">Face image (BGR or grayscale)</param>
    /// <returns>Blur score (typically 0-500, higher = sharper)</returns>
    public static float CalculateBlurScore(Mat faceCrop)
    {
        using var gray = faceCrop.Channels() == 3
            ? faceCrop.CvtColor(ColorConversionCodes.BGR2GRAY)
            : faceCrop;

        using var laplacian = new Mat();
        Cv2.Laplacian(gray, laplacian, MatType.CV_64F);

        Cv2.MeanStdDev(laplacian, out _, out Scalar stddev);
        double variance = stddev.Val0 * stddev.Val0;

        return (float)variance;
    }

    /// <summary>
    /// Check if face quality is acceptable
    /// </summary>
    /// <param name="blurScore">Blur score from CalculateBlurScore</param>
    /// <param name="alignmentQuality">Alignment quality from CalculateAlignmentQuality</param>
    /// <returns>True if quality is acceptable</returns>
    public static bool IsGoodQuality(float blurScore, float alignmentQuality)
    {
        // Thresholds based on typical good quality faces
        const float minBlurScore = 50f;      // Reject very blurry faces
        const float minAlignmentQuality = 0.5f; // Reject extreme poses

        return blurScore >= minBlurScore && alignmentQuality >= minAlignmentQuality;
    }
}
