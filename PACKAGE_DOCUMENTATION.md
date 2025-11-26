# FaceRecognition.Core Package Documentation

## Package Overview

**Package Name:** FaceRecognition.Core
**Version:** 1.1.0
**Target Framework:** .NET 8.0
**Purpose:** Face verification and recognition using InsightFace deep learning models

This package provides face detection, recognition, and verification services for .NET applications. It's designed for attendance systems, access control, identity verification, and any application that needs to verify if two face photos belong to the same person.

---

## Table of Contents

1. [What This Package Does](#what-this-package-does)
2. [Core Services](#core-services)
3. [Available Methods](#available-methods)
4. [Use Cases](#use-cases)
5. [Installation & Setup](#installation--setup)
6. [Configuration Options](#configuration-options)
7. [Models Required](#models-required)
8. [Performance Characteristics](#performance-characteristics)
9. [Examples](#examples)

---

## What This Package Does

### Primary Capabilities

1. **Face Detection** - Automatically detects faces in images with high accuracy
2. **Face Recognition** - Extracts unique facial features (embeddings) from detected faces
3. **Face Verification** - Determines if two face photos belong to the same person
4. **Embedding Extraction** - Generates compact 512-dimensional vectors representing faces
5. **Similarity Comparison** - Compares face embeddings to calculate similarity scores

### Key Features

✅ **High Accuracy** - Uses state-of-the-art InsightFace models (same as Python implementation)
✅ **Fast Performance** - Optimized ONNX runtime for efficient CPU inference
✅ **Robust Detection** - Multi-stage detection pipeline handles difficult lighting/angles
✅ **Database-Friendly** - Store face embeddings (~2KB) instead of full images
✅ **Production Ready** - Comprehensive error handling and logging
✅ **Easy Integration** - Simple dependency injection setup

---

## Core Services

### 1. IFaceVerificationService

The main service interface that provides all face recognition functionality.

**Interface:** `FaceRecognition.Core.Services.IFaceVerificationService`

**Registered as:** Singleton (loads models once at startup)

**Methods:** 4 public methods for different verification scenarios

---

## Available Methods

### Method 1: VerifyAsync - Compare Two Images

**Purpose:** Verify if two face images belong to the same person

```csharp
Task<VerificationResult> VerifyAsync(
    byte[] image1Bytes,
    byte[] image2Bytes,
    CancellationToken cancellationToken = default)
```

**Parameters:**
- `image1Bytes` - First image as byte array (JPG, PNG, BMP, etc.)
- `image2Bytes` - Second image as byte array
- `cancellationToken` - Optional cancellation token

**Returns:** `VerificationResult`
```csharp
{
    bool Success;                // Whether operation succeeded
    string Error;                // Error message if failed
    bool SamePerson;             // True if same person (similarity >= threshold)
    float SimilarityPercent;     // Similarity score (0-100)
    VerificationDetails Details; // Additional info (bounding boxes, methods used)
}
```

**Use Case:** Direct comparison when you don't need to store embeddings
- Photo upload comparison
- One-time verification
- Ad-hoc identity checks

**Example:**
```csharp
var result = await _faceService.VerifyAsync(photo1Bytes, photo2Bytes);
if (result.SamePerson)
    Console.WriteLine($"Same person! Similarity: {result.SimilarityPercent}%");
```

---

### Method 2: ExtractEmbeddingAsync - Extract Face Embedding

**Purpose:** Extract a face embedding (feature vector) from an image for storage

```csharp
Task<EmbeddingResult> ExtractEmbeddingAsync(
    byte[] imageBytes,
    CancellationToken cancellationToken = default)
```

**Parameters:**
- `imageBytes` - Image as byte array
- `cancellationToken` - Optional cancellation token

**Returns:** `EmbeddingResult`
```csharp
{
    bool Success;                // Whether operation succeeded
    string ErrorMessage;         // Error message if failed
    float[] Embedding;           // 512-dimensional face embedding
    int FaceCount;               // Number of faces detected (should be 1)
    BoundingBox BoundingBox;     // Face location in image
    string DetectionMethod;      // Detection method used
}
```

**Use Case:** User enrollment - extract embedding once and store in database
- Employee registration
- Student enrollment
- Member registration
- Creating face database

**Example:**
```csharp
var result = await _faceService.ExtractEmbeddingAsync(photoBytes);

if (result.Success && result.FaceCount == 1)
{
    // Convert to bytes for database storage
    byte[] embeddingBytes = new byte[result.Embedding.Length * 4];
    Buffer.BlockCopy(result.Embedding, 0, embeddingBytes, 0, embeddingBytes.Length);

    user.FaceEmbedding = embeddingBytes; // Store in database (2048 bytes)
    await SaveToDatabase(user);
}
```

---

### Method 3: CompareSimilarity - Compare Two Embeddings

**Purpose:** Compare two pre-extracted face embeddings

```csharp
SimilarityResult CompareSimilarity(
    float[] embedding1,
    float[] embedding2)
```

**Parameters:**
- `embedding1` - First face embedding (512 floats)
- `embedding2` - Second face embedding (512 floats)

**Returns:** `SimilarityResult`
```csharp
{
    double Similarity;    // Similarity score (0-100)
    bool IsMatch;         // True if >= threshold
    double Threshold;     // Configured threshold (default 85.0)
    string MatchLevel;    // "Excellent", "Very Good", "Good", "Fair", "Poor"
}
```

**Use Case:** Fast comparison when both embeddings are already extracted
- Searching through database of faces
- Batch verification
- Real-time matching against multiple stored faces
- Performance-critical scenarios

**Performance:** <1ms (extremely fast!)

**Example:**
```csharp
// Load stored embedding from database
float[] storedEmbedding = BytesToFloatArray(user.FaceEmbedding);

// Extract embedding from new photo
var extractResult = await _faceService.ExtractEmbeddingAsync(newPhotoBytes);

// Compare
var similarity = _faceService.CompareSimilarity(
    extractResult.Embedding,
    storedEmbedding);

if (similarity.IsMatch)
    Console.WriteLine($"{similarity.MatchLevel} match at {similarity.Similarity}%");
```

---

### Method 4: VerifyAgainstEmbeddingAsync - Verify Against Stored Embedding

**Purpose:** Verify a live photo against a pre-stored face embedding

```csharp
Task<VerificationResult> VerifyAgainstEmbeddingAsync(
    byte[] liveImageBytes,
    float[] storedEmbedding,
    CancellationToken cancellationToken = default)
```

**Parameters:**
- `liveImageBytes` - Live photo as byte array
- `storedEmbedding` - Previously extracted face embedding (512 floats)
- `cancellationToken` - Optional cancellation token

**Returns:** `VerificationResult` (same as VerifyAsync)

**Use Case:** User verification when you have stored embeddings
- Employee check-in/check-out
- Student attendance
- Access control
- Identity verification at login

**Advantage:** Only processes live photo (stored embedding already computed)

**Example:**
```csharp
// Load from database
float[] storedEmbedding = BytesToFloatArray(user.FaceEmbedding);

// Verify check-in photo
var result = await _faceService.VerifyAgainstEmbeddingAsync(
    checkInPhotoBytes,
    storedEmbedding);

if (result.SamePerson)
{
    RecordAttendance(userId, result.SimilarityPercent);
}
else
{
    LogFailedAttempt(userId, result.SimilarityPercent);
}
```

---

## Use Cases

### Use Case 1: Attendance System

**Scenario:** Track employee/student attendance using face recognition

**Flow:**
1. **Enrollment Phase** (once per user)
   ```csharp
   var enrollResult = await _faceService.ExtractEmbeddingAsync(enrollPhoto);
   user.FaceEmbedding = FloatArrayToBytes(enrollResult.Embedding);
   await SaveToDatabase(user);
   ```

2. **Check-In Phase** (daily)
   ```csharp
   var storedEmbedding = BytesToFloatArray(user.FaceEmbedding);
   var result = await _faceService.VerifyAgainstEmbeddingAsync(
       checkInPhoto, storedEmbedding);

   if (result.SamePerson)
       RecordCheckIn(userId, DateTime.Now, result.SimilarityPercent);
   ```

**Benefits:**
- Fast verification (<300ms)
- Small storage (2KB per user)
- High accuracy (85%+ threshold)

---

### Use Case 2: Access Control

**Scenario:** Grant building/room access based on face recognition

**Flow:**
1. **User Registration**
   ```csharp
   var result = await _faceService.ExtractEmbeddingAsync(idPhoto);
   accessCard.FaceEmbedding = FloatArrayToBytes(result.Embedding);
   ```

2. **Access Request**
   ```csharp
   var storedEmbedding = BytesToFloatArray(accessCard.FaceEmbedding);
   var verification = await _faceService.VerifyAgainstEmbeddingAsync(
       cameraPhoto, storedEmbedding);

   if (verification.SamePerson && verification.SimilarityPercent >= 90)
       UnlockDoor();
   ```

---

### Use Case 3: Identity Verification

**Scenario:** Verify user identity during sensitive operations

**Flow:**
```csharp
// User uploads selfie during account creation
var enrollResult = await _faceService.ExtractEmbeddingAsync(selfie);
account.FaceEmbedding = FloatArrayToBytes(enrollResult.Embedding);

// Later: Verify during password reset
var storedEmbedding = BytesToFloatArray(account.FaceEmbedding);
var verifyResult = await _faceService.VerifyAgainstEmbeddingAsync(
    livePhoto, storedEmbedding);

if (verifyResult.SamePerson)
    AllowPasswordReset();
```

---

### Use Case 4: Duplicate Detection

**Scenario:** Prevent duplicate user registrations

**Flow:**
```csharp
// Extract embedding from new registration photo
var newEmbedding = await _faceService.ExtractEmbeddingAsync(registrationPhoto);

// Search through all existing users
foreach (var existingUser in allUsers)
{
    var existingEmbedding = BytesToFloatArray(existingUser.FaceEmbedding);
    var similarity = _faceService.CompareSimilarity(
        newEmbedding.Embedding, existingEmbedding);

    if (similarity.Similarity >= 95) // Very high threshold for duplicates
    {
        return Error("This person is already registered");
    }
}
```

---

## Installation & Setup

### Step 1: Install Package

```bash
# Local NuGet package
dotnet add package FaceRecognition.Core --version 1.1.0 \
  --source "D:\PythonAPI_AI_Models\FaceRecognition.DotNet\src\FaceRecognition.Core\bin\Release"

# Or use project reference
dotnet add reference path/to/FaceRecognition.Core.csproj
```

### Step 2: Configure appsettings.json

```json
{
  "FaceRecognition": {
    "ModelsPath": "C:\\Models\\buffalo_l",
    "OpenCvModelsPath": "C:\\Models\\opencv",
    "EnableUpscaling": false,
    "UseEnsembleEmbedding": false,
    "EnhanceQuality": false,
    "UseLandmarkAlignment": false,
    "Thresholds": {
      "BaseDetection": 0.5,
      "SimilarityPercent": 85.0
    }
  }
}
```

### Step 3: Register Services in Program.cs

```csharp
using FaceRecognition.Core;
using FaceRecognition.Core.Configuration;

var builder = WebApplication.CreateBuilder(args);

// Register FaceRecognition services
builder.Services.Configure<FaceRecognitionOptions>(
    builder.Configuration.GetSection("FaceRecognition"));
builder.Services.AddFaceRecognition();

var app = builder.Build();
app.Run();
```

### Step 4: Inject and Use in Your Code

```csharp
using FaceRecognition.Core.Services;

public class MyController : ControllerBase
{
    private readonly IFaceVerificationService _faceService;

    public MyController(IFaceVerificationService faceService)
    {
        _faceService = faceService;
    }

    // Use the service methods...
}
```

---

## Configuration Options

### Core Paths

| Option | Type | Required | Description |
|--------|------|----------|-------------|
| `ModelsPath` | string | ✅ Yes | Path to folder containing InsightFace ONNX models |
| `OpenCvModelsPath` | string | ❌ No | Path to OpenCV models (optional fallback detector) |

### Detection Settings

| Option | Type | Default | Description |
|--------|------|---------|-------------|
| `Thresholds.BaseDetection` | float | 0.5 | Face detection confidence threshold (0-1) |
| `Thresholds.SimilarityPercent` | float | 85.0 | Minimum similarity % to consider faces as same person |
| `EnableUpscaling` | bool | false | Enable upscaling for small faces (slower) |

### Processing Options

| Option | Type | Default | Description |
|--------|------|---------|-------------|
| `UseEnsembleEmbedding` | bool | false | Use ensemble averaging (can cause false positives) |
| `EnhanceQuality` | bool | false | Apply quality enhancement to face crops |
| `UseLandmarkAlignment` | bool | false | Use landmark-based alignment vs simple crop |

**Recommended for production:** Keep all processing options as `false` to match Python behavior.

---

## Models Required

### Required Models (InsightFace)

Place these in the folder specified by `ModelsPath`:

| File | Size | Purpose | Required |
|------|------|---------|----------|
| `w600k_r50.onnx` | 180 MB | Face recognition (generates embeddings) | ✅ Yes |
| `det_10g.onnx` | 17 MB | Face detection | ✅ Yes |
| `2d106det.onnx` | 5 MB | Landmark detection (optional) | ❌ No |

### Optional Models (OpenCV - Fallback)

Place these in the folder specified by `OpenCvModelsPath`:

| File | Size | Purpose |
|------|------|---------|
| `res10_300x300_ssd_iter_140000.caffemodel` | 5 MB | OpenCV DNN detector |
| `deploy.prototxt` | 28 KB | OpenCV DNN config |
| `haarcascade_frontalface_default.xml` | 907 KB | Haar cascade detector |

**Total Storage:** ~200 MB for core functionality

---

## Performance Characteristics

### Speed Benchmarks (CPU - Intel i7)

| Operation | Time | Notes |
|-----------|------|-------|
| Face Detection | 100-300ms | Per image |
| Embedding Extraction | 50-100ms | Per detected face |
| Full VerifyAsync | 200-800ms | Two images |
| CompareSimilarity | <1ms | Comparing embeddings only |
| VerifyAgainstEmbedding | 150-400ms | One image + comparison |

### Memory Usage

| Component | Memory |
|-----------|--------|
| Models (loaded at startup) | ~200 MB |
| Per-request overhead | 10-50 MB |
| Embedding storage | 2 KB per user |

### Accuracy

| Metric | Value |
|--------|-------|
| False Acceptance Rate (FAR) | <0.1% at 85% threshold |
| False Rejection Rate (FRR) | <2% at 85% threshold |
| Recommended threshold | 85-90% for production |

---

## Examples

### Example 1: User Enrollment API

```csharp
[HttpPost("api/users/{userId}/enroll-face")]
public async Task<IActionResult> EnrollFace(int userId, IFormFile photo)
{
    // Validate file
    if (photo == null || photo.Length == 0)
        return BadRequest("No photo provided");

    // Read photo bytes
    using var ms = new MemoryStream();
    await photo.CopyToAsync(ms);
    byte[] photoBytes = ms.ToArray();

    // Extract embedding
    var result = await _faceService.ExtractEmbeddingAsync(photoBytes);

    // Validate result
    if (!result.Success)
        return BadRequest(new { error = result.ErrorMessage });

    if (result.FaceCount == 0)
        return BadRequest(new { error = "No face detected in photo" });

    if (result.FaceCount > 1)
        return BadRequest(new { error = "Multiple faces detected. Please upload photo with single face." });

    // Convert to bytes for storage
    byte[] embeddingBytes = new byte[result.Embedding.Length * sizeof(float)];
    Buffer.BlockCopy(result.Embedding, 0, embeddingBytes, 0, embeddingBytes.Length);

    // Save to database
    var user = await _context.Users.FindAsync(userId);
    user.FaceEmbedding = embeddingBytes;
    user.FaceEnrolledAt = DateTime.UtcNow;
    await _context.SaveChangesAsync();

    return Ok(new {
        message = "Face enrolled successfully",
        embeddingSize = embeddingBytes.Length
    });
}
```

### Example 2: Check-In API

```csharp
[HttpPost("api/attendance/checkin")]
public async Task<IActionResult> CheckIn(int userId, IFormFile livePhoto)
{
    // Load user
    var user = await _context.Users.FindAsync(userId);
    if (user?.FaceEmbedding == null)
        return BadRequest("User has not enrolled face");

    // Convert stored embedding
    float[] storedEmbedding = new float[user.FaceEmbedding.Length / sizeof(float)];
    Buffer.BlockCopy(user.FaceEmbedding, 0, storedEmbedding, 0, user.FaceEmbedding.Length);

    // Read live photo
    using var ms = new MemoryStream();
    await livePhoto.CopyToAsync(ms);

    // Verify face
    var result = await _faceService.VerifyAgainstEmbeddingAsync(
        ms.ToArray(),
        storedEmbedding);

    // Check result
    if (!result.Success)
        return BadRequest(new { error = result.Error });

    if (!result.SamePerson)
    {
        await LogFailedAttempt(userId, result.SimilarityPercent);
        return Unauthorized(new {
            error = "Face verification failed",
            similarity = result.SimilarityPercent
        });
    }

    // Record attendance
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
        time = attendance.CheckInTime,
        similarity = result.SimilarityPercent
    });
}
```

### Example 3: Search for User by Face

```csharp
[HttpPost("api/users/search-by-face")]
public async Task<IActionResult> SearchByFace(IFormFile photo)
{
    // Extract embedding from search photo
    var searchResult = await _faceService.ExtractEmbeddingAsync(
        await GetPhotoBytes(photo));

    if (!searchResult.Success || searchResult.FaceCount != 1)
        return BadRequest("Invalid photo");

    // Load all users with face embeddings
    var users = await _context.Users
        .Where(u => u.FaceEmbedding != null)
        .ToListAsync();

    // Find best match
    var matches = new List<(User user, double similarity)>();

    foreach (var user in users)
    {
        float[] userEmbedding = BytesToFloatArray(user.FaceEmbedding);
        var similarity = _faceService.CompareSimilarity(
            searchResult.Embedding, userEmbedding);

        if (similarity.Similarity >= 85)
        {
            matches.Add((user, similarity.Similarity));
        }
    }

    // Sort by similarity
    var topMatch = matches.OrderByDescending(m => m.similarity).FirstOrDefault();

    if (topMatch.user != null)
    {
        return Ok(new {
            userId = topMatch.user.Id,
            name = topMatch.user.Name,
            similarity = topMatch.similarity
        });
    }

    return NotFound("No matching user found");
}
```

### Helper Functions

```csharp
// Convert float[] to byte[] for database storage
public static byte[] FloatArrayToBytes(float[] floats)
{
    byte[] bytes = new byte[floats.Length * sizeof(float)];
    Buffer.BlockCopy(floats, 0, bytes, 0, bytes.Length);
    return bytes;
}

// Convert byte[] to float[] for comparison
public static float[] BytesToFloatArray(byte[] bytes)
{
    float[] floats = new float[bytes.Length / sizeof(float)];
    Buffer.BlockCopy(bytes, 0, floats, 0, bytes.Length);
    return floats;
}

// Read photo from IFormFile
private async Task<byte[]> GetPhotoBytes(IFormFile file)
{
    using var ms = new MemoryStream();
    await file.CopyToAsync(ms);
    return ms.ToArray();
}
```

---

## Summary

### What This Package Provides

✅ **4 Main Methods** for different verification scenarios
✅ **Flexible Options** - Direct comparison, embedding storage, or hybrid
✅ **High Performance** - Optimized for production use
✅ **Easy Integration** - Simple DI setup
✅ **Production Ready** - Comprehensive error handling

### Best Practices

1. **Use ExtractEmbeddingAsync** during user enrollment
2. **Store embeddings in database** (2KB per user)
3. **Use VerifyAgainstEmbeddingAsync** for daily verification
4. **Set threshold to 85-90%** for production
5. **Log all verification attempts** for audit trail
6. **Keep processing options disabled** (`false`) for best accuracy

### Support

- 📘 **Full Examples:** [NEW_METHODS_GUIDE.md](NEW_METHODS_GUIDE.md)
- 📘 **Setup Guide:** [SETUP_GUIDE.md](SETUP_GUIDE.md)
- 📘 **Integration Guide:** [INTEGRATION.md](INTEGRATION.md)

---

**Package Version:** 1.1.0
**Last Updated:** 2025-11-27
**Target Framework:** .NET 8.0
