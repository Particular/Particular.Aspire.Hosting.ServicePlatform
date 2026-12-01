namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

// Implemented by the SQL Server and PostgreSQL persistence annotations. ServiceControl keeps their data in a schema
// and their message bodies in an external store, so instances that use one accept WithDatabaseSchema and
// WithMessageBodyStorage. RavenDB doesn't implement it, which is how those settings are rejected for RavenDB.
interface IRelationalPlatformPersistenceAnnotation : IPlatformPersistenceAnnotation
{
    // The schema an Error instance uses when none is configured: the default schema of the connection.
    // Used to detect an Error and an Audit instance sharing a schema, and to name per-schema body storage.
    string DefaultSchema { get; }
}
