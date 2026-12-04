namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using global::Aspire.Hosting.ApplicationModel;
using Persistence;

/// <summary>
/// Defines where a ServiceControl Error or Audit instance that uses SQL Server or PostgreSQL persistence stores message bodies:
/// <see cref="MessageBodyStorageFileSystem"/>, <see cref="MessageBodyStorageAzureBlob"/> or <see cref="MessageBodyStorageS3"/>.
/// </summary>
/// <remarks>
/// Each database and schema gets its own location, a volume, container or key prefix whose name is derived from them unless it's
/// set explicitly. Audit instances that share a database and schema also share the location, so they must all be able to reach it.
/// <see cref="MessageBodyStorageAzureBlob"/> and <see cref="MessageBodyStorageS3"/> work wherever the instances run.
/// <see cref="MessageBodyStorageFileSystem"/> only works for them where the containers share a volume, such as with Docker Compose,
/// and not on Azure Container Apps, which gives each container app its own file share.
/// The platform applies the provider once before the application starts or is published, after all configuration is known.
/// https://docs.particular.net/servicecontrol/servicecontrol-instances/configuration#message-body-storage
/// </remarks>
public abstract class MessageBodyStorageProvider
{
    // ServiceControl supports exactly these storage types, and validation needs to understand each one, so the set is closed
    internal MessageBodyStorageProvider()
    {
    }

    // Whether the volume, container or key prefix is named, instead of derived from the database and schema
    internal abstract bool HasExplicitLocation { get; }

    // Identifies where the bodies of a store go, so the locations of instances can be compared without resolving any values
    internal abstract string Location(InstanceStore store);

    internal abstract void ApplyTo(IResourceBuilder<ContainerResource> instance);
}
