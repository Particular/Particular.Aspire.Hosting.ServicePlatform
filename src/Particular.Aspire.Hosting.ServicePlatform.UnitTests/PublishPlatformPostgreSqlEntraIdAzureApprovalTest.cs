namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;
using global::Aspire.Hosting.Azure;
using MessageBodyStorage;
using Persistence;
using Storage;
using TestResources;

// The setup the docs recommend for Azure Database for PostgreSQL with Microsoft Entra ID on Azure Container Apps:
// the Error and Audit instances share a user-assigned identity, whose principal name is the database role.
// Shows that the identity becomes a PostgreSQL Entra administrator and that the containers get its client ID.
public class PublishPlatformPostgreSqlEntraIdAzureApprovalTest : AspireApplicationPublishingTestBase
{
    protected override void BuildApplication(IDistributedApplicationBuilder builder)
    {
        builder.AddAzureContainerAppEnvironment("aca");

        var identity = builder.AddAzureUserAssignedIdentity("servicecontrol-identity");
        var database = builder.AddAzurePostgresFlexibleServer("postgres").AddDatabase("servicecontrol");

        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportAzureServiceBus(builder.AddDummyConnectionString("transport-connection"))
            .WithStoragePostgreSql(database, new MessageBodyStorageFileSystem(), settings =>
            {
                settings.TokenAuthentication = PostgreSqlTokenAuthentication.AzureEntraId;
                settings.Username = identity.Resource.PrincipalName;
            });

        var error = platform.AddServiceControlErrorInstance("particular-error", database)
            .WithAzureUserAssignedIdentity(identity);
        platform.AddServiceControlAuditInstance("particular-audit", error, database)
            .WithAzureUserAssignedIdentity(identity);
    }
}
