# New Methods Guide - FaceRecognition.Core v1.1.0

## What's New

Version 1.1.0 adds three new methods specifically designed for attendance systems where you need to:
1. **Store face embeddings** in a database (during user enrollment)
2. **Compare live photos** against stored embeddings (during check-in/out)

## New Package Location

```
D:\PythonAPI_AI_Models\FaceRecognition.DotNet\src\FaceRecognition.Core\bin\Release\FaceRecognition.Core.1.1.0.nupkg
```

## Update Your Project

```bash
# Update to version 1.1.0
dotnet add package FaceRecognition.Core --version 1.1.0 --source "D:\PythonAPI_AI_Models\FaceRecognition.DotNet\src\FaceRecognition.Core\bin\Release"
```

## New Methods

### 1. ExtractEmbeddingAsync - Extract Face Embedding

Extracts a 512-dimensional face embedding vector from an image.

```csharp
Task<EmbeddingResult> ExtractEmbeddingAsync(
    byte[] imageBytes,
    CancellationToken cancellationToken = default);
```

**Returns:**
```csharp
public class EmbeddingResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public float[]? Embedding { get; set; }    // 512 floats (2048 bytes)
    public int FaceCount { get; set; }         // Should be 1
    public BoundingBox? BoundingBox { get; set; }
    public string? DetectionMethod { get; set; }
}
```

**Example - User Enrollment:**
```csharp
[HttpPost("enroll-face")]
public async Task<IActionResult> EnrollFace(int userId, IFormFile facePhoto)
{
    // Extract embedding from face photo
    using var ms = new MemoryStream();
    await facePhoto.CopyToAsync(ms);

    var result = await _faceService.ExtractEmbeddingAsync(ms.ToArray());

    if (!result.Success)
        return BadRequest(new { error = result.ErrorMessage });

    if (result.FaceCount != 1)
        return BadRequest(new { error = "Please upload a photo with exactly one face" });

    // Convert float[] to byte[] for database storage
    byte[] embeddingBytes = new byte[result.Embedding.Length * sizeof(float)];
    Buffer.BlockCopy(result.Embedding, 0, embeddingBytes, 0, embeddingBytes.Length);

    // Save to database
    var user = await _context.Users.FindAsync(userId);
    user.FaceEmbedding = embeddingBytes;
    user.FaceEnrolledAt = DateTime.UtcNow;
    await _context.SaveChangesAsync();

    return Ok(new { message = "Face enrolled successfully" });
}
```

### 2. CompareSimilarity - Compare Two Embeddings

Compares two face embeddings and returns similarity score (0-100).

```csharp
SimilarityResult CompareSimilarity(
    float[] embedding1,
    float[] embedding2);
```

**Returns:**
```csharp
public class SimilarityResult
{
    public double Similarity { get; set; }    // 0-100 (85+ = same person)
    public bool IsMatch { get; set; }         // Based on threshold
    public double Threshold { get; set; }     // Configured threshold (85.0)
    public string MatchLevel { get; set; }    // "Excellent", "Good", etc.
}
```

**Example - Manual Verification:**
```csharp
// Convert stored bytes back to float[]
float[] storedEmbedding = new float[user.FaceEmbedding.Length / sizeof(float)];
Buffer.BlockCopy(user.FaceEmbedding, 0, storedEmbedding, 0, user.FaceEmbedding.Length);

// Extract embedding from live photo
var liveResult = await _faceService.ExtractEmbeddingAsync(livePhotoBytes);

// Compare
var similarity = _faceService.CompareSimilarity(liveResult.Embedding, storedEmbedding);

if (similarity.IsMatch)
{
    Console.WriteLine($"Match! Similarity: {similarity.Similarity}% ({similarity.MatchLevel})");
}
else
{
    Console.WriteLine($"No match. Similarity: {similarity.Similarity}%");
}
```

### 3. VerifyAgainstEmbeddingAsync - Convenience Method

Combines extraction + comparison in one call.

```csharp
Task<VerificationResult> VerifyAgainstEmbeddingAsync(
    byte[] liveImageBytes,
    float[] storedEmbedding,
    CancellationToken cancellationToken = default);
```

**Returns:** Standard `VerificationResult` (same as `VerifyAsync`)

**Example - Check-In/Check-Out:**
```csharp
[HttpPost("checkin")]
public async Task<IActionResult> CheckIn(int userId, IFormFile livePhoto)
{
    var user = await _context.Users.FindAsync(userId);

    if (user.FaceEmbedding == null)
        return BadRequest(new { error = "User has not enrolled face" });

    // Convert stored embedding
    float[] storedEmbedding = new float[user.FaceEmbedding.Length / sizeof(float)];
    Buffer.BlockCopy(user.FaceEmbedding, 0, storedEmbedding, 0, user.FaceEmbedding.Length);

    // Get live photo bytes
    using var ms = new MemoryStream();
    await livePhoto.CopyToAsync(ms);

    // Verify face
    var result = await _faceService.VerifyAgainstEmbeddingAsync(
        ms.ToArray(),
        storedEmbedding);

    if (!result.Success)
        return BadRequest(new { error = result.Error });

    if (!result.SamePerson)
        return Unauthorized(new {
            error = "Face verification failed",
            similarity = result.SimilarityPercent
        });

    // Record check-in
    var attendance = new Attendance
    {
        UserId = userId,
        CheckInTime = DateTime.UtcNow,
        VerificationSimilarity = result.SimilarityPercent
    };
    _context.Attendances.Add(attendance);
    await _context.SaveChangesAsync();

    return Ok(new {
        message = "Check-in successful",
        similarity = result.SimilarityPercent
    });
}
```

## Database Schema Example

```sql
CREATE TABLE Users (
    Id INT PRIMARY KEY,
    Name NVARCHAR(100),
    Email NVARCHAR(100),
    FaceEmbedding VARBINARY(2048),  -- 512 floats * 4 bytes = 2048 bytes
    FaceEnrolledAt DATETIME2,
    -- other fields...
);

CREATE TABLE Attendances (
    Id INT PRIMARY KEY IDENTITY,
    UserId INT FOREIGN KEY REFERENCES Users(Id),
    CheckInTime DATETIME2,
    CheckOutTime DATETIME2 NULL,
    VerificationSimilarity FLOAT,
    -- other fields...
);
```

## Helper Functions

### Convert float[] to byte[] (for storage):
```csharp
public static byte[] FloatArrayToBytes(float[] floats)
{
    byte[] bytes = new byte[floats.Length * sizeof(float)];
    Buffer.BlockCopy(floats, 0, bytes, 0, bytes.Length);
    return bytes;
}
```

### Convert byte[] to float[] (for comparison):
```csharp
public static float[] BytesToFloatArray(byte[] bytes)
{
    float[] floats = new float[bytes.Length / sizeof(float)];
    Buffer.BlockCopy(bytes, 0, floats, 0, bytes.Length);
    return floats;
}
```

## Performance Notes

- **Embedding Size**: 512 floats = 2,048 bytes per user
- **Extraction Time**: ~100-300ms per image
- **Comparison Time**: <1ms (very fast!)
- **Storage**: Store embeddings in database, not original photos
- **Security**: Cannot reconstruct original photo from embedding

## Error Handling

```csharp
var result = await _faceService.ExtractEmbeddingAsync(imageBytes);

if (!result.Success)
{
    // Handle errors
    if (result.FaceCount == 0)
        return "No face detected - please provide clear face photo";
    else if (result.FaceCount > 1)
        return "Multiple faces detected - only one face allowed";
    else
        return result.ErrorMessage;
}

// Success - use result.Embedding
```

## Complete Enrollment + Verification Flow

### 1. Enrollment (Admin enrolls user)
```csharp
// Extract embedding from enrollment photo
var enrollResult = await _faceService.ExtractEmbeddingAsync(enrollPhotoBytes);

if (!enrollResult.Success || enrollResult.FaceCount != 1)
    return Error("Invalid photo");

// Store in database
user.FaceEmbedding = FloatArrayToBytes(enrollResult.Embedding);
await _context.SaveChangesAsync();
```

### 2. Verification (User checks in)
```csharp
// Load stored embedding
float[] storedEmbedding = BytesToFloatArray(user.FaceEmbedding);

// Verify against live photo
var verifyResult = await _faceService.VerifyAgainstEmbeddingAsync(
    livePhotoBytes,
    storedEmbedding);

if (verifyResult.SamePerson)
{
    // Success - record attendance
    RecordCheckIn(userId, verifyResult.SimilarityPercent);
}
else
{
    // Failed - log attempt
    LogFailedVerification(userId, verifyResult.SimilarityPercent);
}
```

## Troubleshooting

### "FaceCount is 0"
- Image is too dark/blurry
- No face visible in image
- Face is too small (< 50x50 pixels)

### "FaceCount is > 1"
- Multiple people in photo
- Background has face-like patterns
- Solution: Crop to single face before upload

### "Similarity too low for same person"
- Different lighting conditions
- Different angle/pose
- Person wearing glasses/mask
- Solution: Re-enroll or adjust threshold

### "Embeddings have different lengths"
- Using embeddings from different models
- Corrupted data
- Solution: Re-extract all embeddings

## Next Steps

Now you can:
1. Update your project to version 1.1.0
2. Implement enrollment endpoint using `ExtractEmbeddingAsync`
3. Implement check-in/out endpoints using `VerifyAgainstEmbeddingAsync`
4. Store embeddings in database (2KB per user)
5. Fast verification without re-processing stored photos
