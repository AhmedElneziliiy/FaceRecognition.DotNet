using FaceRecognition.Core.Models;

namespace FaceRecognition.Core.Utils;

/// <summary>
/// Non-Maximum Suppression for removing duplicate/overlapping face detections
/// </summary>
public static class NMS
{
    /// <summary>
    /// Apply NMS to remove overlapping boxes
    /// </summary>
    /// <param name="detections">List of detected faces</param>
    /// <param name="iouThreshold">IoU threshold for suppression (default: 0.5)</param>
    /// <returns>Filtered list with duplicates removed</returns>
    public static List<FaceDetectionResult> Apply(List<FaceDetectionResult> detections, float iouThreshold = 0.5f)
    {
        if (detections.Count == 0)
            return detections;

        // Sort by detection score descending
        var sorted = detections.OrderByDescending(d => d.DetectionScore).ToList();
        var keep = new List<FaceDetectionResult>();

        while (sorted.Count > 0)
        {
            var current = sorted[0];
            keep.Add(current);
            sorted.RemoveAt(0);

            // Remove all boxes with high IoU with current box
            sorted = sorted.Where(box => ComputeIoU(current.BoundingBox, box.BoundingBox) <= iouThreshold).ToList();
        }

        return keep;
    }

    /// <summary>
    /// Compute Intersection over Union (IoU) between two bounding boxes
    /// </summary>
    private static float ComputeIoU(BoundingBox box1, BoundingBox box2)
    {
        // Intersection coordinates
        float x1 = Math.Max(box1.X1, box2.X1);
        float y1 = Math.Max(box1.Y1, box2.Y1);
        float x2 = Math.Min(box1.X2, box2.X2);
        float y2 = Math.Min(box1.Y2, box2.Y2);

        float intersectionWidth = Math.Max(0, x2 - x1 + 1);
        float intersectionHeight = Math.Max(0, y2 - y1 + 1);
        float intersectionArea = intersectionWidth * intersectionHeight;

        float union = box1.Area + box2.Area - intersectionArea + 1e-6f;

        return intersectionArea / union;
    }
}
