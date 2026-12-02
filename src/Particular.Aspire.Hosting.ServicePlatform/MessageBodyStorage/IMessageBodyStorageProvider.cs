namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using global::Aspire.Hosting.ApplicationModel;
using Persistence;

/// <summary>
/// Defines where a ServiceControl Error or Audit instance that uses SQL Server or PostgreSQL persistence stores message bodies:
/// <see cref="MessageBodyStorageFileSystem"/>, <see cref="MessageBodyStorageAzureBlob"/> or <see cref="MessageBodyStorageS3"/>.
/// </summary>
/// <remarks>
/// https://docs.particular.net/servicecontrol/servicecontrol-instances/configuration#message-body-storage
/// </remarks>
public interface IMessageBodyStorageProvider
{
    // The members are internal, so the providers in this assembly are the only implementations, and members can be added
    // without breaking anyone.

    // Applies the MESSAGEBODY_* environment variables, and any volume the location needs. The platform calls it once
    // before the application starts or is published, after all configuration is known.
    internal void ApplyTo(IResourceBuilder<ContainerResource> instance);

    // The location derived from the store when none is set explicitly, or null when it's set explicitly. Instances in
    // different stores must not share a location, so different stores that derive the same one are rejected.
    internal string? DerivedLocation(InstanceStore store);
}
