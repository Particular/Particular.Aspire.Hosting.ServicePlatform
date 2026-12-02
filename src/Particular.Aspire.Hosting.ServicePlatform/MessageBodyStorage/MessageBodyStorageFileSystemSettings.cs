namespace Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;

/// <summary>
/// Optional settings for <see cref="MessageBodyStorageFileSystem"/>.
/// </summary>
public sealed class MessageBodyStorageFileSystemSettings
{
    /// <summary>
    /// The volume name. When not set, the name is derived from the persistence resource and the schema.
    /// </summary>
    public string? VolumeName { get; set; }
}
