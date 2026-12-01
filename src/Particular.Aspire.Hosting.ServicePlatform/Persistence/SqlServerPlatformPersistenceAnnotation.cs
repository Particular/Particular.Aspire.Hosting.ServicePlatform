namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using global::Aspire.Hosting.ApplicationModel;

sealed class SqlServerPlatformPersistenceAnnotation(IResourceWithConnectionString connectionString) : IRelationalPlatformPersistenceAnnotation
{
    public IResource Resource { get; } = connectionString;

    public string DefaultSchema => "dbo";

    void IPlatformPersistenceAnnotation.ApplyConfig(EnvironmentCallbackContext context)
    {
        context.EnvironmentVariables[PlatformEnvironment.ServiceControl.StorageType] = "SQLServer";
        context.EnvironmentVariables[PlatformEnvironment.ServiceControl.DatabaseConnectionString] = connectionString;
    }
}
