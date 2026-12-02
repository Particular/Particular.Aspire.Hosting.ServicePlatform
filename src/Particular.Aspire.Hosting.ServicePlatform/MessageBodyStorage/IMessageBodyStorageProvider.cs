namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using global::Aspire.Hosting.ApplicationModel;

/// <summary>
/// Defines where a ServiceControl Error or Audit instance that uses SQL Server or PostgreSQL persistence stores message bodies.
/// Implementations supply the <c>MESSAGEBODY_*</c> environment variables, and any volume the location needs.
/// </summary>
/// <remarks>
/// Each database and schema gets its own location, a volume, container or key prefix whose name is derived from them unless it's
/// set explicitly. Audit instances that share a database and schema also share the location, so they must all be able to reach it.
/// <see cref="MessageBodyStorageAzureBlob"/> and <see cref="MessageBodyStorageS3"/> work wherever the instances run.
/// <see cref="MessageBodyStorageFileSystem"/> only works for them where the containers share a volume, such as with Docker Compose,
/// and not on Azure Container Apps, which gives each container app its own file share.
/// The platform calls <see cref="ApplyTo"/> once before the application starts or is published, after all configuration is known.
/// https://docs.particular.net/servicecontrol/servicecontrol-instances/configuration#message-body-storage
/// </remarks>
public interface IMessageBodyStorageProvider
{
    /// <summary>
    /// Applies the message body storage configuration to the specified instance.
    /// </summary>
    /// <param name="instance">The ServiceControl Error or Audit instance to configure.</param>
    void ApplyTo(IResourceBuilder<ContainerResource> instance);
}
