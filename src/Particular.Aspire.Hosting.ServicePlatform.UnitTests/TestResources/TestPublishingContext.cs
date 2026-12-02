namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests.TestResources;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.Configuration;
using Platform;

public class TestPublishingContext : IDisposable
{
    public TestPublishingContext()
    {
        OutDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName().Replace(".", ""));
        AspireHome = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName().Replace(".", ""));

        Builder = new DistributedApplicationBuilder(new DistributedApplicationOptions
        {
            Args = ["--operation", "publish", "--step", "publish", "--output-path", OutDir],
            DisableDashboard = true
        });

        Builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Particular:AllowLearningTransportPublish"] = "true",
            // Aspire persists parameter values (like the license) under ASPIRE_HOME between publish runs, so each test gets its own
            ["ASPIRE_HOME"] = AspireHome,
            ["ASPIRE_DCP_PATH"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".aspire/bin/dcp"),
            ["ASPIRE_DASHBOARD_PATH"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".aspire/managed/wwwroot")
        });
    }

    /// <summary>
    /// Publishes an application with a Docker Compose environment and a platform that uses Azure Service Bus, once
    /// <paramref name="configure"/> has configured the platform, and returns the <c>docker-compose.yaml</c> it produces.
    /// </summary>
    public static async Task<string> PublishPlatform(Action<IResourceBuilder<ParticularPlatformResource>> configure, CancellationToken cancellationToken = default)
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

        return await File.ReadAllTextAsync(Path.Combine(context.OutDir, "docker-compose.yaml"), cancellationToken).ConfigureAwait(false);
    }

    public string OutDir { get; set; }

    string AspireHome { get; }

    public DistributedApplicationBuilder Builder { get; set; }

    public void Dispose()
    {
        if (File.Exists(OutDir))
        {
            Directory.Delete(OutDir, true);
        }
        if (Directory.Exists(OutDir))
        {
            Directory.Delete(OutDir, true);
        }
        if (Directory.Exists(AspireHome))
        {
            Directory.Delete(AspireHome, true);
        }
    }
}