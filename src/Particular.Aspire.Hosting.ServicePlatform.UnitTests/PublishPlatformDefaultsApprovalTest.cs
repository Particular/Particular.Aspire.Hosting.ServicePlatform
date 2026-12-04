namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;

public class PublishPlatformDefaultsApprovalTest : AspireApplicationPublishingTestBase
{
    protected override void BuildApplication(IDistributedApplicationBuilder builder)
    {
        builder.AddDockerComposeEnvironment("compose");
        var platform = builder.AddParticularPlatform("particular");
        platform.AddPersistenceRavenDb("particular-persistence");
        platform.AddDefaultComponents();
    }
}