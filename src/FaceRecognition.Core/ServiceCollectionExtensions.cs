using FaceRecognition.Core.Configuration;
using FaceRecognition.Core.Detection;
using FaceRecognition.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FaceRecognition.Core;

/// <summary>
/// Extension methods for registering face recognition services
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Add face recognition services to the DI container
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <param name="configureOptions">Optional configuration action</param>
    /// <returns>Service collection for chaining</returns>
    public static IServiceCollection AddFaceRecognition(
        this IServiceCollection services,
        Action<FaceRecognitionOptions>? configureOptions = null)
    {
        // Register options
        if (configureOptions != null)
        {
            services.Configure(configureOptions);
        }

        // Register detectors as singletons (models are expensive to load)
        services.AddSingleton<OpenCvDnnDetector>();
        services.AddSingleton<HaarCascadeDetector>();
        services.AddSingleton<LandmarkDetector>();

        // Register recognition services as singletons
        services.AddSingleton<OnnxInferenceService>();
        services.AddSingleton<IFaceVerificationService, FaceVerificationService>();

        return services;
    }
}
