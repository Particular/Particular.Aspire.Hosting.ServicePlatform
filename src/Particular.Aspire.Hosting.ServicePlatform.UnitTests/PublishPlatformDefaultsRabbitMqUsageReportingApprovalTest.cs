namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using TestResources;
using ThroughputReporting;
using Transport;

public class PublishPlatformDefaultsRabbitMqUsageReportingApprovalTest : AspireApplicationPublishingTestBase
{
    protected override void BuildApplication(IDistributedApplicationBuilder builder)
    {
        builder.AddDockerComposeEnvironment("compose");

        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportRabbitMQ(RabbitMqRouting.ClassicDirectRouting, builder.AddDummyConnectionString("transport-connection"));

#pragma warning disable CS0618 // Verifies the env vars still emitted for pinned pre-6.5 images
        platform
            .AddServiceControlErrorInstance("particular-error", platform.AddPersistenceRavenDb("particular-persistence"))
            .WithThroughputReporting(new ThroughputReportingRabbitMq(
                builder.AddDummyConnectionString("throughput-connection", "connection-string-resource").Resource,
                ReferenceExpression.Create($"ref-expression"),
                builder.AddParameter("param", "parameter-value").Resource
            ));
#pragma warning restore CS0618

        platform.AddDefaultComponents();
    }
}