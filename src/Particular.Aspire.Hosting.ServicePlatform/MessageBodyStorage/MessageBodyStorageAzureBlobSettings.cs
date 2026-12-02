namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using global::Aspire.Hosting.ApplicationModel;

/// <summary>
/// Optional settings for <see cref="MessageBodyStorageAzureBlob"/>.
/// </summary>
public sealed class MessageBodyStorageAzureBlobSettings
{
    /// <summary>
    /// The container name. When not set, the name is derived from the persistence resource and the schema.
    /// </summary>
    public string? ContainerName { get; set; }

    /// <summary>
    /// The client ID of a user-assigned managed identity. When not set, the default Azure credential chain is used.
    /// Only applies to <see cref="MessageBodyStorageAzureBlob.FromServiceUri"/>.
    /// </summary>
    public IExpressionValue? ManagedIdentityClientId { get; set; }
}
