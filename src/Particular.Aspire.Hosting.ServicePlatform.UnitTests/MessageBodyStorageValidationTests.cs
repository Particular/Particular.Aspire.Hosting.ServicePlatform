namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NUnit.Framework;
using Platform;
using TestResources;

// Combinations of persistence and message body storage that start, but lose message bodies, are logged as warnings
public class MessageBodyStorageValidationTests
{
    // On Azure Container Apps, each container app gets its own file share, so audit instances that share a schema don't
    // share the bodies on a volume, and the Error instance only queries one of them
    [Test, CancelAfter(30_000)]
    public async Task Should_warn_when_audit_instances_that_share_a_schema_use_a_volume_on_Azure_Container_Apps(CancellationToken cancellationToken = default)
    {
        var warnings = await PublishAndGetWarnings(AzureContainerApps, platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit-one", error, database);
            platform.AddServiceControlAuditInstance("audit-two", error, database);
        }, cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Has.Exactly(1).Contains("'audit-one', 'audit-two' store their data in schema 'sc_audit' of 'servicecontrol-db', and their message bodies on a volume"));
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_not_warn_when_audit_instances_that_share_a_schema_use_a_volume_with_Docker_Compose(CancellationToken cancellationToken = default)
    {
        var warnings = await PublishAndGetWarnings(DockerCompose, platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit-one", error, database);
            platform.AddServiceControlAuditInstance("audit-two", error, database);
        }, cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Is.Empty);
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_not_warn_when_audit_instances_that_share_a_schema_use_Azure_Blob_Storage_on_Azure_Container_Apps(CancellationToken cancellationToken = default)
    {
        var warnings = await PublishAndGetWarnings(AzureContainerApps, platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database,
                MessageBodyStorageAzureBlob.FromConnectionString(platform.ApplicationBuilder.AddDummyConnectionString("blobs").Resource));

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit-one", error, database);
            platform.AddServiceControlAuditInstance("audit-two", error, database);
        }, cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Is.Empty);
    }

    // Each instance has its own share, but no other instance needs its bodies
    [Test, CancelAfter(30_000)]
    public async Task Should_not_warn_when_instances_in_their_own_schemas_use_a_volume_on_Azure_Container_Apps(CancellationToken cancellationToken = default)
    {
        var warnings = await PublishAndGetWarnings(AzureContainerApps, platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit", error, database);
        }, cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Is.Empty);
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_warn_when_audit_instances_that_share_a_schema_store_bodies_in_different_locations(CancellationToken cancellationToken = default)
    {
        var warnings = await PublishAndGetWarnings(DockerCompose, platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit-one", error, database);
            platform.AddServiceControlAuditInstance("audit-two", error, database)
                .WithMessageBodyStorage(new MessageBodyStorageS3(ReferenceExpression.Create($"bodies-bucket")));
        }, cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Has.Exactly(1).Contains("'audit-one', 'audit-two' store their data in schema 'sc_audit' of 'servicecontrol-db', but their message bodies in different locations"));
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_warn_when_instances_in_different_schemas_are_given_the_same_location(CancellationToken cancellationToken = default)
    {
        var warnings = await PublishAndGetWarnings(DockerCompose, platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("error", database)
                .WithMessageBodyStorage(new MessageBodyStorageFileSystem("bodies"));
            platform.AddServiceControlAuditInstance("audit", error, database)
                .WithMessageBodyStorage(new MessageBodyStorageFileSystem("bodies"));
        }, cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Has.Exactly(1).Contains("'error', 'audit' store their data in different schemas ('dbo' of 'servicecontrol-db', 'sc_audit' of 'servicecontrol-db'), but their message bodies in the same location"));
    }

    // Derived names only use lowercase letters, digits and hyphens, so audit_one and audit-one get the same one
    [Test, CancelAfter(30_000)]
    public async Task Should_warn_when_the_locations_derived_for_different_schemas_are_the_same(CancellationToken cancellationToken = default)
    {
        var warnings = await PublishAndGetWarnings(DockerCompose, platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit-one", error, database)
                .WithDatabaseSchema("audit_one");
            platform.AddServiceControlAuditInstance("audit-two", error, database)
                .WithDatabaseSchema("audit-one");
        }, cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Has.Exactly(1).Contains("'audit-one', 'audit-two' store their data in different schemas ('audit_one' of 'servicecontrol-db', 'audit-one' of 'servicecontrol-db'), but their message bodies in the same location"));
    }

    static void DockerCompose(IDistributedApplicationBuilder builder) => builder.AddDockerComposeEnvironment("compose");

    static void AzureContainerApps(IDistributedApplicationBuilder builder) => builder.AddAzureContainerAppEnvironment("aca");

    // The message body storage warnings logged while the application is published
    static async Task<string[]> PublishAndGetWarnings(
        Action<IDistributedApplicationBuilder> addEnvironment,
        Action<IResourceBuilder<ParticularPlatformResource>> configure,
        CancellationToken cancellationToken)
    {
        var collector = new FakeLogCollector();

        using var context = new TestPublishingContext();
        var builder = context.Builder;
        builder.Services.AddLogging(logging => logging.AddProvider(new FakeLoggerProvider(collector)));
        addEnvironment(builder);

        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportAzureServiceBus(builder.AddDummyConnectionString("transport-connection"));

        configure(platform);

        var app = builder.Build();
        await app.RunAsync(cancellationToken).ConfigureAwait(false);

        return [.. collector.GetSnapshot()
            .Where(record => record.Level == LogLevel.Warning && record.Message.Contains("message bodies", StringComparison.Ordinal))
            .Select(record => record.Message)];
    }
}
