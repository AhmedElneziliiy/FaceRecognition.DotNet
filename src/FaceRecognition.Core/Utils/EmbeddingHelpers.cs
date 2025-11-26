namespace FaceRecognition.Core.Utils;

/// <summary>
/// Helpers for face embedding operations (normalization, similarity)
/// </summary>
public static class EmbeddingHelpers
{
    /// <summary>
    /// L2 normalize a vector (make it unit length)
    /// </summary>
    public static float[] L2Normalize(float[] vector)
    {
        float sum = 0;
        for (int i = 0; i < vector.Length; i++)
        {
            sum += vector[i] * vector[i];
        }

        float norm = MathF.Sqrt(sum);
        if (norm < 1e-12f) // Avoid division by zero
            return vector;

        float[] normalized = new float[vector.Length];
        for (int i = 0; i < vector.Length; i++)
        {
            normalized[i] = vector[i] / norm;
        }

        return normalized;
    }

    /// <summary>
    /// Compute cosine similarity between two L2-normalized embeddings
    /// </summary>
    /// <param name="embedding1">First embedding (should be L2 normalized)</param>
    /// <param name="embedding2">Second embedding (should be L2 normalized)</param>
    /// <returns>Cosine similarity in range [-1, 1]</returns>
    public static float CosineSimilarity(float[] embedding1, float[] embedding2)
    {
        if (embedding1.Length != embedding2.Length)
            throw new ArgumentException("Embeddings must have the same length");

        float dotProduct = 0;
        for (int i = 0; i < embedding1.Length; i++)
        {
            dotProduct += embedding1[i] * embedding2[i];
        }

        return dotProduct;
    }

    /// <summary>
    /// Convert cosine similarity [-1, 1] to percentage [0, 100]
    /// </summary>
    public static float SimilarityToPercent(float cosineSim)
    {
        return (cosineSim + 1) / 2.0f * 100.0f;
    }

    /// <summary>
    /// Convert percentage [0, 100] to cosine similarity [-1, 1]
    /// </summary>
    public static float PercentToSimilarity(float percent)
    {
        return (percent / 100.0f) * 2.0f - 1.0f;
    }
}
