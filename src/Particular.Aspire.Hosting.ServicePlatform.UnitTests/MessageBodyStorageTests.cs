namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using NUnit.Framework;
using Platform;
using TestResources;
using YamlDotNet.RepresentationModel;

// SQL Server and PostgreSQL keep message bodies outside the database, and no location works on every host, so the message body
// storage is a required argument when the persistence is registered
public class MessageBodyStorageTests
{
    [Test, CancelAfter(30_000)]
    public async Task Should_use_the_message_body_storage_of_the_persistence_unless_the_instance_sets_its_own(CancellationToken cancellationToken = default)
    {
        var services = await PublishAndGetComposeServices(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database,
                MessageBodyStorageAzureBlob.FromConnectionString(platform.ApplicationBuilder.AddDummyConnectionString("blobs").Resource));

            var error = platform.AddServiceControlErrorInstance("error", database);
            platform.AddServiceControlAuditInstance("audit", error, database)
                .WithMessageBodyStorage(new MessageBodyStorageS3(ReferenceExpression.Create($"bodies-bucket")));
        }, cancellationToken).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Environment(services, "error", "MESSAGEBODY_STORAGETYPE"), Is.EqualTo("AzureBlob"));
            Assert.That(Environment(services, "error", "MESSAGEBODY_AZURE_CONTAINERNAME"), Is.EqualTo("servicecontrol-db-dbo-bodies"));
            Assert.That(Environment(services, "audit", "MESSAGEBODY_STORAGETYPE"), Is.EqualTo("S3"));
        }
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_use_the_message_body_storage_of_the_database_each_instance_uses(CancellationToken cancellationToken = default)
    {
        var services = await PublishAndGetComposeServices(platform =>
        {
            var errorDatabase = platform.ApplicationBuilder.AddDummyConnectionString("error-db");
            var auditDatabase = platform.ApplicationBuilder.AddDummyConnectionString("audit-db");
            platform
                .WithPersistenceSqlServer(errorDatabase, new MessageBodyStorageFileSystem())
                .WithPersistencePostgreSql(auditDatabase, new MessageBodyStorageS3(ReferenceExpression.Create($"bodies-bucket")));

            var error = platform.AddServiceControlErrorInstance("error", errorDatabase);
            platform.AddServiceControlAuditInstance("audit", error, auditDatabase);
        }, cancellationToken).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Environment(services, "error", "MESSAGEBODY_STORAGETYPE"), Is.EqualTo("FileSystem"));
            Assert.That(Environment(services, "audit", "MESSAGEBODY_STORAGETYPE"), Is.EqualTo("S3"));
        }
    }

    // The instances in different schemas of a database must not share a location, so the database's storage can't name one
    [Test]
    public void Should_reject_a_named_location_for_the_persistence()
    {
        using var context = new TestPublishingContext();
        var builder = context.Builder;
        var platform = builder.AddParticularPlatform("particular");
        var database = builder.AddDummyConnectionString("servicecontrol-db");
        var blobs = ReferenceExpression.Create($"blobs");

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem("bodies")));
            Assert.Throws<ArgumentException>(() => platform.WithPersistenceSqlServer(database, MessageBodyStorageAzureBlob.FromConnectionString(blobs, containerName: "bodies")));
            Assert.Throws<ArgumentException>(() => platform.WithPersistencePostgreSql(database, new MessageBodyStorageS3(ReferenceExpression.Create($"bucket"), keyPrefix: "bodies/")));
            Assert.DoesNotThrow(() => platform.WithPersistenceSqlServer(database, MessageBodyStorageAzureBlob.FromConnectionString(blobs)));
        }
    }

    [Test]
    public void Should_reject_a_null_message_body_storage()
    {
        using var context = new TestPublishingContext();
        var builder = context.Builder;
        var platform = builder.AddParticularPlatform("particular");
        var database = builder.AddDummyConnectionString("servicecontrol-db");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => platform.WithPersistenceSqlServer(database, null!),
                Throws.ArgumentNullException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("messageBodyStorage"));
            Assert.That(() => platform.WithPersistencePostgreSql(database, null!),
                Throws.ArgumentNullException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("messageBodyStorage"));
        }
    }

    static string? Environment(YamlMappingNode services, string service, string name) =>
        ((YamlMappingNode)services[service]).Children.TryGetValue("environment", out var environment)
        && ((YamlMappingNode)environment).Children.TryGetValue(name, out var value)
            ? ((YamlScalarNode)value).Value
            : null;

    static async Task<YamlMappingNode> PublishAndGetComposeServices(Action<IResourceBuilder<ParticularPlatformResource>> configure, CancellationToken cancellationToken)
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

        var yaml = new YamlStream();
        using var reader = new StringReader(await File.ReadAllTextAsync(Path.Combine(context.OutDir, "docker-compose.yaml"), cancellationToken).ConfigureAwait(false));
        yaml.Load(reader);

        return (YamlMappingNode)((YamlMappingNode)yaml.Documents[0].RootNode)["services"];
    }
}
