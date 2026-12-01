namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using global::Aspire.Hosting.ApplicationModel;

/// <summary>
/// Defines where a ServiceControl Error or Audit instance that uses SQL Server or PostgreSQL persistence stores message bodies.
/// Implementations supply the <c>MESSAGEBODY_*</c> environment variables, and any volume the location needs.
/// </summary>
/// <remarks>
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
