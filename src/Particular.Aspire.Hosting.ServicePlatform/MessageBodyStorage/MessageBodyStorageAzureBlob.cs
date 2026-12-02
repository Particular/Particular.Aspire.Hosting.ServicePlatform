namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using System;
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

    readonly IExpressionValue? connectionString;
    readonly IExpressionValue? serviceUri;
    readonly IExpressionValue? managedIdentityClientId;
    readonly string? containerName;

    MessageBodyStorageAzureBlob(
        IExpressionValue? connectionString,
        IExpressionValue? serviceUri,
        IExpressionValue? managedIdentityClientId,
        string? containerName)
    {
        this.connectionString = connectionString;
        this.serviceUri = serviceUri;
        this.managedIdentityClientId = managedIdentityClientId;
        this.containerName = containerName;
    }

    internal bool HasExplicitLocation => containerName is not null;

    // Identifies where the bodies of a store go, so the locations of instances can be compared without resolving any values
    internal string Location(InstanceStore store) =>
        $"azure-blob:{(connectionString ?? serviceUri)?.ValueExpression}:{containerName ?? DefaultContainerName(store)}";

    /// <summary>
    /// Stores message bodies in Azure Blob Storage, authenticating with a connection string that contains a shared key or a SAS token.
    /// </summary>
    /// <param name="connectionString">The storage account connection string.</param>
    /// <param name="containerName">The container name. When not provided, the name is derived from the persistence resource and the schema.</param>
    /// <returns>The message body storage provider.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="connectionString"/> is null.</exception>
    public static MessageBodyStorageAzureBlob FromConnectionString(IExpressionValue connectionString, string? containerName = null)
    {
        ArgumentNullException.ThrowIfNull(connectionString);
        return new MessageBodyStorageAzureBlob(connectionString, null, null, containerName);
    }

    /// <summary>
    /// Stores message bodies in Azure Blob Storage, authenticating with a managed identity or another credential from the default Azure credential chain.
    /// </summary>
    /// <param name="serviceUri">The blob service URI, for example <c>https://myaccount.blob.core.windows.net/</c>.</param>
    /// <param name="managedIdentityClientId">The client ID of a user-assigned managed identity. When not provided, the default Azure credential chain is used.</param>
    /// <param name="containerName">The container name. When not provided, the name is derived from the persistence resource and the schema.</param>
    /// <returns>The message body storage provider.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="serviceUri"/> is null.</exception>
    public static MessageBodyStorageAzureBlob FromServiceUri(
        IExpressionValue serviceUri,
        IExpressionValue? managedIdentityClientId = null,
        string? containerName = null)
    {
        ArgumentNullException.ThrowIfNull(serviceUri);
        return new MessageBodyStorageAzureBlob(null, serviceUri, managedIdentityClientId, containerName);
    }

    /// <inheritdoc />
    public void ApplyTo(IResourceBuilder<ContainerResource> instance)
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

    static string DefaultContainerName(InstanceStore store)
    {
        var name = $"{store.Name}-bodies";
        return name.Length <= MaxContainerNameLength
            ? name
            : name[..MaxContainerNameLength].TrimEnd('-');
    }
}
