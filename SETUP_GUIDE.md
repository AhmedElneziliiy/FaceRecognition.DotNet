# Setup Guide for New Project

## Step 1: Install the Package

In your other project directory:
```bash
dotnet add package FaceRecognition.Core --version 1.0.0 --source "D:\PythonAPI_AI_Models\FaceRecognition.DotNet\src\FaceRecognition.Core\bin\Release"
```

## Step 2: Copy Model Files

Copy these folders to your server:

**Source:**
- `D:\PythonAPI_AI_Models\models\buffalo_l\`
- `D:\PythonAPI_AI_Models\FaceRecognition.DotNet\src\FaceRecognition.Api\Models\opencv\`

**Destination (example):**
- `C:\YourServer\Models\buffalo_l\`
- `C:\YourServer\Models\opencv\`

### Required Files:

**buffalo_l folder:**
- `w600k_r50.onnx` (180 MB) - Face recognition model
- `det_10g.onnx` (17 MB) - Face detection model
- `2d106det.onnx` (5 MB) - Landmark detector (optional)

**opencv folder:**
- `res10_300x300_ssd_iter_140000_fp16.caffemodel` (5 MB)
- `deploy.prototxt` (28 KB)
- `haarcascade_frontalface_default.xml` (907 KB)

## Step 3: Configure appsettings.json

Add this to your project's `appsettings.json`:

```json
{
  "FaceRecognition": {
    "ModelsBasePath": "C:\\YourServer\\Models\\buffalo_l",
    "OpenCvModelsPath": "C:\\YourServer\\Models\\opencv",
    "EnableUpscaling": false,
    "UseEnsembleEmbedding": false,
    "EnhanceQuality": false,
    "UseLandmarkAlignment": false,
    "Thresholds": {
      "BaseDetection": 0.5,
      "LowQuality": 0.3,
      "SimilarityMatch": 85.0
    }
  }
}
```

**IMPORTANT:** Use double backslashes `\\` in JSON paths on Windows, or use forward slashes `/`.

## Step 4: Register Services in Program.cs

Add these lines in your `Program.cs` **BEFORE** `var app = builder.Build();`:

```csharp
using FaceRecognition.Core;
using FaceRecognition.Core.Configuration;

var builder = WebApplication.CreateBuilder(args);

// Your existing service registrations...
builder.Services.AddControllers();
// ... other services ...

// ADD THESE TWO LINES:
builder.Services.Configure<FaceRecognitionOptions>(
    builder.Configuration.GetSection("FaceRecognition"));
builder.Services.AddFaceRecognition();

var app = builder.Build();
// ... rest of your code
```

## Step 5: Use in Your Controller

```csharp
using FaceRecognition.Core.Services;
using FaceRecognition.Core.Models;
using Microsoft.AspNetCore.Mvc;

namespace YourProject.Controllers.Api
{
    [ApiController]
    [Route("api/[controller]")]
    public class FaceApiController : ControllerBase
    {
        private readonly IFaceVerificationService _faceService;
        private readonly ILogger<FaceApiController> _logger;

        public FaceApiController(
            IFaceVerificationService faceService,
            ILogger<FaceApiController> logger)
        {
            _faceService = faceService;
            _logger = logger;
        }

        [HttpPost("verify")]
        public async Task<IActionResult> VerifyFaces(
            IFormFile file1,
            IFormFile file2,
            CancellationToken cancellationToken)
        {
            if (file1 == null || file1.Length == 0 ||
                file2 == null || file2.Length == 0)
            {
                return BadRequest(new {
                    success = false,
                    error = "Two image files are required"
                });
            }

            try
            {
                using var ms1 = new MemoryStream();
                using var ms2 = new MemoryStream();

                await file1.CopyToAsync(ms1, cancellationToken);
                await file2.CopyToAsync(ms2, cancellationToken);

                var result = await _faceService.VerifyAsync(
                    ms1.ToArray(),
                    ms2.ToArray(),
                    cancellationToken);

                if (!result.Success)
                {
                    return BadRequest(result);
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying faces");
                return StatusCode(500, new {
                    success = false,
                    error = "Internal server error"
                });
            }
        }
    }
}
```

## Step 6: Test

```bash
# Run your project
dotnet run

# Test the endpoint
curl -X POST http://localhost:5117/api/FaceApi/verify \
  -F "file1=@image1.jpg" \
  -F "file2=@image2.jpg"
```

## Response Format

```json
{
  "success": true,
  "similarity": 87.45,
  "isMatch": true,
  "threshold": 85.0,
  "face1": {
    "boundingBox": {
      "x1": 100,
      "y1": 150,
      "x2": 300,
      "y2": 350,
      "width": 200,
      "height": 200,
      "area": 40000
    },
    "detectionScore": 0.99,
    "detectionMethod": "opencv-dnn-baseline"
  },
  "face2": {
    "boundingBox": {
      "x1": 95,
      "y1": 145,
      "x2": 295,
      "y2": 345,
      "width": 200,
      "height": 200,
      "area": 40000
    },
    "detectionScore": 0.98,
    "detectionMethod": "opencv-dnn-baseline"
  }
}
```

## Troubleshooting

### Error: "Unable to resolve service for type 'IFaceVerificationService'"
- **Cause:** Forgot to register services in Program.cs
- **Fix:** Add `builder.Services.AddFaceRecognition();`

### Error: "Model file not found"
- **Cause:** Wrong path in appsettings.json or files not copied
- **Fix:** Check paths use `\\` or `/`, ensure model files exist

### Error: "No face detected"
- **Cause:** Image quality too low or no face in image
- **Fix:** Use clear face images, check image is not corrupted

### Different Results from Python API
- **Cause:** Different preprocessing settings
- **Fix:** Ensure all these are `false` in appsettings.json:
  - `UseEnsembleEmbedding: false`
  - `EnhanceQuality: false`
  - `UseLandmarkAlignment: false`

## Performance Tips

- Models are loaded once at startup and cached in memory
- First request may take 2-3 seconds (model loading)
- Subsequent requests: ~100-300ms per verification
- Recommended: Use at least 4GB RAM for the service
