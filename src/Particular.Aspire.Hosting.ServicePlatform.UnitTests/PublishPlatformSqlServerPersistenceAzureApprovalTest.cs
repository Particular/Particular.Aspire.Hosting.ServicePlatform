namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;
using MessageBodyStorage;
using TestResources;

// Shows that body volumes are published as Azure Files shares, one per container app
public class PublishPlatformSqlServerPersistenceAzureApprovalTest : AspireApplicationPublishingTestBase
{
    protected override void BuildApplication(IDistributedApplicationBuilder builder)
    {
        builder.AddAzureContainerAppEnvironment("aca");

        builder
            .AddParticularPlatform("particular")
            .WithTransportSqlServer(builder.AddDummyConnectionString("transport-connection"))
            .WithPersistenceSqlServer(builder.AddDummyConnectionString("servicecontrol-db"), new MessageBodyStorageFileSystem())
            .AddDefaultComponents();
    }
}
