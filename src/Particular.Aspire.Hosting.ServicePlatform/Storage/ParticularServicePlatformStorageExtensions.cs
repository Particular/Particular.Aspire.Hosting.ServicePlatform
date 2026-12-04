//extension methods should be in the Aspire hosting namespace as per https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/docs/aspire-integration-guide.md#naming-conventions
namespace Aspire.Hosting;

using System;
using System.Runtime.CompilerServices;
using global::Aspire.Hosting.ApplicationModel;
using Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;
using Particular.Aspire.Hosting.ServicePlatform.Persistence;
using Particular.Aspire.Hosting.ServicePlatform.Platform;
using Particular.Aspire.Hosting.ServicePlatform.Storage;

/// <summary>
/// Extension methods for configuring where ServiceControl stores its data for the Particular Service Platform within Aspire
/// </summary>
public static class ParticularServicePlatformStorageExtensions
{
    extension(IResourceBuilder<ParticularPlatformResource> platform)
    {
        /// <summary>
        /// Adds an internally managed RavenDB instance to the platform resource, for ServiceControl to store its data in.
        /// </summary>
        /// <param name="name">The aspire name for the resource</param>
        /// <returns>The configured RavenDB resource</returns>
        /// <exception cref="ArgumentException">Thrown if name is null or empty</exception>
        public IResourceBuilder<RavenDbPlatformPersistenceResource> AddStorageRavenDB(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);

            var db = platform.ApplicationBuilder
                .AddResource(new RavenDbPlatformPersistenceResource(name, platform.Resource))
                .WithImage("particular/servicecontrol-ravendb", "latest")
                .WithHttpEndpoint(targetPort: 8080, name: RavenDbPlatformPersistenceResource.PrimaryEndpointName)
                .WithUrlForEndpoint(RavenDbPlatformPersistenceResource.PrimaryEndpointName,
                    url => url.DisplayText = "Management Studio")
                .WithHttpHealthCheck("databases", endpointName: RavenDbPlatformPersistenceResource.PrimaryEndpointName);

            platform.WithStorageRavenDB(db);
            return db.WithParentRelationship(platform);
        }

        /// <summary>
        /// Attach an existing RavenDB instance to the platform resource, for ServiceControl to store its data in.
        /// </summary>
        /// <param name="storage">The RavenDB instance to attach</param>
        /// <returns>The configured platform resource</returns>
        /// <exception cref="ArgumentNullException">Thrown if storage is null</exception>
        public IResourceBuilder<ParticularPlatformResource> WithStorageRavenDB<TConnection>(
            IResourceBuilder<TConnection> storage)
            where TConnection : IResourceWithConnectionString
        {
            ArgumentNullException.ThrowIfNull(storage);

            return platform
                .WithAnnotation(new RavenDbPlatformPersistenceAnnotation(storage.Resource))
                .WithRelationship(storage.Resource, "Persistence");
        }

        /// <summary>
        /// Attach an existing SQL Server database to the platform resource, for ServiceControl Error and Audit instances to store their data in.
        /// </summary>
        /// <remarks>
        /// The database must exist, and the SQL Server must have Full-Text Search installed.
        /// https://docs.particular.net/servicecontrol/storage/sqlserver/
        /// </remarks>
        /// <param name="storage">The connection string resource for the database, for example from <c>AddConnectionString</c> or <c>AddAzureSqlServer().AddDatabase()</c>.</param>
        /// <param name="messageBodyStorage">Where the instances that use the database store message bodies, unless they set their own with <c>WithMessageBodyStorage</c>. See <see cref="MessageBodyStorageProvider"/> for how to choose.</param>
        /// <returns>The configured platform resource</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="storage"/> or <paramref name="messageBodyStorage"/> is null.</exception>
        /// <exception cref="ArgumentException">Thrown if <paramref name="messageBodyStorage"/> names its volume, container or key prefix.</exception>
        public IResourceBuilder<ParticularPlatformResource> WithStorageSqlServer<TConnection>(
            IResourceBuilder<TConnection> storage,
            MessageBodyStorageProvider messageBodyStorage)
            where TConnection : IResourceWithConnectionString
        {
            ArgumentNullException.ThrowIfNull(storage);
            ArgumentNullException.ThrowIfNull(messageBodyStorage);
            ThrowIfLocationIsNamed(messageBodyStorage);

            return platform
                .WithAnnotation(new SqlServerPlatformPersistenceAnnotation(storage.Resource, messageBodyStorage))
                .WithRelationship(storage.Resource, "Persistence");
        }

        /// <summary>
        /// Attach an existing PostgreSQL database to the platform resource, for ServiceControl Error and Audit instances to store their data in.
        /// </summary>
        /// <remarks>
        /// The database must exist.
        /// https://docs.particular.net/servicecontrol/storage/postgresql/
        /// </remarks>
        /// <param name="storage">The connection string resource for the database, for example from <c>AddPostgres().AddDatabase()</c> or <c>AddConnectionString</c>.</param>
        /// <param name="messageBodyStorage">Where the instances that use the database store message bodies, unless they set their own with <c>WithMessageBodyStorage</c>. See <see cref="MessageBodyStorageProvider"/> for how to choose.</param>
        /// <param name="configure">Callback for configuring token authentication. See <see cref="PostgreSqlStorageSettings"/>.</param>
        /// <returns>The configured platform resource</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="storage"/> or <paramref name="messageBodyStorage"/> is null.</exception>
        /// <exception cref="ArgumentException">Thrown if <paramref name="messageBodyStorage"/> names its volume, container or key prefix, or if <see cref="PostgreSqlStorageSettings.Username"/> or <see cref="PostgreSqlStorageSettings.TokenScope"/> is set without the token authentication method it applies to.</exception>
        public IResourceBuilder<ParticularPlatformResource> WithStoragePostgreSql<TConnection>(
            IResourceBuilder<TConnection> storage,
            MessageBodyStorageProvider messageBodyStorage,
            Action<PostgreSqlStorageSettings>? configure = null)
            where TConnection : IResourceWithConnectionString
        {
            ArgumentNullException.ThrowIfNull(storage);
            ArgumentNullException.ThrowIfNull(messageBodyStorage);
            ThrowIfLocationIsNamed(messageBodyStorage);

            var settings = new PostgreSqlStorageSettings();
            configure?.Invoke(settings);

            if (settings.TokenAuthentication is null && (settings.Username is not null || settings.TokenScope is not null))
            {
                throw new ArgumentException(
                    $"{nameof(PostgreSqlStorageSettings.Username)} and {nameof(PostgreSqlStorageSettings.TokenScope)} only apply to token authentication. Set {nameof(PostgreSqlStorageSettings.TokenAuthentication)}, or put the user name in the connection string.",
                    nameof(configure));
            }

            if (settings.TokenScope is not null && settings.TokenAuthentication != PostgreSqlTokenAuthentication.AzureEntraId)
            {
                throw new ArgumentException(
                    $"{nameof(PostgreSqlStorageSettings.TokenScope)} only applies to {nameof(PostgreSqlTokenAuthentication)}.{nameof(PostgreSqlTokenAuthentication.AzureEntraId)}.",
                    nameof(configure));
            }

            return platform
                .WithAnnotation(new PostgreSqlPlatformPersistenceAnnotation(
                    storage.Resource,
                    messageBodyStorage,
                    settings.TokenAuthentication,
                    settings.Username,
                    settings.TokenScope))
                .WithRelationship(storage.Resource, "Persistence");
        }
    }

    // The message body storage of a database is used by the instances in all its schemas, and instances in different schemas must
    // not share a location, because retention deletes bodies by time period for the whole location, including those of the other
    // schema (see InstanceStore). So it can't name the location, which each schema derives instead. A named location can be set
    // on an instance.
    static void ThrowIfLocationIsNamed(MessageBodyStorageProvider messageBodyStorage, [CallerArgumentExpression(nameof(messageBodyStorage))] string? paramName = null)
    {
        if (messageBodyStorage.HasExplicitLocation)
        {
            throw new ArgumentException(
                "The message body storage of a database is used by the instances in all its schemas, so it can't name the volume, container or key prefix. " +
                "Leave the name out, so that each schema gets its own location, or set a named location on an instance with WithMessageBodyStorage.",
                paramName);
        }
    }
}
