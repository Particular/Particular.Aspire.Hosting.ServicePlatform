namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;
using MessageBodyStorage;
using TestResources;

// The error and audit instances share the database, each in its own schema and with its own body volume
public class PublishPlatformDefaultsSqlServerPersistenceApprovalTest : AspireApplicationPublishingTestBase
{
    protected override void BuildApplication(IDistributedApplicationBuilder builder)
    {
        builder.AddDockerComposeEnvironment("compose");

        builder
            .AddParticularPlatform("particular")
            .WithTransportSqlServer(builder.AddDummyConnectionString("transport-connection"))
            .WithPersistenceSqlServer(builder.AddDummyConnectionString("servicecontrol-db"), new MessageBodyStorageFileSystem())
            .AddDefaultComponents();
    }
}
