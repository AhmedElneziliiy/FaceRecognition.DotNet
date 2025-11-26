using FaceRecognition.Core.Models;

namespace FaceRecognition.Core.Utils;

/// <summary>
/// Geometry and bounding box manipulation helpers
/// </summary>
public static class GeometryHelpers
{
    /// <summary>
    /// Expand bounding box by a factor while keeping it centered
    /// </summary>
    /// <param name="bbox">Original bounding box</param>
    /// <param name="imgWidth">Image width</param>
    /// <param name="imgHeight">Image height</param>
    /// <param name="factor">Expansion factor (default: 1.55)</param>
    /// <returns>Expanded bounding box clipped to image bounds</returns>
    public static BoundingBox ExpandBox(BoundingBox bbox, int imgWidth, int imgHeight, float factor = 1.55f)
    {
        float cx = (bbox.X1 + bbox.X2) / 2.0f;
        float cy = (bbox.Y1 + bbox.Y2) / 2.0f;
        float size = Math.Max(bbox.Width, bbox.Height) * factor;

        float nx1 = Math.Max(0, cx - size / 2.0f);
        float ny1 = Math.Max(0, cy - size / 2.0f);
        float nx2 = Math.Min(imgWidth - 1, cx + size / 2.0f);
        float ny2 = Math.Min(imgHeight - 1, cy + size / 2.0f);

        return new BoundingBox
        {
            X1 = nx1,
            Y1 = ny1,
            X2 = nx2,
            Y2 = ny2
        };
    }

    /// <summary>
    /// Offset bounding box coordinates (for mapping crop coordinates back to original image)
    /// </summary>
    public static BoundingBox OffsetBox(BoundingBox bbox, float offsetX, float offsetY)
    {
        return new BoundingBox
        {
            X1 = bbox.X1 + offsetX,
            Y1 = bbox.Y1 + offsetY,
            X2 = bbox.X2 + offsetX,
            Y2 = bbox.Y2 + offsetY
        };
    }

    /// <summary>
    /// Clip bounding box to image dimensions
    /// </summary>
    public static BoundingBox ClipToImage(BoundingBox bbox, int imgWidth, int imgHeight)
    {
        return new BoundingBox
        {
            X1 = Math.Max(0, Math.Min(bbox.X1, imgWidth - 1)),
            Y1 = Math.Max(0, Math.Min(bbox.Y1, imgHeight - 1)),
            X2 = Math.Max(0, Math.Min(bbox.X2, imgWidth - 1)),
            Y2 = Math.Max(0, Math.Min(bbox.Y2, imgHeight - 1))
        };
    }

    /// <summary>
    /// Check if bounding box is valid (positive width/height)
    /// </summary>
    public static bool IsValidBox(BoundingBox bbox)
    {
        return bbox.X2 > bbox.X1 && bbox.Y2 > bbox.Y1;
    }
}
