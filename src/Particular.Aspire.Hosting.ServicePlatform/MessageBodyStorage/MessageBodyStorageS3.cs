namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using System;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using Persistence;

/// <summary>
/// Stores message bodies in an Amazon S3 bucket, or a bucket of an S3-compatible service.
/// </summary>
/// <remarks>
/// When no key prefix is provided, the prefix is derived from the persistence resource and the schema, so that instances
/// sharing a database and schema share a prefix and other instances don't.
/// </remarks>
public sealed class MessageBodyStorageS3 : IMessageBodyStorageProvider
{
    readonly IExpressionValue bucketName;
    readonly string? keyPrefix;
    readonly string? region;
    readonly IExpressionValue? serviceUrl;
    readonly IExpressionValue? accessKeyId;
    readonly IExpressionValue? secretAccessKey;

    internal bool HasExplicitLocation => keyPrefix is not null;

    /// <summary>
    /// Creates a new Amazon S3 message body storage provider.
    /// </summary>
    /// <param name="bucketName">The bucket name.</param>
    /// <param name="keyPrefix">The key prefix. When not provided, the prefix is derived from the persistence resource and the schema.</param>
    /// <param name="region">The AWS region. When not provided, the region comes from the default AWS configuration.</param>
    /// <param name="serviceUrl">The service URL of an S3-compatible service. Leave it out for Amazon S3.</param>
    /// <param name="accessKeyId">The access key ID. Provide it together with <paramref name="secretAccessKey"/>, or leave both out to use the default AWS credential chain.</param>
    /// <param name="secretAccessKey">The secret access key. Provide it together with <paramref name="accessKeyId"/>, or leave both out to use the default AWS credential chain.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="bucketName"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown if only one of <paramref name="accessKeyId"/> and <paramref name="secretAccessKey"/> is provided.</exception>
    public MessageBodyStorageS3(
        IExpressionValue bucketName,
        string? keyPrefix = null,
        string? region = null,
        IExpressionValue? serviceUrl = null,
        IExpressionValue? accessKeyId = null,
        IExpressionValue? secretAccessKey = null)
    {
        ArgumentNullException.ThrowIfNull(bucketName);

        if ((accessKeyId is null) != (secretAccessKey is null))
        {
            throw new ArgumentException(
                $"Provide both {nameof(accessKeyId)} and {nameof(secretAccessKey)}, or neither to use the default AWS credential chain.",
                accessKeyId is null ? nameof(accessKeyId) : nameof(secretAccessKey));
        }

        this.bucketName = bucketName;
        this.keyPrefix = keyPrefix;
        this.region = region;
        this.serviceUrl = serviceUrl;
        this.accessKeyId = accessKeyId;
        this.secretAccessKey = secretAccessKey;
    }

    /// <inheritdoc />
    public void ApplyTo(IResourceBuilder<ContainerResource> instance)
    {
        ArgumentNullException.ThrowIfNull(instance);

        var prefix = keyPrefix ?? DefaultKeyPrefix(InstanceStore.Resolve(instance.Resource));

        instance
            .WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.StorageType, "S3")
            .WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.S3BucketName, bucketName)
            .WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.S3KeyPrefix, prefix);

        if (region is not null)
        {
            instance.WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.S3Region, region);
        }

        if (serviceUrl is not null)
        {
            instance.WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.S3ServiceUrl, serviceUrl);
        }

        if (accessKeyId is not null && secretAccessKey is not null)
        {
            instance
                .WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.S3AccessKeyId, accessKeyId)
                .WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.S3SecretAccessKey, secretAccessKey);
        }
    }

    // Identifies where the bodies of a store go, so the locations of instances can be compared without resolving any values
    internal string Location(InstanceStore store) =>
        $"s3:{serviceUrl?.ValueExpression}:{bucketName.ValueExpression}:{keyPrefix ?? DefaultKeyPrefix(store)}";

    static string DefaultKeyPrefix(InstanceStore store) => $"{store.Name}-bodies/";
}
