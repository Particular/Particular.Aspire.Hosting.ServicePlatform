namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using global::Aspire.Hosting.ApplicationModel;

// Records which provider stores the message bodies of an Error or Audit instance, set with WithMessageBodyStorage. Instances
// without one use the provider of their SQL Server or PostgreSQL persistence. The provider is applied before startup, once all
// configuration is known.
sealed class MessageBodyStorageAnnotation(IMessageBodyStorageProvider provider) : IResourceAnnotation
{
    public IMessageBodyStorageProvider Provider { get; } = provider;
}
