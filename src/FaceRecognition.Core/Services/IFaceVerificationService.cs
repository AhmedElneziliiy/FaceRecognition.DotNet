using FaceRecognition.Core.Models;

namespace FaceRecognition.Core.Services;

/// <summary>
/// Face verification service interface
/// </summary>
public interface IFaceVerificationService
{
    /// <summary>
    /// Verify if two face images belong to the same person
    /// </summary>
    Task<VerificationResult> VerifyAsync(byte[] image1Bytes, byte[] image2Bytes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Extract face embedding from an image for storage
    /// </summary>
    /// <param name="imageBytes">Image bytes (JPG, PNG, etc.)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Result containing 512-dimensional embedding vector</returns>
    Task<EmbeddingResult> ExtractEmbeddingAsync(byte[] imageBytes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Compare two face embeddings and return similarity score
    /// </summary>
    /// <param name="embedding1">First face embedding (512 floats)</param>
    /// <param name="embedding2">Second face embedding (512 floats)</param>
    /// <returns>Similarity result with score (0-100) and match status</returns>
    SimilarityResult CompareSimilarity(float[] embedding1, float[] embedding2);

    /// <summary>
    /// Verify a live photo against a stored face embedding
    /// </summary>
    /// <param name="liveImageBytes">Live photo bytes</param>
    /// <param name="storedEmbedding">Previously extracted face embedding</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Verification result with similarity score and match status</returns>
    Task<VerificationResult> VerifyAgainstEmbeddingAsync(byte[] liveImageBytes, float[] storedEmbedding, CancellationToken cancellationToken = default);
}
