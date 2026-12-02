namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using System;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using Persistence;

/// <summary>
/// Stores message bodies on a named volume. This is the default for instances that use SQL Server or PostgreSQL persistence.
/// </summary>
/// <remarks>
/// Instances that store their data in the same database and schema get the same volume, and other instances get a different one.
/// When the application is published to Azure Container Apps, each instance's volume becomes its own Azure Files share, in a
/// storage account the deployment adds. Instances that share a database and schema then don't share bodies, so give them a
/// shared <see cref="MessageBodyStorageAzureBlob"/> or <see cref="MessageBodyStorageS3"/> location instead.
/// </remarks>
public sealed class MessageBodyStorageFileSystem : IMessageBodyStorageProvider
{
    // The images run as a non-root user that owns its home directory. A volume mounted there takes that ownership when it's
    // created, so the user can write to it. A volume mounted at a path the image doesn't have is owned by root instead.
    internal const string MountPath = "/home/app";
    internal const string StoragePath = MountPath + "/bodies";

    readonly string? volumeName;

    /// <summary>
    /// Stores message bodies on a named volume.
    /// </summary>
    /// <param name="configure">Callback for configuring the volume. See <see cref="MessageBodyStorageFileSystemSettings"/>.</param>
    /// <exception cref="ArgumentException">Thrown if <see cref="MessageBodyStorageFileSystemSettings.VolumeName"/> is empty or white space.</exception>
    public MessageBodyStorageFileSystem(Action<MessageBodyStorageFileSystemSettings>? configure = null)
    {
        var settings = new MessageBodyStorageFileSystemSettings();
        configure?.Invoke(settings);

        if (settings.VolumeName is not null && string.IsNullOrWhiteSpace(settings.VolumeName))
        {
            throw new ArgumentException($"{nameof(MessageBodyStorageFileSystemSettings.VolumeName)} can't be empty. Leave it out to derive the name from the persistence resource and the schema.", nameof(configure));
        }

        volumeName = settings.VolumeName;
    }

    void IMessageBodyStorageProvider.ApplyTo(IResourceBuilder<ContainerResource> instance)
    {
        ArgumentNullException.ThrowIfNull(instance);

        var store = InstanceStore.Resolve(instance.Resource);
        // The generated name already contains the persistence resource name, so only the schema is added
        var volume = volumeName ?? VolumeNameGenerator.Generate(
            instance.ApplicationBuilder.CreateResourceBuilder(store.Persistence),
            $"{store.SchemaName}-bodies");

        instance
            .WithVolume(volume, MountPath)
            .WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.StorageType, "FileSystem")
            .WithEnvironment(PlatformEnvironment.ServiceControl.MessageBody.FileSystemStoragePath, StoragePath);
    }

    // The generated volume name is made of the persistence resource name and the schema name, like the store name
    string? IMessageBodyStorageProvider.DerivedLocation(InstanceStore store) =>
        volumeName is null ? $"{store.Name}-bodies" : null;
}
