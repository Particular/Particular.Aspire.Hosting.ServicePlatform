namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using NUnit.Framework;
using Platform;
using TestResources;

public class RemoteInstancesTests
{
    // Audit instances that share a database and schema read the same tables, so registering more than one of them as a
    // remote makes ServicePulse show each audit message more than once.
    // See https://docs.particular.net/servicecontrol/audit-instances/scaling-out-ingestion
    [TestCase("SqlServer")]
    [TestCase("PostgreSql")]
    [CancelAfter(30_000)]
    public async Task Should_register_only_one_of_the_audit_instances_that_share_a_schema_as_a_remote(string engine, CancellationToken cancellationToken = default)
    {
        var remotes = await PublishAndGetRemoteInstances(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            _ = engine == "SqlServer"
                ? platform.WithPersistenceSqlServer(database)
                : platform.WithPersistencePostgreSql(database);

            var error = platform.AddServiceControlErrorInstance("particular-error", database);

            // These two share the default sc_audit schema
            platform.AddServiceControlAuditInstance("particular-audit-one", error, database);
            platform.AddServiceControlAuditInstance("particular-audit-two", error, database);

            platform.AddServiceControlAuditInstance("particular-audit-three", error, database)
                .WithDatabaseSchema("audit_three");
        }, cancellationToken).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(remotes, Has.Exactly(1).Matches<string>(uri => uri is "http://particular-audit-one:44444" or "http://particular-audit-two:44444"),
                "Only one of the audit instances in the sc_audit schema should be a remote");
            Assert.That(remotes, Does.Contain("http://particular-audit-three:44444"),
                "The audit instance in its own schema should be a remote");
            Assert.That(remotes, Has.Length.EqualTo(2));
        }
    }

    // An audit instance that only runs setup exits afterwards, so the Error instance can't query it
    [Test, CancelAfter(30_000)]
    public async Task Should_register_the_audit_instance_that_keeps_running_when_the_first_one_only_runs_setup(CancellationToken cancellationToken = default)
    {
        var remotes = await PublishAndGetRemoteInstances(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database);

            var error = platform.AddServiceControlErrorInstance("particular-error", database);
            platform.AddServiceControlAuditInstance("particular-audit-one", error, database)
                .WithRunMode(PlatformRunMode.Setup);
            platform.AddServiceControlAuditInstance("particular-audit-two", error, database);
        }, cancellationToken).ConfigureAwait(false);

        Assert.That(remotes, Is.EqualTo(new[] { "http://particular-audit-two:44444" }));
    }

    static async Task<string[]> PublishAndGetRemoteInstances(Action<IResourceBuilder<ParticularPlatformResource>> configure, CancellationToken cancellationToken)
    {
        var compose = await TestPublishingContext.PublishPlatform(configure, cancellationToken).ConfigureAwait(false);

        const string key = "REMOTEINSTANCES: ";
        var value = compose
            .Split('\n')
            .Select(line => line.Trim())
            .Single(line => line.StartsWith(key, StringComparison.Ordinal))[key.Length..];

        // The compose file holds the JSON array as a double-quoted YAML string, which reads the same as a JSON string here
        var json = JsonSerializer.Deserialize<string>(value)!;
        return [.. JsonSerializer.Deserialize<RemoteInstance[]>(json)!.Select(remote => remote.ApiUri)];
    }

    sealed record RemoteInstance([property: JsonPropertyName("api_uri")] string ApiUri);
}
