namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NUnit.Framework;
using Platform;
using TestResources;

// AddDefaultComponents adds a RavenDB persistence when none is registered. The next major version throws instead, so
// the platform warns when it's used.
public class DefaultPersistenceWarningTests
{
    const string WarningText = "so AddDefaultComponents added a RavenDB persistence";

    [Test, CancelAfter(30_000)]
    public async Task Should_warn_when_no_persistence_is_registered(CancellationToken cancellationToken = default)
    {
        var warnings = await GetWarnings(_ => { }, cancellationToken).ConfigureAwait(false);

        Assert.That(warnings, Has.Exactly(1).Matches<FakeLogRecord>(r =>
            r.Message.Contains(WarningText)
            && r.Message.Contains("platform 'particular'")
            && r.Message.Contains("AddPersistenceRavenDb(\"particular-persistence\")")));
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_not_warn_when_RavenDB_is_registered(CancellationToken cancellationToken = default)
    {
        var warnings = await GetWarnings(
            platform => platform.AddPersistenceRavenDb("particular-persistence"),
            cancellationToken).ConfigureAwait(false);

        Assert.That(warnings.Where(r => r.Message.Contains(WarningText)), Is.Empty);
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_not_warn_when_SQL_Server_is_registered(CancellationToken cancellationToken = default)
    {
        var warnings = await GetWarnings(
            platform => platform.WithPersistenceSqlServer(
                platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db"),
                new MessageBodyStorageFileSystem()),
            cancellationToken).ConfigureAwait(false);

        Assert.That(warnings.Where(r => r.Message.Contains(WarningText)), Is.Empty);
    }

    static async Task<IReadOnlyList<FakeLogRecord>> GetWarnings(
        Action<IResourceBuilder<ParticularPlatformResource>> registerPersistence,
        CancellationToken cancellationToken)
    {
        var collector = new FakeLogCollector();

        using var context = new TestPublishingContext();
        var builder = context.Builder;

        builder.Services.AddLogging(logging => logging.AddProvider(new FakeLoggerProvider(collector)));
        builder.AddDockerComposeEnvironment("compose");

        var platform = builder.AddParticularPlatform("particular");
        registerPersistence(platform);
        platform.AddDefaultComponents();

        var app = builder.Build();
        await app.RunAsync(cancellationToken).ConfigureAwait(false);

        return [.. collector.GetSnapshot().Where(r => r.Level == LogLevel.Warning)];
    }
}
