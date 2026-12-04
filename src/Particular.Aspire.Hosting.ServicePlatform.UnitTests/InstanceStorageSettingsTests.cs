namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using NUnit.Framework;
using TestResources;

public class InstanceStorageSettingsTests
{
    [Test, CancelAfter(30_000)]
    public void Should_reject_a_schema_on_a_RavenDB_instance(CancellationToken cancellationToken = default)
    {
        var exception = Assert.ThrowsAsync<InvalidOperationException>(() => Publish(platform =>
        {
            var persistence = platform.AddPersistenceRavenDb("ravendb");
            platform.AddServiceControlErrorInstance("error", persistence)
                .WithDatabaseSchema("errors");
        }, cancellationToken));

        Assert.That(exception.Message, Does.Contain("'error' doesn't use SQL Server or PostgreSQL persistence"));
    }

    [Test, CancelAfter(30_000)]
    public void Should_reject_message_body_storage_on_a_RavenDB_instance(CancellationToken cancellationToken = default)
    {
        var exception = Assert.ThrowsAsync<InvalidOperationException>(() => Publish(platform =>
        {
            var persistence = platform.AddPersistenceRavenDb("ravendb");
            var error = platform.AddServiceControlErrorInstance("error", persistence);
            platform.AddServiceControlAuditInstance("audit", error, persistence)
                .WithMessageBodyStorage(new MessageBodyStorageFileSystem());
        }, cancellationToken));

        Assert.That(exception.Message, Does.Contain("'audit' doesn't use SQL Server or PostgreSQL persistence"));
    }

    [Test, CancelAfter(30_000)]
    public void Should_reject_an_error_and_an_audit_instance_in_the_same_schema(CancellationToken cancellationToken = default)
    {
        var exception = Assert.ThrowsAsync<InvalidOperationException>(() => Publish(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("error", database)
                .WithDatabaseSchema("sc_audit");
            platform.AddServiceControlAuditInstance("audit", error, database);
        }, cancellationToken));

        Assert.That(exception.Message, Does.Contain("'audit' and 'error' both store their data in schema 'sc_audit' of 'servicecontrol-db'"));
    }

    [TestCase("SqlServer", "DBO")]
    [TestCase("PostgreSql", "public")]
    public void Should_reject_an_audit_instance_in_the_default_schema_of_the_error_instance(string engine, string auditSchema)
    {
        Assert.ThrowsAsync<InvalidOperationException>(() => Publish(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            _ = engine == "SqlServer"
                ? platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem())
                : platform.WithPersistencePostgreSql(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit", error, database)
                .WithDatabaseSchema(auditSchema);
        }, CancellationToken.None));
    }

    [Test, CancelAfter(30_000)]
    public void Should_allow_an_error_and_an_audit_instance_in_different_databases_with_the_same_schema(CancellationToken cancellationToken = default)
    {
        Assert.DoesNotThrowAsync(() => Publish(platform =>
        {
            var errorDatabase = platform.ApplicationBuilder.AddDummyConnectionString("error-db");
            var auditDatabase = platform.ApplicationBuilder.AddDummyConnectionString("audit-db");
            platform.WithPersistenceSqlServer(errorDatabase, new MessageBodyStorageFileSystem()).WithPersistenceSqlServer(auditDatabase, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("error", errorDatabase)
                .WithDatabaseSchema("servicecontrol");
            platform.AddServiceControlAuditInstance("audit", error, auditDatabase)
                .WithDatabaseSchema("servicecontrol");
        }, cancellationToken));
    }

    [Test, CancelAfter(30_000)]
    public void Should_use_the_persistence_the_instance_ends_up_with(CancellationToken cancellationToken = default)
    {
        IResource? error = null;

        Assert.DoesNotThrowAsync(() => Publish(platform =>
        {
            var ravenDb = platform.AddPersistenceRavenDb("ravendb");
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

            // The schema is set while the instance still uses RavenDB
            error = platform.AddServiceControlErrorInstance("error", ravenDb)
                .WithDatabaseSchema("errors")
                .WithPersistence(database)
                .Resource;
        }, cancellationToken));

        Assert.That(error!.TryGetLastAnnotation<ContainerMountAnnotation>(out var volume), Is.True);
        Assert.That(volume!.Source, Does.EndWith("-servicecontrol-db-errors-bodies"));
    }

    [Test]
    public void Should_require_both_S3_keys_or_neither()
    {
        var key = ReferenceExpression.Create($"key");

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => _ = new MessageBodyStorageS3(ReferenceExpression.Create($"bucket"), accessKeyId: key));
            Assert.Throws<ArgumentException>(() => _ = new MessageBodyStorageS3(ReferenceExpression.Create($"bucket"), secretAccessKey: key));
            Assert.DoesNotThrow(() => _ = new MessageBodyStorageS3(ReferenceExpression.Create($"bucket")));
        }
    }

    static async Task Publish(Action<IResourceBuilder<Platform.ParticularPlatformResource>> configure, CancellationToken cancellationToken)
    {
        using var context = new TestPublishingContext();
        var builder = context.Builder;
        builder.AddDockerComposeEnvironment("compose");

        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportAzureServiceBus(builder.AddDummyConnectionString("transport-connection"));

        configure(platform);

        var app = builder.Build();
        await app.RunAsync(cancellationToken).ConfigureAwait(false);
    }
}
