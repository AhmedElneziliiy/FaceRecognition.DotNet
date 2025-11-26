# Face Recognition .NET

A robust, production-ready face verification library for .NET 8, powered by ONNX Runtime and InsightFace models. Perfect for **attendance systems**, access control, and identity verification.

## Features

✅ **No Python Required** - Pure .NET implementation using ONNX Runtime
✅ **Same Models** - Uses identical InsightFace buffalo_l ONNX models as Python version
✅ **Embedding Extraction** - Extract 512-d face embeddings for database storage (~2KB per user)
✅ **Fast Verification** - Compare live photos against stored embeddings (<1ms comparison)
✅ **Robust Detection** - Multi-stage fallback pipeline with CLAHE and gamma correction
✅ **Production Ready** - Comprehensive error handling, logging, and configuration
✅ **Easy Integration** - Simple dependency injection setup for any .NET project
✅ **IIS Compatible** - Deploy to IIS, Docker, or any ASP.NET Core host

## Version 1.1.0 - New Methods for Attendance Systems

**Now includes methods designed specifically for attendance/access control systems:**
- `ExtractEmbeddingAsync` - Extract face embedding for database storage
- `CompareSimilarity` - Compare embeddings (fast, <1ms)
- `VerifyAgainstEmbeddingAsync` - Verify live photo against stored embedding

See [NEW_METHODS_GUIDE.md](NEW_METHODS_GUIDE.md) for complete examples.

## Quick Start

### 1. Installation

Add the `FaceRecognition.Core` project to your solution or install as a NuGet package (when published).

### 2. Setup

```csharp
// Program.cs
using FaceRecognition.Core;

var builder = WebApplication.CreateBuilder(args);

// Configure from appsettings.json
builder.Services.Configure<FaceRecognitionOptions>(
    builder.Configuration.GetSection("FaceRecognition"));

// Register services (models loaded once at startup)
builder.Services.AddFaceRecognition();

builder.Services.AddControllers();
var app = builder.Build();

app.MapControllers();
app.Run();
```

### 3. Configuration (appsettings.json)

```json
{
  "FaceRecognition": {
    "ModelsPath": "Models/buffalo_l",
    "DetectionSize": [640, 640],
    "Thresholds": {
      "BaseDetection": 0.22,
      "FallbackDetection": 0.18,
      "NmsIou": 0.50,
      "SimilarityPercent": 85.0
    },
    "EnableUpscaling": false,
    "UpscaleFactor": 1.3,
    "UpscaleMaxSide": 1200
  }
}
```

### 4. Required Models

Copy these files to your `Models/buffalo_l/` folder:
- `det_10g.onnx` (17 MB) - Face detection model ✅ **REQUIRED**
- `w600k_r50.onnx` (174 MB) - Face recognition model ✅ **REQUIRED**

Other models in buffalo_l folder are optional and not used.

### 5. Usage in Your Code

```csharp
using FaceRecognition.Core.Services;

public class MyController : ControllerBase
{
    private readonly IFaceVerificationService _faceService;

    public MyController(IFaceVerificationService faceService)
    {
        _faceService = faceService;
    }

    [HttpPost("verify")]
    public async Task<IActionResult> VerifyFaces(IFormFile image1, IFormFile image2)
    {
        using var ms1 = new MemoryStream();
        using var ms2 = new MemoryStream();
        await image1.CopyToAsync(ms1);
        await image2.CopyToAsync(ms2);

        var result = await _faceService.VerifyAsync(
            ms1.ToArray(),
            ms2.ToArray());

        if (!result.Success)
            return BadRequest(result);

        return Ok(new
        {
            samePerson = result.SamePerson,
            similarityPercent = result.SimilarityPercent,
            details = result.Details
        });
    }
}
```

## API Endpoints

The example `FaceRecognition.Api` project provides these endpoints:

### `GET /api/FaceVerification/health`
Health check endpoint.

**Response:**
```json
{
  "status": "healthy",
  "timestamp": "2025-11-19T10:30:00Z"
}
```

### `POST /api/FaceVerification/embed`
Extract face embedding from a single image.

**Request:** Form-data with `file` (image file)

**Response:**
```json
{
  "success": true,
  "embedding": [512-dimensional array],
  "boundingBox": {
    "x1": 120.5,
    "y1": 80.2,
    "x2": 340.7,
    "y2": 300.9,
    "width": 220.2,
    "height": 220.7,
    "area": 48588.14
  },
  "detectionMethod": "insightface-baseline"
}
```

### `POST /api/FaceVerification/verify`
Verify if two faces belong to the same person.

**Request:** Form-data with `file1` and `file2` (image files)

**Response:**
```json
{
  "success": true,
  "samePerson": true,
  "similarityPercent": 92.45,
  "error": null,
  "details": {
    "image1": {
      "faceDetected": true,
      "boundingBox": { "x1": 120, "y1": 80, "x2": 340, "y2": 300 },
      "detectionMethod": "insightface-baseline",
      "attemptedMethods": ["insightface-baseline"]
    },
    "image2": {
      "faceDetected": true,
      "boundingBox": { "x1": 95, "y1": 110, "x2": 285, "y2": 320 },
      "detectionMethod": "insightface-scale-0.9",
      "attemptedMethods": ["insightface-baseline", "insightface-scale-0.9"]
    },
    "threshold": 85.0,
    "rawCosineSimilarity": 0.849
  }
}
```

**Error Response** (no face detected):
```json
{
  "success": false,
  "samePerson": false,
  "similarityPercent": 0.0,
  "error": "No face detected in image 1",
  "details": {
    "image1": {
      "faceDetected": false,
      "attemptedMethods": ["insightface-baseline", "insightface-scale-0.9", "insightface-gamma-dark-0.9", ...]
    },
    "image2": { "faceDetected": true, ...}
  }
}
```

### `POST /api/FaceVerification/debug/detect`
Debug endpoint to see all detected faces and methods tried.

**Request:** Form-data with `file` (image file)

**Response:**
```json
{
  "count": 2,
  "faces": [
    {
      "boundingBox": { "x1": 120, "y1": 80, "x2": 340, "y2": 300 },
      "detectionScore": 0.9876,
      "detectionMethod": "insightface"
    },
    {
      "boundingBox": { "x1": 450, "y1": 100, "x2": 620, "y2": 280 },
      "detectionScore": 0.9543,
      "detectionMethod": "insightface"
    }
  ]
}
```

## How It Works (Detection Pipeline)

The library implements the **same robust detection pipeline as the Python version**:

```
Image arrives
    ↓
1. FAST PATH (Baseline - tries first)
   ├─ Apply CLAHE (contrast enhancement on Y channel)
   ├─ Run InsightFace detection with BASE_THRESHOLD (0.22)
   └─ If faces found → DONE ✅

2. MULTI-SCALE + GAMMA (If baseline failed)
   ├─ For each scale [0.9x, 1.0x]:
   │   ├─ Try plain scaled image
   │   ├─ Try gamma-corrected darker variant
   │   └─ Try gamma-corrected brighter variant
   └─ If faces found → Apply NMS → DONE ✅

3. UPSCALING (Optional, if enabled and still no faces)
   ├─ Resize image 1.3x larger
   ├─ Try plain upscaled image
   ├─ Try gamma variants on upscaled
   └─ If faces found → Apply NMS → DONE ✅

4. If still no faces → Return empty result ❌
```

### Why So Robust?

- **CLAHE** - Fixes low contrast and lighting issues
- **Gamma Correction** - Auto-adjusts brightness (darker/lighter variants)
- **Multi-Scale** - Handles faces at different sizes
- **NMS** - Removes duplicate detections
- **Fallback Thresholds** - More permissive for difficult images

## Deployment

### Option 1: Copy Folder to Your Project

```
YourWebApi/
├─ FaceRecognition.Core/          (copy the entire Core project folder)
├─ Models/
│  └─ buffalo_l/
│     ├─ det_10g.onnx
│     └─ w600k_r50.onnx
├─ appsettings.json               (add FaceRecognition section)
└─ YourWebApi.csproj
```

In `YourWebApi.csproj`:
```xml
<ItemGroup>
  <ProjectReference Include="FaceRecognition.Core\FaceRecognition.Core.csproj" />
</ItemGroup>
```

### Option 2: IIS Deployment

1. **Publish your project:**
   ```bash
   dotnet publish -c Release -o ./publish
   ```

2. **Ensure Models folder is included** (add to `.csproj` if needed):
   ```xml
   <ItemGroup>
     <Content Include="Models\**\*">
       <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
     </Content>
   </ItemGroup>
   ```

3. **Deploy to IIS:**
   - Copy `publish` folder to IIS directory
   - Create new site in IIS Manager
   - Set application pool to `.NET CLR Version: No Managed Code`
   - Ensure `Models/` folder paths are correct in appsettings.json

4. **Increase timeout for large images** (optional, in web.config):
   ```xml
   <system.webServer>
     <security>
       <requestFiltering>
         <requestLimits maxAllowedContentLength="10485760" />  <!-- 10 MB -->
       </requestFiltering>
     </security>
   </system.webServer>
   ```

## Configuration Options

| Option | Type | Default | Description |
|--------|------|---------|-------------|
| `ModelsPath` | string | `"Models/buffalo_l"` | Path to folder containing ONNX models |
| `DetectionSize` | int[] | `[640, 640]` | Input size for detection model (width, height) |
| `Thresholds.BaseDetection` | float | `0.22` | Primary detection threshold (stricter, faster) |
| `Thresholds.FallbackDetection` | float | `0.18` | Fallback threshold (more permissive) |
| `Thresholds.NmsIou` | float | `0.50` | NMS IoU threshold for duplicate removal |
| `Thresholds.SimilarityPercent` | float | `85.0` | Minimum similarity % to match faces |
| `EnableUpscaling` | bool | `false` | Enable upscale pass for difficult images (slower) |
| `UpscaleFactor` | float | `1.3` | Upscale multiplier when enabled |
| `UpscaleMaxSide` | int | `1200` | Skip upscale if image already larger than this |

## Performance

**Typical performance on CPU** (similar to Python):
- Detection: 100-400ms per image
- Recognition: 20-50ms per face
- Verification (2 images): 200-800ms total

**Memory usage:**
- Models in RAM: ~200 MB (loaded once at startup)
- Per-request: ~10-50 MB (depending on image size)

## Dependencies

| Package | Version | Purpose |
|---------|---------|---------|
| `Microsoft.ML.OnnxRuntime` | 1.18.0 | ONNX model inference |
| `OpenCvSharp4` | 4.9.0 | Image processing (CLAHE, resize, etc.) |
| `OpenCvSharp4.runtime.win` | 4.9.0 | OpenCV native libraries for Windows |
| `SixLabors.ImageSharp` | 3.1.5 | EXIF orientation handling |
| `Microsoft.Extensions.Options` | 8.0.0 | Configuration management |
| `Microsoft.Extensions.Logging.Abstractions` | 8.0.0 | Logging abstraction |

## Comparison: Python vs .NET

| Feature | Python (Original) | .NET (This Library) |
|---------|------------------|---------------------|
| Face Detection | ✅ InsightFace | ✅ Same ONNX model |
| Face Recognition | ✅ buffalo_l | ✅ Same ONNX model |
| CLAHE Preprocessing | ✅ | ✅ |
| Gamma Correction | ✅ | ✅ |
| Multi-scale Detection | ✅ | ✅ |
| NMS | ✅ | ✅ |
| EXIF Rotation | ✅ | ✅ |
| Deployment | Python + venv | .NET Runtime only |
| Performance | ~200-800ms | ~200-800ms (same) |
| IIS Integration | ❌ | ✅ Native |
| Dependencies | InsightFace, OpenCV, etc. | NuGet packages |

## Troubleshooting

### Build Warnings about ImageSharp

The ImageSharp 3.1.5 package has known vulnerabilities. To fix, update to the latest version:
```bash
cd src/FaceRecognition.Core
dotnet add package SixLabors.ImageSharp --version 3.1.6
```

### Models not found error

Ensure models path in appsettings.json is correct:
```json
"ModelsPath": "../../models/buffalo_l"  // Relative to API project
```

Or use absolute path:
```json
"ModelsPath": "C:/MyApp/Models/buffalo_l"
```

### No face detected in all images

1. Check image quality (not too blurry/dark)
2. Enable upscaling for better detection:
   ```json
   "EnableUpscaling": true
   ```
3. Lower thresholds (less strict):
   ```json
   "Thresholds": {
     "BaseDetection": 0.18,
     "FallbackDetection": 0.15
   }
   ```

## License

This project uses the InsightFace buffalo_l models. Please refer to [InsightFace licensing](https://github.com/deepinsight/insightface) for model usage terms.

## Credits

- Original Python implementation inspired by InsightFace
- ONNX Runtime by Microsoft
- OpenCvSharp by shimat
- ImageSharp by SixLabors

---

**Created:** 2025-11-19
**.NET Version:** 8.0
**Author:** Claude Code (Anthropic AI)
"# FaceRecognition.DotNet" 
