namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;
using global::Aspire.Hosting.Azure;
using MessageBodyStorage;
using TestResources;

// Azure SQL with Microsoft Entra ID on Azure Container Apps: the connection string carries Active Directory Default,
// and the Error and Audit instances share a user-assigned identity. Shows how that identity gets access to the database.
public class PublishPlatformSqlServerEntraIdAzureApprovalTest : AspireApplicationPublishingTestBase
{
    protected override void BuildApplication(IDistributedApplicationBuilder builder)
    {
        builder.AddAzureContainerAppEnvironment("aca");

        var identity = builder.AddAzureUserAssignedIdentity("servicecontrol-identity");
        var database = builder.AddAzureSqlServer("sql").AddDatabase("servicecontrol");

        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportSqlServer(builder.AddDummyConnectionString("transport-connection"))
            .WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

        var error = platform.AddServiceControlErrorInstance("particular-error", database)
            .WithAzureUserAssignedIdentity(identity);
        platform.AddServiceControlAuditInstance("particular-audit", error, database)
            .WithAzureUserAssignedIdentity(identity);
    }
}
