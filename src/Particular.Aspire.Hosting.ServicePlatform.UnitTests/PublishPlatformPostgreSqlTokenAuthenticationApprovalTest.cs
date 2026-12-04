namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using NUnit.Framework;
using Persistence;
using Storage;
using TestResources;

[TestFixture(PostgreSqlTokenAuthentication.AzureEntraId)]
[TestFixture(PostgreSqlTokenAuthentication.AwsRdsIam)]
public class PublishPlatformPostgreSqlTokenAuthenticationApprovalTest(PostgreSqlTokenAuthentication tokenAuthentication) : AspireApplicationPublishingTestBase
{
    protected override string? Scenario => tokenAuthentication.ToString();

    protected override void BuildApplication(IDistributedApplicationBuilder builder)
    {
        builder.AddDockerComposeEnvironment("compose");

        var databaseRole = builder.AddParameter("database-role");

        builder
            .AddParticularPlatform("particular")
            .WithTransportAzureServiceBus(builder.AddDummyConnectionString("transport-connection"))
            .WithStoragePostgreSql(
                builder.AddDummyConnectionString("servicecontrol-db", "Host=db.example.com;Database=servicecontrol;SSL Mode=Require"),
                new MessageBodyStorageFileSystem(),
                settings =>
                {
                    settings.TokenAuthentication = tokenAuthentication;
                    if (tokenAuthentication == PostgreSqlTokenAuthentication.AzureEntraId)
                    {
                        settings.Username = databaseRole.Resource;
                        settings.TokenScope = "https://ossrdbms-aad.database.windows.net/.default";
                    }
                    else
                    {
                        settings.Username = ReferenceExpression.Create($"servicecontrol");
                    }
                })
            .AddDefaultComponents();
    }
}
