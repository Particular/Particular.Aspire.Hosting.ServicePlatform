namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using NUnit.Framework;
using Platform;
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
            platform.WithPersistenceSqlServer(database);

            var error = platform.AddServiceControlErrorInstance("error", database)
                .WithDatabaseSchema("sc_audit");
            platform.AddServiceControlAuditInstance("audit", error, database);
        }, cancellationToken));

        Assert.That(exception.Message, Does.Contain("'audit' and 'error' both store their data in schema 'sc_audit' of 'servicecontrol-db'"));
    }

    [TestCase("SqlServer", "DBO")]
    [TestCase("PostgreSql", "public")]
    [CancelAfter(30_000)]
    public void Should_reject_an_audit_instance_in_the_default_schema_of_the_error_instance(string engine, string auditSchema, CancellationToken cancellationToken = default) =>
        Assert.ThrowsAsync<InvalidOperationException>(() => Publish(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            _ = engine == "SqlServer"
                ? platform.WithPersistenceSqlServer(database)
                : platform.WithPersistencePostgreSql(database);

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit", error, database)
                .WithDatabaseSchema(auditSchema);
        }, cancellationToken));

    [Test, CancelAfter(30_000)]
    public void Should_allow_an_error_and_an_audit_instance_in_different_databases_with_the_same_schema(CancellationToken cancellationToken = default) =>
        Assert.DoesNotThrowAsync(() => Publish(platform =>
        {
            var errorDatabase = platform.ApplicationBuilder.AddDummyConnectionString("error-db");
            var auditDatabase = platform.ApplicationBuilder.AddDummyConnectionString("audit-db");
            platform.WithPersistenceSqlServer(errorDatabase).WithPersistenceSqlServer(auditDatabase);

            var error = platform.AddServiceControlErrorInstance("error", errorDatabase)
                .WithDatabaseSchema("servicecontrol");
            platform.AddServiceControlAuditInstance("audit", error, auditDatabase)
                .WithDatabaseSchema("servicecontrol");
        }, cancellationToken));

    [Test, CancelAfter(30_000)]
    public void Should_use_the_persistence_the_instance_ends_up_with(CancellationToken cancellationToken = default)
    {
        IResource? error = null;

        Assert.DoesNotThrowAsync(() => Publish(platform =>
        {
            var ravenDb = platform.AddPersistenceRavenDb("ravendb");
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database);

            // The schema is set while the instance still uses RavenDB
            error = platform.AddServiceControlErrorInstance("error", ravenDb)
                .WithDatabaseSchema("errors")
                .WithPersistence(database)
                .Resource;
        }, cancellationToken));

        var instance = error!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(instance.TryGetLastAnnotation<ContainerMountAnnotation>(out var volume), Is.True);
            Assert.That(volume!.Source, Does.EndWith("-servicecontrol-db-errors-bodies"));

            // The persistence set first is replaced, so the instance doesn't wait for it
            Assert.That(instance.Annotations.OfType<WaitAnnotation>().Select(wait => wait.Resource.Name),
                Does.Not.Contain("ravendb"));
            Assert.That(instance.Annotations.OfType<ResourceRelationshipAnnotation>().Where(relationship => relationship.Type == "Persistence").Select(relationship => relationship.Resource.Name),
                Is.EqualTo(new[] { "servicecontrol-db" }));
        }
    }

    // Retention deletes the bodies of a store by time period, so instances in different stores must not share a location
    [Test, CancelAfter(30_000)]
    public void Should_reject_different_schemas_that_derive_the_same_body_location(CancellationToken cancellationToken = default)
    {
        var exception = Assert.ThrowsAsync<InvalidOperationException>(() => Publish(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database);

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit-one", error, database)
                .WithDatabaseSchema("audit_one");
            platform.AddServiceControlAuditInstance("audit-two", error, database)
                .WithDatabaseSchema("audit-one");
        }, cancellationToken));

        Assert.That(exception.Message, Does.Contain("the message body location derived from them is the same: 'servicecontrol-db-audit-one-bodies'"));
    }

    [Test, CancelAfter(30_000)]
    public void Should_allow_different_schemas_that_derive_the_same_body_location_when_one_is_set_explicitly(CancellationToken cancellationToken = default) =>
        Assert.DoesNotThrowAsync(() => Publish(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database);

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit-one", error, database)
                .WithDatabaseSchema("audit_one");
            platform.AddServiceControlAuditInstance("audit-two", error, database)
                .WithDatabaseSchema("audit-one")
                .WithMessageBodyStorage(new MessageBodyStorageFileSystem(settings => settings.VolumeName = "audit-two-bodies"));
        }, cancellationToken));

    [Test, CancelAfter(30_000)]
    public async Task Should_keep_long_container_names_unique_to_the_store(CancellationToken cancellationToken = default)
    {
        const string longSchema = "audit_instance_with_a_schema_name_that_is_far_too_long_for_a_container";

        var compose = await TestPublishingContext.PublishPlatform(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database);
            var blobs = platform.ApplicationBuilder.AddDummyConnectionString("blobs");

            var error = platform.AddServiceControlErrorInstance("error", database)
                .WithMessageBodyStorage(MessageBodyStorageAzureBlob.FromConnectionString(blobs.Resource));
            platform.AddServiceControlAuditInstance("audit-one", error, database)
                .WithDatabaseSchema(longSchema + "_one")
                .WithMessageBodyStorage(MessageBodyStorageAzureBlob.FromConnectionString(blobs.Resource));
            platform.AddServiceControlAuditInstance("audit-two", error, database)
                .WithDatabaseSchema(longSchema + "_two")
                .WithMessageBodyStorage(MessageBodyStorageAzureBlob.FromConnectionString(blobs.Resource));
        }, cancellationToken).ConfigureAwait(false);

        const string key = "MESSAGEBODY_AZURE_CONTAINERNAME: ";
        var containers = compose
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.StartsWith(key, StringComparison.Ordinal))
            .Select(line => line[key.Length..].Trim('"'))
            .ToArray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(containers, Has.Length.EqualTo(3));
            Assert.That(containers, Is.Unique);
            Assert.That(containers, Has.All.Length.LessThanOrEqualTo(63));
            Assert.That(containers, Has.All.Match("^[a-z0-9]+(-[a-z0-9]+)*$"));
        }
    }

    [Test]
    public void Should_require_both_S3_keys_or_neither()
    {
        var bucket = ReferenceExpression.Create($"bucket");
        var key = ReferenceExpression.Create($"key");

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => _ = new MessageBodyStorageS3(bucket, settings => settings.AccessKeyId = key));
            Assert.Throws<ArgumentException>(() => _ = new MessageBodyStorageS3(bucket, settings => settings.SecretAccessKey = key));
            Assert.DoesNotThrow(() => _ = new MessageBodyStorageS3(bucket));
        }
    }

    [Test]
    public void Should_reject_empty_body_location_names()
    {
        var blobs = ReferenceExpression.Create($"blobs");

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => _ = new MessageBodyStorageFileSystem(settings => settings.VolumeName = " "));
            Assert.Throws<ArgumentException>(() => _ = MessageBodyStorageAzureBlob.FromConnectionString(blobs, settings => settings.ContainerName = ""));
            Assert.Throws<ArgumentException>(() => _ = MessageBodyStorageAzureBlob.FromServiceUri(blobs, settings => settings.ContainerName = ""));
        }
    }

    [Test]
    public void Should_reject_a_managed_identity_with_a_connection_string() =>
        Assert.Throws<ArgumentException>(() => _ = MessageBodyStorageAzureBlob.FromConnectionString(
            ReferenceExpression.Create($"blobs"),
            settings => settings.ManagedIdentityClientId = ReferenceExpression.Create($"client-id")));

    static Task Publish(Action<IResourceBuilder<ParticularPlatformResource>> configure, CancellationToken cancellationToken) =>
        TestPublishingContext.PublishPlatform(configure, cancellationToken);
}
