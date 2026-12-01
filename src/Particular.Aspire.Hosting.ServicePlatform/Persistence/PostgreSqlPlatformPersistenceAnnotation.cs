namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using global::Aspire.Hosting.ApplicationModel;

sealed class PostgreSqlPlatformPersistenceAnnotation(IResourceWithConnectionString connectionString) : IRelationalPlatformPersistenceAnnotation
{
    public IResource Resource { get; } = connectionString;

    public string DefaultSchema => "public";

    void IPlatformPersistenceAnnotation.ApplyConfig(EnvironmentCallbackContext context)
    {
        context.EnvironmentVariables[PlatformEnvironment.ServiceControl.StorageType] = "PostgreSQL";
        context.EnvironmentVariables[PlatformEnvironment.ServiceControl.DatabaseConnectionString] = connectionString;
    }
}
