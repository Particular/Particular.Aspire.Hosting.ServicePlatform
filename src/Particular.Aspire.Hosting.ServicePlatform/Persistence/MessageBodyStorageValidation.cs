namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using System.Collections.Generic;
using System.Linq;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using Microsoft.Extensions.Logging;
using Platform;

// Warns about combinations of SQL Server or PostgreSQL persistence and message body storage that start, but lose message bodies.
// They're warnings rather than errors, because whether a volume is shared depends on where the platform is deployed, which the
// platform can't always tell.
static class MessageBodyStorageValidation
{
    // Aspire.Hosting.Docker isn't referenced, so its environment is recognized by name. If it's ever renamed, the platform
    // warns more often than it needs to, rather than less.
    const string DockerComposeEnvironment = "Aspire.Hosting.Docker.DockerComposeEnvironmentResource";

    public static void Validate(DistributedApplicationModel model, ParticularPlatformResource platform, bool isPublishMode, ILogger logger)
    {
        var instances = model.Resources
            .Where(resource => resource is ServiceControlErrorInstanceResource or ServiceControlAuditInstanceResource
                && resource is IResourceWithParent<ParticularPlatformResource> child && child.Parent == platform)
            .Select(StoredInstance.TryCreate)
            .OfType<StoredInstance>()
            .ToList();

        // Audit instances that share a store ingest into the same tables, but the Error instance only queries one of them, so
        // that one must be able to read the bodies all of them store
        foreach (var store in instances.GroupBy(instance => instance.StoreKey).Where(group => group.Count() > 1))
        {
            var sharing = store.ToList();
            var first = sharing[0];

            if (sharing.Any(instance => instance.Location is null))
            {
                continue;
            }

            if (sharing.Select(instance => instance.Location).Distinct().Count() > 1)
            {
                logger.LogWarning(
                    "{Instances} store their data in schema '{Schema}' of '{Database}', but their message bodies in different locations. " +
                    "The Error instance only queries one of them, so ServicePulse can't show the bodies of messages the others ingest. " +
                    "Give them the same message body storage, for example by leaving WithMessageBodyStorage out, so that they use the one of the database.",
                    Names(sharing), first.Store.Schema, first.Store.Persistence.Name);
            }
            else if (first.BodyStorage is MessageBodyStorageFileSystem && !VolumesAreShared(model, isPublishMode))
            {
                logger.LogWarning(
                    "{Instances} store their data in schema '{Schema}' of '{Database}', and their message bodies on a volume. " +
                    "They only share the bodies where their containers share the volume, such as with Docker Compose. " +
                    "On Azure Container Apps, each container app gets its own file share, so ServicePulse can't show the bodies of messages " +
                    "ingested by the instances the Error instance doesn't query. Use MessageBodyStorageAzureBlob or MessageBodyStorageS3 instead.",
                    Names(sharing), first.Store.Schema, first.Store.Persistence.Name);
            }
        }

        // Retention deletes bodies by time period for the whole location, so instances in different stores must not share one.
        // That happens when they're given the same name, or when different schema names reduce to the same derived name.
        foreach (var location in instances.Where(instance => instance.Location is not null).GroupBy(instance => instance.Location))
        {
            var stores = location.GroupBy(instance => instance.StoreKey).ToList();
            if (stores.Count > 1)
            {
                logger.LogWarning(
                    "{Instances} store their data in different schemas ({Stores}), but their message bodies in the same location. " +
                    "Retention deletes the bodies in a location by time period, whichever schema they belong to, so instances in different schemas must not share one. " +
                    "Give them different locations, or schemas whose names differ in more than case and punctuation.",
                    Names(location), string.Join(", ", stores.Select(store => $"'{store.First().Store.Schema}' of '{store.First().Store.Persistence.Name}'")));
            }
        }
    }

    // Containers share a named volume when they run on the same Docker host: when the application runs locally, and when it's
    // published to Docker Compose. Elsewhere, such as on Azure Container Apps, each container gets its own.
    static bool VolumesAreShared(DistributedApplicationModel model, bool isPublishMode)
    {
        if (!isPublishMode)
        {
            return true;
        }

        var environments = model.Resources.OfType<IComputeEnvironmentResource>().ToList();
        return environments.Count > 0 && environments.All(environment => environment.GetType().FullName == DockerComposeEnvironment);
    }

    static string Names(IEnumerable<StoredInstance> instances) =>
        string.Join(", ", instances.Select(instance => $"'{instance.Resource.Name}'"));

    sealed record StoredInstance(IResource Resource, InstanceStore Store, IMessageBodyStorageProvider BodyStorage)
    {
        // The same as InstanceStore.IsSameStoreAs: resource names are unique ignoring case, and schemas are compared ignoring case
        public (string Persistence, string Schema) StoreKey { get; } =
            (Store.Persistence.Name.ToUpperInvariant(), Store.Schema.ToUpperInvariant());

        // Null for a provider implemented outside this assembly, whose location is unknown, so it isn't compared
        public string? Location { get; } = BodyStorage switch
        {
            MessageBodyStorageFileSystem fileSystem => fileSystem.Location(Store),
            MessageBodyStorageAzureBlob azureBlob => azureBlob.Location(Store),
            MessageBodyStorageS3 s3 => s3.Location(Store),
            _ => null
        };

        public static StoredInstance? TryCreate(IResource resource) =>
            InstanceStore.TryResolve(resource, out var store)
                ? new StoredInstance(
                    resource,
                    store,
                    resource.TryGetLastAnnotation<MessageBodyStorageAnnotation>(out var bodyStorage) ? bodyStorage.Provider : store.PersistenceBodyStorage)
                : null;
    }
}
