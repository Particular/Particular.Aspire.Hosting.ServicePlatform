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

    /// <summary>
    /// Stores message bodies in an Amazon S3 bucket, or a bucket of an S3-compatible service.
    /// </summary>
    /// <param name="bucketName">The bucket name.</param>
    /// <param name="configure">Callback for configuring the key prefix, the region, the service and the credentials. See <see cref="MessageBodyStorageS3Settings"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="bucketName"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown if only one of <see cref="MessageBodyStorageS3Settings.AccessKeyId"/> and <see cref="MessageBodyStorageS3Settings.SecretAccessKey"/> is set.</exception>
    public MessageBodyStorageS3(IExpressionValue bucketName, Action<MessageBodyStorageS3Settings>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(bucketName);

        var settings = new MessageBodyStorageS3Settings();
        configure?.Invoke(settings);

        if ((settings.AccessKeyId is null) != (settings.SecretAccessKey is null))
        {
            throw new ArgumentException(
                $"Set both {nameof(MessageBodyStorageS3Settings.AccessKeyId)} and {nameof(MessageBodyStorageS3Settings.SecretAccessKey)}, or neither to use the default AWS credential chain.",
                nameof(configure));
        }

        this.bucketName = bucketName;
        keyPrefix = settings.KeyPrefix;
        region = settings.Region;
        serviceUrl = settings.ServiceUrl;
        accessKeyId = settings.AccessKeyId;
        secretAccessKey = settings.SecretAccessKey;
    }

    void IMessageBodyStorageProvider.ApplyTo(IResourceBuilder<ContainerResource> instance)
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

    string? IMessageBodyStorageProvider.DerivedLocation(InstanceStore store) =>
        keyPrefix is null ? DefaultKeyPrefix(store) : null;

    static string DefaultKeyPrefix(InstanceStore store) => $"{store.Name}-bodies/";
}
