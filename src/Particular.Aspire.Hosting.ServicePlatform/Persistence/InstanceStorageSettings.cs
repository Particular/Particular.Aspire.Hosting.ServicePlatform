namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using System;
using System.Linq;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using Platform;

// Applies the schema and message body storage of an Error or Audit instance, and the run mode of Audit instances that share
// a store. This runs at BeforeStartEvent, in run and publish mode, rather than in WithDatabaseSchema/WithMessageBodyStorage,
// because the outcome depends on the persistence, the schema and the other instances, which can be configured in any order.
// A volume and a wait also can't be added later, from an environment or argument callback.
static class InstanceStorageSettings
{
    public static void Apply<T>(IResourceBuilder<T> instance, DistributedApplicationModel model)
        where T : ContainerResource
    {
        var resource = instance.Resource;
        resource.TryGetLastAnnotation<DatabaseSchemaAnnotation>(out var schema);
        resource.TryGetLastAnnotation<MessageBodyStorageAnnotation>(out var bodyStorage);

        if (!InstanceStore.TryResolve(resource, out var store))
        {
            if (schema is not null || bodyStorage is not null)
            {
                throw new InvalidOperationException(
                    $"'{resource.Name}' doesn't use SQL Server or PostgreSQL persistence. " +
                    $"{nameof(ErrorInstanceExtensions.WithDatabaseSchema)} and {nameof(ErrorInstanceExtensions.WithMessageBodyStorage)} only apply to instances that do.");
            }

            return;
        }

        if (resource is ServiceControlAuditInstanceResource)
        {
            ThrowIfSchemaIsSharedWithErrorInstance(resource, store, model);
            RunSetupOncePerStore(instance, store, model);
        }

        if (schema is not null)
        {
            instance.WithEnvironment(PlatformEnvironment.ServiceControl.DatabaseSchema, schema.Schema);
        }

        // Error instances don't start without message body storage, and Audit instances drop large and binary bodies
        var provider = bodyStorage?.Provider;
        if (provider is null)
        {
            provider = DefaultBodyStorage;
            instance.WithAnnotation(new MessageBodyStorageAnnotation(provider));
        }

        ThrowIfBodyLocationIsSharedWithAnotherStore(resource, store, provider, model);
        provider.ApplyTo(instance);
    }

    // Stateless, so instances that use the default can share it
    static readonly IMessageBodyStorageProvider DefaultBodyStorage = new MessageBodyStorageFileSystem();

    // Instances in different stores must not share a message body location, because retention deletes bodies by time period
    // for the whole store. A location derived from the persistence and schema names can still be the same for different
    // stores, because the names are reduced to the characters every location accepts: audit_one and audit-one, for example.
    static void ThrowIfBodyLocationIsSharedWithAnotherStore(IResource instance, InstanceStore store, IMessageBodyStorageProvider provider, DistributedApplicationModel model)
    {
        if (provider.DerivedLocation(store) is not { } location)
        {
            return;
        }

        foreach (var other in model.Resources)
        {
            if (other == instance
                || other is not (ServiceControlErrorInstanceResource or ServiceControlAuditInstanceResource)
                || !InstanceStore.TryResolve(other, out var otherStore)
                || otherStore.IsSameStoreAs(store))
            {
                continue;
            }

            // The default is added to instances without message body storage as their own settings are applied
            var otherProvider = other.TryGetLastAnnotation<MessageBodyStorageAnnotation>(out var otherBodyStorage)
                ? otherBodyStorage.Provider
                : DefaultBodyStorage;

            if (otherProvider.GetType() == provider.GetType()
                && string.Equals(otherProvider.DerivedLocation(otherStore), location, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"'{instance.Name}' stores its data in schema '{store.Schema}' of '{store.Persistence.Name}', and '{other.Name}' in schema '{otherStore.Schema}' of '{otherStore.Persistence.Name}', " +
                    $"but the message body location derived from them is the same: '{location}'. Instances in different schemas must not share a message body location. " +
                    $"Give one of them a schema with a different name, or set its location explicitly with {nameof(ErrorInstanceExtensions.WithMessageBodyStorage)}.");
            }
        }
    }

    // ServiceControl doesn't support an Error and an Audit instance in the same schema. Audit instances can share one.
    static void ThrowIfSchemaIsSharedWithErrorInstance(IResource audit, InstanceStore store, DistributedApplicationModel model)
    {
        var error = model.Resources
            .OfType<ServiceControlErrorInstanceResource>()
            .FirstOrDefault(e => InstanceStore.TryResolve(e, out var errorStore) && errorStore.IsSameStoreAs(store));

        if (error is not null)
        {
            throw new InvalidOperationException(
                $"'{audit.Name}' and '{error.Name}' both store their data in schema '{store.Schema}' of '{store.Persistence.Name}'. " +
                $"An Error and an Audit instance can share a database, but not a schema. Use {nameof(ErrorInstanceExtensions.WithDatabaseSchema)} to give one of them a different schema.");
        }
    }

    // Audit instances that share a store use the same tables, so setup runs once, from the first of them, before the others
    // start. The others run without setup, unless their run mode is set explicitly. They wait for the first instance to
    // complete when it only runs setup, and to start otherwise.
    static void RunSetupOncePerStore<T>(IResourceBuilder<T> audit, InstanceStore store, DistributedApplicationModel model)
        where T : ContainerResource
    {
        var first = model.Resources
            .OfType<ServiceControlAuditInstanceResource>()
            .First(other => InstanceStore.TryResolve(other, out var otherStore) && otherStore.IsSameStoreAs(store));

        if (first == audit.Resource || audit.Resource.HasAnnotationOfType<RunModeAnnotation>())
        {
            return;
        }

        var waitType = first.TryGetLastAnnotation<RunModeAnnotation>(out var setupMode) && setupMode.Mode == PlatformRunMode.Setup
            ? WaitType.WaitForCompletion
            : WaitType.WaitUntilHealthy;

        // WaitFor/WaitForCompletion can't be used: they also wait for the parent of the first instance, which is the
        // platform, and a resource can't wait for its own parent
        audit
            .WithAnnotation(new RunModeAnnotation(PlatformRunMode.Run))
            .WithAnnotation(new WaitAnnotation(first, waitType))
            .WithRelationship(first, "WaitFor");
    }
}
