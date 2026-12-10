namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;

sealed class SqlServerPlatformPersistenceAnnotation(
    IResourceWithConnectionString connectionString,
    MessageBodyStorageProvider messageBodyStorage) : IRelationalPlatformPersistenceAnnotation
{
    public IResource Resource { get; } = connectionString;

    public string DefaultSchema => "dbo";

    public MessageBodyStorageProvider MessageBodyStorage { get; } = messageBodyStorage;

    void IPlatformPersistenceAnnotation.ApplyConfig(EnvironmentCallbackContext context)
    {
        context.EnvironmentVariables[PlatformEnvironment.ServiceControl.StorageType] = "SQLServer";
        context.EnvironmentVariables[PlatformEnvironment.ServiceControl.DatabaseConnectionString] = connectionString;
    }
}
