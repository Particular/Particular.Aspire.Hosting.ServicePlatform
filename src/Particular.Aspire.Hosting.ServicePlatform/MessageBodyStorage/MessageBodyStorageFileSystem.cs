namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

using System;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using Persistence;

/// <summary>
/// Stores message bodies on a named volume.
/// </summary>
/// <remarks>
/// Instances that store their data in the same database and schema get the same volume, and other instances get a different one.
/// The volume is only shared where the containers run on the same host, such as with Docker Compose. When the application is
/// published to Azure Container Apps, each instance's volume becomes its own Azure Files share, in a storage account the
/// deployment adds. Audit instances that share a database and schema then don't share bodies, so give them a shared
/// <see cref="MessageBodyStorageAzureBlob"/> or <see cref="MessageBodyStorageS3"/> location instead.
/// </remarks>
/// <param name="volumeName">The volume name. When not provided, the name is derived from the persistence resource and the schema.</param>
public sealed class MessageBodyStorageFileSystem(string? volumeName = null) : IMessageBodyStorageProvider
{
    // The images run as a non-root user that owns its home directory. A volume mounted there takes that ownership when it's
    // created, so the user can write to it. A volume mounted at a path the image doesn't have is owned by root instead.
    internal const string MountPath = "/home/app";
    internal const string StoragePath = MountPath + "/bodies";

    internal bool HasExplicitLocation => volumeName is not null;

    // Identifies where the bodies of a store go, so the locations of instances can be compared. A generated volume name starts
    // with the application's name, so it can't be the same as an explicit one.
    internal string Location(InstanceStore store) =>
        volumeName is not null ? $"volume:{volumeName}" : $"generated-volume:{store.Name}";

    /// <inheritdoc />
    public void ApplyTo(IResourceBuilder<ContainerResource> instance)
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
}
