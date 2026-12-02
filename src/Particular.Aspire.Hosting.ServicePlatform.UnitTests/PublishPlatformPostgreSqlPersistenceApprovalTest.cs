namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using TestResources;

public class PublishPlatformPostgreSqlPersistenceApprovalTest : AspireApplicationPublishingTestBase
{
    protected override void BuildApplication(IDistributedApplicationBuilder builder)
    {
        builder.AddDockerComposeEnvironment("compose");

        var blobServiceUri = builder.AddParameter("blob-service-uri");
        var blobClientId = builder.AddParameter("blob-client-id");
        var s3AccessKey = builder.AddParameter("s3-access-key", secret: true);
        var s3SecretKey = builder.AddParameter("s3-secret-key", secret: true);

        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportAzureServiceBus(builder.AddDummyConnectionString("transport-connection"));

        var database = builder.AddDummyConnectionString("servicecontrol-db");
        platform.WithPersistencePostgreSql(database);

        // The default container name uses the schema, even though the schema is set afterwards
        var error = platform.AddServiceControlErrorInstance("particular-error", database)
            .WithMessageBodyStorage(MessageBodyStorageAzureBlob.FromServiceUri(blobServiceUri.Resource,
                settings => settings.ManagedIdentityClientId = blobClientId.Resource))
            .WithDatabaseSchema("errors");

        // These two share the default sc_audit schema, so they share the body volume as well
        platform.AddServiceControlAuditInstance("particular-audit-one", error, database);
        platform.AddServiceControlAuditInstance("particular-audit-two", error, database);

        platform.AddServiceControlAuditInstance("particular-audit-three", error, database)
            .WithDatabaseSchema("Audit_Three")
            .WithMessageBodyStorage(new MessageBodyStorageS3(
                ReferenceExpression.Create($"bodies-bucket"),
                settings =>
                {
                    settings.Region = "eu-west-1";
                    settings.ServiceUrl = ReferenceExpression.Create($"http://localstack:4566");
                    settings.AccessKeyId = s3AccessKey.Resource;
                    settings.SecretAccessKey = s3SecretKey.Resource;
                }));

        platform.AddServiceControlAuditInstance("particular-audit-four", error, database)
            .WithDatabaseSchema("audit_four")
            .WithMessageBodyStorage(MessageBodyStorageAzureBlob.FromConnectionString(
                builder.AddDummyConnectionString("blobs").Resource,
                settings => settings.ContainerName = "custom-container"));

        var monitoring = platform.AddServiceControlMonitoringInstance("particular-monitoring");
        platform.AddServicePulse("particular-servicepulse", error, monitoring);
    }
}
