namespace Aspire.Hosting;

using System;
using System.Linq;
using System.Threading.Tasks;
using Aspire.Hosting.ApplicationModel;
using Particular.Aspire.Hosting.ServicePlatform.Persistence;
using Particular.Aspire.Hosting.ServicePlatform.Platform;

static class PlatformComponentExtensions
{
    extension<T>(IResourceBuilder<T> resource)
        where T : IResource, IResourceWithWaitSupport, IPlatformComponent,
        IResourceWithParent<ParticularPlatformResource>
    {
        /// <summary>
        /// Internal implementation of WithPersistence with a looser type signature than the public api
        /// See <see cref="ErrorInstanceExtensions.WithPersistence"/> or <see cref="AuditInstanceExtensions.WithPersistence"/>
        /// </summary>
        internal IResourceBuilder<T> WithPersistenceAnnotation(IResourceBuilder<IResource> persistence)
        {
            ArgumentNullException.ThrowIfNull(persistence);
            var persistenceConfig = resource.Resource.Parent.GetPersistenceConfig(persistence.Resource, nameof(persistence));

            // An instance has one persistence, so one set earlier is replaced, rather than still being waited for
            if (resource.Resource.TryGetLastAnnotation<IPlatformPersistenceAnnotation>(out var previous))
            {
                RemovePersistence(resource.Resource, previous.Resource);
            }

            return resource
                //must use wait annotation explicitly inside the platform hierarchy
                .WithAnnotation(new WaitAnnotation(persistence.Resource, WaitType.WaitUntilHealthy) { WaitBehavior = WaitBehavior.WaitOnResourceUnavailable })
                .WithRelationship(persistence.Resource, PersistenceRelationship)
                .WithAnnotation(persistenceConfig);
        }
    }

    const string PersistenceRelationship = "Persistence";

    static void RemovePersistence(IResource instance, IResource persistence)
    {
        var annotations = instance.Annotations
            .Where(annotation => annotation switch
            {
                IPlatformPersistenceAnnotation => true,
                WaitAnnotation wait => wait.Resource == persistence,
                ResourceRelationshipAnnotation relationship => relationship.Resource == persistence && relationship.Type == PersistenceRelationship,
                _ => false
            })
            .ToList();

        foreach (var annotation in annotations)
        {
            instance.Annotations.Remove(annotation);
        }
    }

    extension<T>(IResourceBuilder<T> resource)
        where T : ContainerResource, IPlatformComponent, IResourceWithParent<ParticularPlatformResource>
    {
        /// <summary>
        /// Applies the instance's database schema and message body storage before the application starts or is published,
        /// once the persistence, the schema and the other instances are all known. See <see cref="InstanceStorageSettings"/>.
        /// </summary>
        /// <remarks>
        /// Subscribed while the application is built, so it runs before the eventing subscribers of publishing environments,
        /// such as Azure Container Apps, read the volumes and environment variables in their own BeforeStartEvent handlers.
        /// </remarks>
        internal IResourceBuilder<T> WithStorageSettings()
        {
            resource.ApplicationBuilder.Eventing.Subscribe<BeforeStartEvent>((evt, _) =>
            {
                InstanceStorageSettings.Apply(resource, evt.Model);
                return Task.CompletedTask;
            });
            return resource;
        }
    }

    extension<T>(IResourceBuilder<T> resource)
        where T : IResource, IResourceWithArgs
    {
        /// <summary>
        /// Adds the container argument for the resource's configured <see cref="PlatformRunMode"/>
        /// (<c>--setup-and-run</c>, <c>--setup</c>, or none), defaulting to
        /// <see cref="PlatformRunMode.SetupAndRun"/> when unset. The argument is applied via a callback
        /// so the decision is evaluated at build/publish time and is order-independent relative to
        /// WithRunMode().
        /// </summary>
        internal IResourceBuilder<T> WithRunModeArgs() =>
            resource.WithArgs(context =>
            {
                var mode = resource.Resource.TryGetLastAnnotation<RunModeAnnotation>(out var annotation)
                    ? annotation.Mode
                    : PlatformRunMode.SetupAndRun;

                var runModeArg = mode switch
                {
                    PlatformRunMode.SetupAndRun => "--setup-and-run",
                    PlatformRunMode.Setup => "--setup",
                    PlatformRunMode.Run => null,
                    _ => throw new ArgumentOutOfRangeException(nameof(annotation), mode, "Unknown platform run mode")
                };

                if (runModeArg is not null)
                {
                    context.Args.Add(runModeArg);
                }
            });
    }
}