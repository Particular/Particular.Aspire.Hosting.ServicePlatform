namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NUnit.Framework;
using TestResources;
using Transport;

public class RabbitMqManagementPluginTests
{
    const string WarningFragment = "does not appear to expose the management API";

    [Test, CancelAfter(30_000)]
    public async Task Should_warn_when_rabbitmq_container_has_no_management_plugin(CancellationToken cancellationToken = default)
    {
        var warnings = await RunAndCollectWarnings(_ => { }, cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Has.Exactly(1).Matches<FakeLogRecord>(r =>
            r.Message.Contains(WarningFragment) && r.Message.Contains("'rabbit'") && r.Message.Contains("WithManagementPlugin()")));
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_not_warn_when_management_plugin_is_enabled_after_transport_is_configured(CancellationToken cancellationToken = default)
    {
        var warnings = await RunAndCollectWarnings(rabbit => rabbit.WithManagementPlugin(), cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Has.None.Matches<FakeLogRecord>(r => r.Message.Contains(WarningFragment)));
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_not_warn_when_management_host_port_is_remapped(CancellationToken cancellationToken = default)
    {
        var warnings = await RunAndCollectWarnings(rabbit => rabbit.WithManagementPlugin(port: 12345), cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Has.None.Matches<FakeLogRecord>(r => r.Message.Contains(WarningFragment)));
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_not_warn_when_management_endpoint_is_added_manually(CancellationToken cancellationToken = default)
    {
        var warnings = await RunAndCollectWarnings(rabbit => rabbit.WithHttpEndpoint(targetPort: 15671, name: "admin"), cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Has.None.Matches<FakeLogRecord>(r => r.Message.Contains(WarningFragment)));
    }

    static async Task<IReadOnlyList<FakeLogRecord>> RunAndCollectWarnings(
        Action<IResourceBuilder<RabbitMQServerResource>> configureRabbit,
        CancellationToken cancellationToken)
    {
        var collector = new FakeLogCollector();

        using var context = new TestPublishingContext();
        var builder = context.Builder;

        builder.Services.AddLogging(logging => logging.AddProvider(new FakeLoggerProvider(collector)));
        builder.AddDockerComposeEnvironment("compose");

        var rabbit = builder.AddRabbitMQ("rabbit");

        builder
            .AddParticularPlatform("particular")
            .WithTransportRabbitMQ(RabbitMqRouting.QuorumConventionalRouting, rabbit)
            .AddDefaultComponents();

        configureRabbit(rabbit);

        var app = builder.Build();
        await app.RunAsync(cancellationToken).ConfigureAwait(false);

        return [.. collector.GetSnapshot().Where(r => r.Level == LogLevel.Warning)];
    }
}
