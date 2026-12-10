namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using global::Aspire.Hosting.ApplicationModel;

// Marks a platform whose persistence AddDefaultComponents added, because none was registered. That fallback is removed in
// the next major version, so the platform logs a warning at startup when it's used.
sealed class DefaultPersistenceAnnotation(IResource persistence) : IResourceAnnotation
{
    public IResource Persistence { get; } = persistence;
}
