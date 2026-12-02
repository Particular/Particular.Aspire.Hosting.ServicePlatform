namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using System;
using System.Security.Cryptography;
using System.Text;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using Persistence;

/// <summary>
/// Stores message bodies in an Azure Blob Storage container.
/// Create it with <see cref="FromConnectionString"/> for shared key or SAS authentication, or <see cref="FromServiceUri"/> for managed identity.
/// </summary>
/// <remarks>
/// When no container name is provided, the name is derived from the persistence resource and the schema, so that instances
/// sharing a database and schema share a container and other instances don't. ServiceControl creates the container during setup.
/// </remarks>
public sealed class MessageBodyStorageAzureBlob : IMessageBodyStorageProvider
{
    // Azure Blob container names are at most 63 characters long
    const int MaxContainerNameLength = 63;
    const int HashLength = 8;

    readonly IExpressionValue? connectionString;
    readonly IExpressionValue? serviceUri;
    readonly IExpressionValue? managedIdentityClientId;
    readonly string? containerName;

    MessageBodyStorageAzureBlob(
        IExpressionValue? connectionString,
        IExpressionValue? serviceUri,
        MessageBodyStorageAzureBlobSettings settings)
    {
        this.connectionString = connectionString;
        this.serviceUri = serviceUri;
        managedIdentityClientId = settings.ManagedIdentityClientId;
        containerName = settings.ContainerName;
    }

    /// <summary>
    /// Stores message bodies in Azure Blob Storage, authenticating with a connection string that contains a shared key or a SAS token.
    /// </summary>
    /// <param name="connectionString">The storage account connection string.</param>
    /// <param name="configure">Callback for configuring the container. See <see cref="MessageBodyStorageAzureBlobSettings"/>.</param>
    /// <returns>The message body storage provider.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="connectionString"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown if <see cref="MessageBodyStorageAzureBlobSettings.ContainerName"/> is empty or white space, or <see cref="MessageBodyStorageAzureBlobSettings.ManagedIdentityClientId"/> is set.</exception>
    public static MessageBodyStorageAzureBlob FromConnectionString(
        IExpressionValue connectionString,
        Action<MessageBodyStorageAzureBlobSettings>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(connectionString);

        var settings = Configure(configure);
        if (settings.ManagedIdentityClientId is not null)
        {
            throw new ArgumentException(
                $"{nameof(MessageBodyStorageAzureBlobSettings.ManagedIdentityClientId)} only applies to {nameof(FromServiceUri)}. The connection string authenticates on its own.",
                nameof(configure));
        }

        return new MessageBodyStorageAzureBlob(connectionString, null, settings);
    }

    /// <summary>
    /// Stores message bodies in Azure Blob Storage, authenticating with a managed identity or another credential from the default Azure credential chain.
    /// </summary>
    /// <param name="serviceUri">The blob service URI, for example <c>https://myaccount.blob.core.windows.net/</c>.</param>
    /// <param name="configure">Callback for configuring the container and the managed identity. See <see cref="MessageBodyStorageAzureBlobSettings"/>.</param>
    /// <returns>The message body storage provider.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="serviceUri"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown if <see cref="MessageBodyStorageAzureBlobSettings.ContainerName"/> is empty or white space.</exception>
    public static MessageBodyStorageAzureBlob FromServiceUri(
        IExpressionValue serviceUri,
        Action<MessageBodyStorageAzureBlobSettings>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(serviceUri);
        return new MessageBodyStorageAzureBlob(null, serviceUri, Configure(configure));
    }

    static MessageBodyStorageAzureBlobSettings Configure(Action<MessageBodyStorageAzureBlobSettings>? configure)
    {
        var settings = new MessageBodyStorageAzureBlobSettings();
        configure?.Invoke(settings);

        if (settings.ContainerName is not null && string.IsNullOrWhiteSpace(settings.ContainerName))
        {
            throw new ArgumentException(
                $"{nameof(MessageBodyStorageAzureBlobSettings.ContainerName)} can't be empty. Leave it out to derive the name from the persistence resource and the schema.",
                nameof(configure));
        }

        return settings;
    }

    void IMessageBodyStorageProvider.ApplyTo(IResourceBuilder<ContainerResource> instance)
    {
        ArgumentNullException.ThrowIfNull(instance);

        var container = containerName ?? DefaultContainerName(InstanceStore.Resolve(instance.Resource));

        instance
            .WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.StorageType, "AzureBlob")
            .WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.AzureContainerName, container);

        if (connectionString is not null)
        {
            instance.WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.AzureConnectionString, connectionString);
        }

        if (serviceUri is not null)
        {
            instance.WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.AzureServiceUri, serviceUri);
        }

        if (managedIdentityClientId is not null)
        {
            instance.WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.AzureManagedIdentityClientId, managedIdentityClientId);
        }
    }

    string? IMessageBodyStorageProvider.DerivedLocation(InstanceStore store) =>
        containerName is null ? DefaultContainerName(store) : null;

    static string DefaultContainerName(InstanceStore store)
    {
        var name = $"{store.Name}-bodies";
        if (name.Length <= MaxContainerNameLength)
        {
            return name;
        }

        // Cutting the name short could give different stores the same container, so the end is replaced with a hash of the whole name
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(name)))[..HashLength];
        return $"{name[..(MaxContainerNameLength - HashLength - 1)].TrimEnd('-')}-{hash}";
    }
}
