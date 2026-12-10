namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;

public class PublishPlatformLearningEndpointApprovalTest : AspireApplicationPublishingTestBase
{
    protected override void BuildApplication(IDistributedApplicationBuilder builder)
    {
        builder.AddDockerComposeEnvironment("compose");
        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportLearning("/tmp/.learningtransport");
        platform.AddPersistenceRavenDb("particular-persistence");
        platform.AddDefaultComponents();

        builder.AddContainer("endpoint", "endpoint-container")
            .WithParticularPlatform(platform);
    }
}