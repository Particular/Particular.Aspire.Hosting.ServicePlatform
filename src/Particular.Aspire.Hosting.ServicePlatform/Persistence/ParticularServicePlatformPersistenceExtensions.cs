//extension methods should be in the Aspire hosting namespace as per https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/docs/aspire-integration-guide.md#naming-conventions
namespace Aspire.Hosting;

using System;
using global::Aspire.Hosting.ApplicationModel;
using Particular.Aspire.Hosting.ServicePlatform.Persistence;
using Particular.Aspire.Hosting.ServicePlatform.Platform;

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
        public IResourceBuilder<RavenDbPlatformPersistenceResource> AddPersistenceRavenDb(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);

            var db = platform.ApplicationBuilder
                .AddResource(new RavenDbPlatformPersistenceResource(name, platform.Resource))
                .WithImage("particular/servicecontrol-ravendb", "latest")
                .WithHttpEndpoint(targetPort: 8080, name: RavenDbPlatformPersistenceResource.PrimaryEndpointName)
                .WithUrlForEndpoint(RavenDbPlatformPersistenceResource.PrimaryEndpointName,
                    url => url.DisplayText = "Management Studio")
                .WithHttpHealthCheck("databases", endpointName: RavenDbPlatformPersistenceResource.PrimaryEndpointName);

            platform.WithPersistenceRavenDb(db);
            return db.WithParentRelationship(platform);
        }

        /// <summary>
        /// Attach an existing RavenDB persistence instance to the platform resource.
        /// </summary>
        /// <param name="persistence">The RavenDB persistence instance to attach</param>
        /// <returns>The configured platform resource</returns>
        /// <exception cref="ArgumentNullException">Thrown if persistence is null</exception>
        public IResourceBuilder<ParticularPlatformResource> WithPersistenceRavenDb<TConnection>(
            IResourceBuilder<TConnection> persistence)
            where TConnection : IResourceWithConnectionString
        {
            ArgumentNullException.ThrowIfNull(persistence);

            return platform
                .WithAnnotation(new RavenDbPlatformPersistenceAnnotation(persistence.Resource))
                .WithRelationship(persistence.Resource, "Persistence");
        }

        /// <summary>
        /// Attach an existing SQL Server database to the platform resource as persistence for ServiceControl Error and Audit instances.
        /// </summary>
        /// <remarks>
        /// The database must exist, and the SQL Server must have Full-Text Search installed.
        /// Each instance that uses it stores message bodies outside the database: on a volume by default,
        /// or in the location set with <c>WithMessageBodyStorage</c>.
        /// https://docs.particular.net/servicecontrol/storage/sqlserver/
        /// </remarks>
        /// <param name="persistence">The connection string resource for the database, for example from <c>AddConnectionString</c> or <c>AddAzureSqlServer().AddDatabase()</c>.</param>
        /// <returns>The configured platform resource</returns>
        /// <exception cref="ArgumentNullException">Thrown if persistence is null</exception>
        public IResourceBuilder<ParticularPlatformResource> WithPersistenceSqlServer<TConnection>(
            IResourceBuilder<TConnection> persistence)
            where TConnection : IResourceWithConnectionString
        {
            ArgumentNullException.ThrowIfNull(persistence);

            return platform
                .WithAnnotation(new SqlServerPlatformPersistenceAnnotation(persistence.Resource))
                .WithRelationship(persistence.Resource, "Persistence");
        }

        /// <summary>
        /// Attach an existing PostgreSQL database to the platform resource as persistence for ServiceControl Error and Audit instances.
        /// </summary>
        /// <remarks>
        /// The database must exist. Each instance that uses it stores message bodies outside the database: on a volume by default,
        /// or in the location set with <c>WithMessageBodyStorage</c>.
        /// https://docs.particular.net/servicecontrol/storage/postgresql/
        /// </remarks>
        /// <param name="persistence">The connection string resource for the database, for example from <c>AddPostgres().AddDatabase()</c> or <c>AddConnectionString</c>.</param>
        /// <returns>The configured platform resource</returns>
        /// <exception cref="ArgumentNullException">Thrown if persistence is null</exception>
        public IResourceBuilder<ParticularPlatformResource> WithPersistencePostgreSql<TConnection>(
            IResourceBuilder<TConnection> persistence)
            where TConnection : IResourceWithConnectionString
        {
            ArgumentNullException.ThrowIfNull(persistence);

            return platform
                .WithAnnotation(new PostgreSqlPlatformPersistenceAnnotation(persistence.Resource))
                .WithRelationship(persistence.Resource, "Persistence");
        }
    }
}