namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using MessageBodyStorage;

// Implemented by the SQL Server and PostgreSQL persistence annotations. ServiceControl keeps their data in a schema
// and their message bodies in an external store, so instances that use one accept WithDatabaseSchema and
// WithMessageBodyStorage. RavenDB doesn't implement it, which is how those settings are rejected for RavenDB.
interface IRelationalPlatformPersistenceAnnotation : IPlatformPersistenceAnnotation
{
    // The schema an Error instance uses when none is configured: the default schema of the connection.
    // Used to detect an Error and an Audit instance sharing a schema, and to name per-schema body storage.
    string DefaultSchema { get; }

    // Where the instances that use the persistence store message bodies, unless they set their own. It's required when the
    // persistence is registered, because no location works on every host: a volume isn't shared by the containers on all of them.
    IMessageBodyStorageProvider MessageBodyStorage { get; }
}
