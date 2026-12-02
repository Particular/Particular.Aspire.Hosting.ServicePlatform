namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using Platform;

// The tables a ServiceControl Error or Audit instance stores its data in: a SQL Server or PostgreSQL persistence and a schema.
// Instances that share a store also share its message body location, because retention deletes bodies by time period
// for the whole store. Instances in different stores must not share a location for the same reason.
sealed class InstanceStore
{
    // ServiceControl's default for Audit instances. Error instances default to the connection's default schema.
    internal const string AuditDefaultSchema = "sc_audit";

    InstanceStore(IResource persistence, string schema, IMessageBodyStorageProvider persistenceBodyStorage)
    {
        Persistence = persistence;
        Schema = schema;
        PersistenceBodyStorage = persistenceBodyStorage;
    }

    public IResource Persistence { get; }

    public string Schema { get; }

    // The message body storage set when the persistence was registered, for instances that don't set their own
    public IMessageBodyStorageProvider PersistenceBodyStorage { get; }

    // Names below use lowercase letters, digits and single hyphens, which are valid in a volume name, an Azure Blob
    // container name and an S3 key prefix.
    public string Name => $"{ToName(Persistence.Name)}-{SchemaName}";

    public string SchemaName => ToName(Schema) is { Length: > 0 } name ? name : "schema";

    public bool IsSameStoreAs(InstanceStore other) =>
        Persistence == other.Persistence && string.Equals(Schema, other.Schema, StringComparison.OrdinalIgnoreCase);

    // Returns false when the instance doesn't use SQL Server or PostgreSQL persistence.
    public static bool TryResolve(IResource instance, [NotNullWhen(true)] out InstanceStore? store)
    {
        if (!instance.TryGetLastAnnotation<IPlatformPersistenceAnnotation>(out var persistence)
            || persistence is not IRelationalPlatformPersistenceAnnotation relational)
        {
            store = null;
            return false;
        }

        var schema = instance.TryGetLastAnnotation<DatabaseSchemaAnnotation>(out var schemaAnnotation)
            ? schemaAnnotation.Schema
            : instance is ServiceControlAuditInstanceResource
                ? AuditDefaultSchema
                : relational.DefaultSchema;

        store = new InstanceStore(relational.Resource, schema, relational.MessageBodyStorage);
        return true;
    }

    public static InstanceStore Resolve(IResource instance) =>
        TryResolve(instance, out var store)
            ? store
            : throw new InvalidOperationException(
                $"'{instance.Name}' doesn't use SQL Server or PostgreSQL persistence. Message body storage only applies to ServiceControl Error and Audit instances that do.");

    static string ToName(string value)
    {
        var name = new StringBuilder(value.Length);
        foreach (var c in value.ToLowerInvariant())
        {
            if (char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c))
            {
                name.Append(c);
            }
            else if (name.Length > 0 && name[^1] != '-')
            {
                name.Append('-');
            }
        }

        return name.ToString().TrimEnd('-');
    }
}
