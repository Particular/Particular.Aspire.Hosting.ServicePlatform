namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using NUnit.Framework;
using Platform;
using TestResources;
using YamlDotNet.RepresentationModel;

public class SharedAuditSchemaSetupTests
{
    // Audit instances that share a database and schema use the same tables, so setup must run once, from one of them,
    // before the others start.
    // See https://docs.particular.net/servicecontrol/audit-instances/scaling-out-ingestion
    [TestCase("SqlServer")]
    [TestCase("PostgreSql")]
    public async Task Should_run_setup_from_only_one_of_the_audit_instances_that_share_a_schema(string engine)
    {
        var services = await PublishAndGetComposeServices(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            _ = engine == "SqlServer"
                ? platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem())
                : platform.WithPersistencePostgreSql(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("particular-error", database);

            // These two share the default sc_audit schema
            platform.AddServiceControlAuditInstance("particular-audit-one", error, database);
            platform.AddServiceControlAuditInstance("particular-audit-two", error, database);

            platform.AddServiceControlAuditInstance("particular-audit-three", error, database)
                .WithDatabaseSchema("audit_three");
        }, CancellationToken.None).ConfigureAwait(false);

        string[] shared = ["particular-audit-one", "particular-audit-two"];
        var settingUp = shared.Where(name => Command(services, name).Contains("--setup-and-run")).ToArray();

        Assert.That(settingUp, Has.Length.EqualTo(1),
            "Only one of the audit instances in the sc_audit schema should run setup");

        var running = shared.Single(name => name != settingUp[0]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Command(services, running), Is.Empty,
                $"'{running}' should run without setup");
            Assert.That(DependsOn(services, running), Does.ContainKey(settingUp[0]),
                $"'{running}' should start after '{settingUp[0]}', which runs setup");
            Assert.That(Command(services, "particular-audit-three"), Does.Contain("--setup-and-run"),
                "The audit instance in its own schema should run setup");
        }
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_keep_the_run_mode_of_an_audit_instance_that_shares_a_schema(CancellationToken cancellationToken = default)
    {
        var services = await PublishAndGetComposeServices(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("particular-error", database);
            platform.AddServiceControlAuditInstance("particular-audit-one", error, database);
            platform.AddServiceControlAuditInstance("particular-audit-two", error, database)
                .WithRunMode(PlatformRunMode.SetupAndRun);
        }, cancellationToken).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Command(services, "particular-audit-two"), Does.Contain("--setup-and-run"));
            Assert.That(DependsOn(services, "particular-audit-two"), Does.Not.ContainKey("particular-audit-one"));
        }
    }

    [Test, CancelAfter(30_000)]
    public async Task Should_wait_for_setup_to_complete_when_the_first_audit_instance_only_runs_setup(CancellationToken cancellationToken = default)
    {
        var services = await PublishAndGetComposeServices(platform =>
        {
            var database = platform.ApplicationBuilder.AddDummyConnectionString("servicecontrol-db");
            platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem());

            var error = platform.AddServiceControlErrorInstance("particular-error", database);
            platform.AddServiceControlAuditInstance("particular-audit-one", error, database)
                .WithRunMode(PlatformRunMode.Setup);
            platform.AddServiceControlAuditInstance("particular-audit-two", error, database);
        }, cancellationToken).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Command(services, "particular-audit-two"), Is.Empty);
            Assert.That(DependsOn(services, "particular-audit-two"),
                Does.ContainKey("particular-audit-one").WithValue("service_completed_successfully"));
        }
    }

    static string[] Command(YamlMappingNode services, string name) =>
        Service(services, name).Children.TryGetValue("command", out var command)
            ? [.. ((YamlSequenceNode)command).Select(arg => ((YamlScalarNode)arg).Value!)]
            : [];

    // The services a service depends on, with the condition of each
    static Dictionary<string, string?> DependsOn(YamlMappingNode services, string name) =>
        Service(services, name).Children.TryGetValue("depends_on", out var dependsOn)
            ? ((YamlMappingNode)dependsOn).Children.ToDictionary(
                dependency => ((YamlScalarNode)dependency.Key).Value!,
                dependency => ((YamlMappingNode)dependency.Value).Children.TryGetValue("condition", out var condition)
                    ? ((YamlScalarNode)condition).Value
                    : null)
            : [];

    static YamlMappingNode Service(YamlMappingNode services, string name) =>
        (YamlMappingNode)services[name];

    static async Task<YamlMappingNode> PublishAndGetComposeServices(Action<IResourceBuilder<Platform.ParticularPlatformResource>> configure, CancellationToken cancellationToken)
    {
        using var context = new TestPublishingContext();
        var builder = context.Builder;
        builder.AddDockerComposeEnvironment("compose");

        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportAzureServiceBus(builder.AddDummyConnectionString("transport-connection"));

        configure(platform);

        var app = builder.Build();
        await app.RunAsync(cancellationToken).ConfigureAwait(false);

        var yaml = new YamlStream();
        using var reader = new StringReader(await File.ReadAllTextAsync(Path.Combine(context.OutDir, "docker-compose.yaml"), cancellationToken).ConfigureAwait(false));
        yaml.Load(reader);

        return (YamlMappingNode)((YamlMappingNode)yaml.Documents[0].RootNode)["services"];
    }
}
