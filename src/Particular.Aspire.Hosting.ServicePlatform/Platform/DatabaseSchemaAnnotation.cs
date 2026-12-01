namespace Particular.Aspire.Hosting.ServicePlatform.Platform;

using global::Aspire.Hosting.ApplicationModel;

// The schema an Error or Audit instance keeps its tables in, set with WithDatabaseSchema.
// Kept on the instance rather than the persistence because several instances can share one database.
sealed class DatabaseSchemaAnnotation(string schema) : IResourceAnnotation
{
    public string Schema { get; } = schema;
}
