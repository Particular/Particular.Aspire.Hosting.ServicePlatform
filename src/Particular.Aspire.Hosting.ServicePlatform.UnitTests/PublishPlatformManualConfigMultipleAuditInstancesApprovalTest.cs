namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;
using TestResources;

public class PublishPlatformManualConfigMultipleAuditInstancesApprovalTest : AspireApplicationPublishingTestBase
{
    protected override void BuildApplication(IDistributedApplicationBuilder builder)
    {
        builder.AddDockerComposeEnvironment("compose");

        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportAzureServiceBus(builder.AddDummyConnectionString("transport-connection"));

        var errorPersistence = platform.AddStorageRavenDB("error-persistence");
        var auditOnePersistence = platform.AddStorageRavenDB("audit-one-persistence");
        var auditTwoPersistence = platform.AddStorageRavenDB("audit-two-persistence");

        var error = platform.AddServiceControlErrorInstance("particular-error", errorPersistence);
        platform.AddServiceControlAuditInstance("particular-audit-one", error, auditOnePersistence);
        platform.AddServiceControlAuditInstance("particular-audit-two", error, auditTwoPersistence);

        var monitoring = platform.AddServiceControlMonitoringInstance("particular-monitoring");
        platform.AddServicePulse("particular-servicepulse", error, monitoring);
    }
}
