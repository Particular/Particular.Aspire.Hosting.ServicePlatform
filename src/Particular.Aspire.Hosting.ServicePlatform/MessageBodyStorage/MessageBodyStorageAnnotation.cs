namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using global::Aspire.Hosting.ApplicationModel;

// Records which provider stores the message bodies of an Error or Audit instance. Set by WithMessageBodyStorage,
// or by the platform with the file system default. The provider is applied before startup, once all configuration is known.
sealed class MessageBodyStorageAnnotation(IMessageBodyStorageProvider provider) : IResourceAnnotation
{
    public IMessageBodyStorageProvider Provider { get; } = provider;
}
