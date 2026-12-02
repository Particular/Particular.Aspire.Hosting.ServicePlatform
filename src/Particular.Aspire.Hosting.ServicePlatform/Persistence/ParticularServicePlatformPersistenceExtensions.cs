//extension methods should be in the Aspire hosting namespace as per https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/docs/aspire-integration-guide.md#naming-conventions
namespace Aspire.Hosting;

using System;
using System.Runtime.CompilerServices;
using global::Aspire.Hosting.ApplicationModel;
using Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;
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
        /// https://docs.particular.net/servicecontrol/storage/sqlserver/
        /// </remarks>
        /// <param name="persistence">The connection string resource for the database, for example from <c>AddConnectionString</c> or <c>AddAzureSqlServer().AddDatabase()</c>.</param>
        /// <param name="messageBodyStorage">Where the instances that use the database store message bodies, unless they set their own with <c>WithMessageBodyStorage</c>. See <see cref="IMessageBodyStorageProvider"/> for how to choose.</param>
        /// <returns>The configured platform resource</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="persistence"/> or <paramref name="messageBodyStorage"/> is null.</exception>
        /// <exception cref="ArgumentException">Thrown if <paramref name="messageBodyStorage"/> names its volume, container or key prefix.</exception>
        public IResourceBuilder<ParticularPlatformResource> WithPersistenceSqlServer<TConnection>(
            IResourceBuilder<TConnection> persistence,
            IMessageBodyStorageProvider messageBodyStorage)
            where TConnection : IResourceWithConnectionString
        {
            ArgumentNullException.ThrowIfNull(persistence);
            ThrowIfLocationIsNamed(messageBodyStorage);

            return platform
                .WithAnnotation(new SqlServerPlatformPersistenceAnnotation(persistence.Resource, messageBodyStorage))
                .WithRelationship(persistence.Resource, "Persistence");
        }

        /// <summary>
        /// Attach an existing PostgreSQL database to the platform resource as persistence for ServiceControl Error and Audit instances.
        /// </summary>
        /// <remarks>
        /// The database must exist.
        /// https://docs.particular.net/servicecontrol/storage/postgresql/
        /// </remarks>
        /// <param name="persistence">The connection string resource for the database, for example from <c>AddPostgres().AddDatabase()</c> or <c>AddConnectionString</c>.</param>
        /// <param name="messageBodyStorage">Where the instances that use the database store message bodies, unless they set their own with <c>WithMessageBodyStorage</c>. See <see cref="IMessageBodyStorageProvider"/> for how to choose.</param>
        /// <param name="configure">Callback for configuring token authentication. See <see cref="PostgreSqlPersistenceSettings"/>.</param>
        /// <returns>The configured platform resource</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="persistence"/> or <paramref name="messageBodyStorage"/> is null.</exception>
        /// <exception cref="ArgumentException">Thrown if <paramref name="messageBodyStorage"/> names its volume, container or key prefix, or if <see cref="PostgreSqlPersistenceSettings.Username"/> or <see cref="PostgreSqlPersistenceSettings.TokenScope"/> is set without the token authentication method it applies to.</exception>
        public IResourceBuilder<ParticularPlatformResource> WithPersistencePostgreSql<TConnection>(
            IResourceBuilder<TConnection> persistence,
            IMessageBodyStorageProvider messageBodyStorage,
            Action<PostgreSqlPersistenceSettings>? configure = null)
            where TConnection : IResourceWithConnectionString
        {
            ArgumentNullException.ThrowIfNull(persistence);
            ThrowIfLocationIsNamed(messageBodyStorage);

            var settings = new PostgreSqlPersistenceSettings();
            configure?.Invoke(settings);

            if (settings.TokenAuthentication is null && (settings.Username is not null || settings.TokenScope is not null))
            {
                throw new ArgumentException(
                    $"{nameof(PostgreSqlPersistenceSettings.Username)} and {nameof(PostgreSqlPersistenceSettings.TokenScope)} only apply to token authentication. Set {nameof(PostgreSqlPersistenceSettings.TokenAuthentication)}, or put the user name in the connection string.",
                    nameof(configure));
            }

            if (settings.TokenScope is not null && settings.TokenAuthentication != PostgreSqlTokenAuthentication.AzureEntraId)
            {
                throw new ArgumentException(
                    $"{nameof(PostgreSqlPersistenceSettings.TokenScope)} only applies to {nameof(PostgreSqlTokenAuthentication)}.{nameof(PostgreSqlTokenAuthentication.AzureEntraId)}.",
                    nameof(configure));
            }

            return platform
                .WithAnnotation(new PostgreSqlPlatformPersistenceAnnotation(
                    persistence.Resource,
                    messageBodyStorage,
                    settings.TokenAuthentication,
                    settings.Username,
                    settings.TokenScope))
                .WithRelationship(persistence.Resource, "Persistence");
        }
    }

    // The message body storage of a database is used by the instances in all its schemas, and instances in different schemas must
    // not share a location, because retention deletes bodies by time period for the whole location, including those of the other
    // schema (see InstanceStore). So it can't name the location, which each schema derives instead. A named location can be set
    // on an instance.
    static void ThrowIfLocationIsNamed(IMessageBodyStorageProvider messageBodyStorage, [CallerArgumentExpression(nameof(messageBodyStorage))] string? paramName = null)
    {
        ArgumentNullException.ThrowIfNull(messageBodyStorage, paramName);

        var hasExplicitLocation = messageBodyStorage switch
        {
            MessageBodyStorageFileSystem fileSystem => fileSystem.HasExplicitLocation,
            MessageBodyStorageAzureBlob azureBlob => azureBlob.HasExplicitLocation,
            MessageBodyStorageS3 s3 => s3.HasExplicitLocation,
            _ => false
        };

        if (hasExplicitLocation)
        {
            throw new ArgumentException(
                "The message body storage of a database is used by the instances in all its schemas, so it can't name the volume, container or key prefix. " +
                "Leave the name out, so that each schema gets its own location, or set a named location on an instance with WithMessageBodyStorage.",
                paramName);
        }
    }
}