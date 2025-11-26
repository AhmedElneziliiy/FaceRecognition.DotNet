# Integration Guide

## 3 Ways to Use FaceRecognition.Core in Your Projects

### Option 1: Direct Project Reference (Easiest)

Best for projects in the same solution or local development.

```bash
# From your project directory
dotnet add reference "D:\PythonAPI_AI_Models\FaceRecognition.DotNet\src\FaceRecognition.Core\FaceRecognition.Core.csproj"
```

### Option 2: Local NuGet Package

NuGet package location:
```
D:\PythonAPI_AI_Models\FaceRecognition.DotNet\src\FaceRecognition.Core\bin\Release\FaceRecognition.Core.1.0.0.nupkg
```

Install in your project:
```bash
# Add local NuGet source (one-time setup)
dotnet nuget add source "D:\PythonAPI_AI_Models\FaceRecognition.DotNet\src\FaceRecognition.Core\bin\Release" --name "LocalFaceRecognition"

# Install the package
dotnet add package FaceRecognition.Core --version 1.0.0
```

### Option 3: Copy DLL Files

Copy these files to your project:
- `D:\PythonAPI_AI_Models\FaceRecognition.DotNet\src\FaceRecognition.Core\bin\Release\net8.0\FaceRecognition.Core.dll`
- All ONNX model files from `D:\PythonAPI_AI_Models\models\buffalo_l\`
- All OpenCV model files from `D:\PythonAPI_AI_Models\FaceRecognition.DotNet\src\FaceRecognition.Api\Models\opencv\`

Then add reference in your `.csproj`:
```xml
<ItemGroup>
  <Reference Include="FaceRecognition.Core">
    <HintPath>path\to\FaceRecognition.Core.dll</HintPath>
  </Reference>
</ItemGroup>
```

## Usage in Your Project

### 1. Add to `appsettings.json`

```json
{
  "FaceRecognition": {
    "ModelsBasePath": "D:\\PythonAPI_AI_Models\\models\\buffalo_l",
    "OpenCvModelsPath": "D:\\PythonAPI_AI_Models\\FaceRecognition.DotNet\\src\\FaceRecognition.Api\\Models\\opencv",
    "EnableUpscaling": false,
    "UseEnsembleEmbedding": false,
    "EnhanceQuality": false,
    "UseLandmarkAlignment": false
  }
}
```

### 2. Register in `Program.cs`

```csharp
using FaceRecognition.Core;
using FaceRecognition.Core.Configuration;

var builder = WebApplication.CreateBuilder(args);

// Configure Face Recognition
builder.Services.Configure<FaceRecognitionOptions>(
    builder.Configuration.GetSection("FaceRecognition"));

// Register face recognition services
builder.Services.AddFaceRecognition();

var app = builder.Build();
```

### 3. Use in Your Controllers/Services

```csharp
using FaceRecognition.Core.Services;

public class YourController : ControllerBase
{
    private readonly IFaceVerificationService _faceService;

    public YourController(IFaceVerificationService faceService)
    {
        _faceService = faceService;
    }

    [HttpPost("verify-faces")]
    public async Task<IActionResult> VerifyFaces(IFormFile image1, IFormFile image2)
    {
        using var ms1 = new MemoryStream();
        using var ms2 = new MemoryStream();

        await image1.CopyToAsync(ms1);
        await image2.CopyToAsync(ms2);

        var result = await _faceService.VerifyAsync(
            ms1.ToArray(),
            ms2.ToArray()
        );

        return Ok(result);
    }
}
```

### 4. Response Format

```json
{
  "success": true,
  "similarity": 87.45,
  "isMatch": true,
  "threshold": 85.0,
  "face1": {
    "boundingBox": { "x1": 100, "y1": 150, "x2": 300, "y2": 350 },
    "detectionMethod": "opencv-dnn-baseline"
  },
  "face2": {
    "boundingBox": { "x1": 95, "y1": 145, "x2": 295, "y2": 345 },
    "detectionMethod": "opencv-dnn-baseline"
  }
}
```

## Required Model Files

Ensure these model files exist:

**InsightFace Models** (in `ModelsBasePath`):
- `w600k_r50.onnx` - Face recognition
- `det_10g.onnx` - Face detection

**OpenCV Models** (in `OpenCvModelsPath`):
- `res10_300x300_ssd_iter_140000_fp16.caffemodel`
- `deploy.prototxt`
- `haarcascade_frontalface_default.xml`

**Landmark Detection** (optional, in `ModelsBasePath`):
- `2d106det.onnx`

## API Endpoint (if using FaceRecognition.Api)

```bash
# Health check
curl http://localhost:5000/api/FaceVerification/health

# Verify two faces
curl -X POST http://localhost:5000/api/FaceVerification/verify \
  -F "file1=@image1.jpg" \
  -F "file2=@image2.jpg"
```
