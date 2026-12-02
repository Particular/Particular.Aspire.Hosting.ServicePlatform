namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using global::Aspire.Hosting.ApplicationModel;

/// <summary>
/// Optional settings for <see cref="MessageBodyStorageS3"/>.
/// </summary>
public sealed class MessageBodyStorageS3Settings
{
    /// <summary>
    /// The key prefix. When not set, the prefix is derived from the persistence resource and the schema.
    /// </summary>
    public string? KeyPrefix { get; set; }

    /// <summary>
    /// The AWS region. When not set, the region comes from the default AWS configuration.
    /// </summary>
    public string? Region { get; set; }

    /// <summary>
    /// The service URL of an S3-compatible service. Leave it out for Amazon S3.
    /// </summary>
    public IExpressionValue? ServiceUrl { get; set; }

    /// <summary>
    /// The access key ID. Set it together with <see cref="SecretAccessKey"/>, or leave both out to use the default AWS credential chain.
    /// </summary>
    public IExpressionValue? AccessKeyId { get; set; }

    /// <summary>
    /// The secret access key. Set it together with <see cref="AccessKeyId"/>, or leave both out to use the default AWS credential chain.
    /// </summary>
    public IExpressionValue? SecretAccessKey { get; set; }
}
