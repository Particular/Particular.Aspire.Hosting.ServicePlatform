namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Platform;
using TestResources;

public class PlatformReadinessTests
{
    // An instance that only runs setup exits once it's done and never becomes ready, so the platform must not wait for it
    [Test, CancelAfter(30_000)]
    public async Task Should_be_ready_without_the_instances_that_only_run_setup(CancellationToken cancellationToken = default)
    {
        using var context = new TestPublishingContext();
        var builder = context.Builder;
        builder.AddDockerComposeEnvironment("compose");

        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportAzureServiceBus(builder.AddDummyConnectionString("transport-connection"));

        var database = builder.AddDummyConnectionString("servicecontrol-db");
        platform.WithPersistenceSqlServer(database);

        var error = platform.AddServiceControlErrorInstance("particular-error", database);
        platform.AddServiceControlAuditInstance("particular-audit-setup", error, database)
            .WithRunMode(PlatformRunMode.Setup);
        platform.AddServiceControlAuditInstance("particular-audit", error, database)
            .WithDatabaseSchema("audit");

        var app = builder.Build();
        // Resolved before the run, which disposes the services when it ends
        var readiness = app.Services.GetRequiredService<PlatformReadinessState>();

        // The readiness of the platform is registered before the application starts or is published
        await app.RunAsync(cancellationToken).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(readiness.MarkReady(platform.Resource, "particular-error"), Is.False);
            Assert.That(readiness.MarkReady(platform.Resource, "particular-audit"), Is.True,
                "The platform should be ready once the instances that keep running are");
        }
    }
}
