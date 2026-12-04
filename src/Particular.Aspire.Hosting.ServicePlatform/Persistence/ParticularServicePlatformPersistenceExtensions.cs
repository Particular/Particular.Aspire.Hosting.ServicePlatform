//extension methods should be in the Aspire hosting namespace as per https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/docs/aspire-integration-guide.md#naming-conventions
namespace Aspire.Hosting;

using System;
using global::Aspire.Hosting.ApplicationModel;
using Particular.Aspire.Hosting.ServicePlatform.Persistence;
using Particular.Aspire.Hosting.ServicePlatform.Platform;
using Particular.Obsoletes;

/// <summary>
/// Extension methods for configuring persistence instances for the Particular Service Platform within Aspire
/// </summary>
public static class ParticularServicePlatformPersistenceExtensions
{
    extension(IResourceBuilder<ParticularPlatformResource> platform)
    {
        /// <summary>
        /// Adds an internally managed RavenDB persistence instance to the platform resource.
        /// </summary>
        /// <param name="name">The aspire name for the resource</param>
        /// <returns>The configured RavenDB resource</returns>
        /// <exception cref="ArgumentException">Thrown if name is null or empty</exception>
        [ObsoleteMetadata(Message = "Persistence is renamed to storage, the term ServiceControl uses", ReplacementTypeOrMember = "AddStorageRavenDB", TreatAsErrorFromVersion = "2", RemoveInVersion = "3")]
        [Obsolete("Persistence is renamed to storage, the term ServiceControl uses. Use 'AddStorageRavenDB' instead. Will be treated as an error from version 2.0.0. Will be removed in version 3.0.0.", false)]
        public IResourceBuilder<RavenDbPlatformPersistenceResource> AddPersistenceRavenDb(string name) =>
            platform.AddStorageRavenDB(name);

        /// <summary>
        /// Attach an existing RavenDB persistence instance to the platform resource.
        /// </summary>
        /// <param name="persistence">The RavenDB persistence instance to attach</param>
        /// <returns>The configured platform resource</returns>
        /// <exception cref="ArgumentNullException">Thrown if persistence is null</exception>
        [ObsoleteMetadata(Message = "Persistence is renamed to storage, the term ServiceControl uses", ReplacementTypeOrMember = "WithStorageRavenDB", TreatAsErrorFromVersion = "2", RemoveInVersion = "3")]
        [Obsolete("Persistence is renamed to storage, the term ServiceControl uses. Use 'WithStorageRavenDB' instead. Will be treated as an error from version 2.0.0. Will be removed in version 3.0.0.", false)]
        public IResourceBuilder<ParticularPlatformResource> WithPersistenceRavenDb<TConnection>(
            IResourceBuilder<TConnection> persistence)
            where TConnection : IResourceWithConnectionString =>
            platform.WithStorageRavenDB(persistence);
    }
}
