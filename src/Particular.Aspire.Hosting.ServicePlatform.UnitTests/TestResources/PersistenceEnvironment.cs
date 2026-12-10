namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests.TestResources;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Platform;

static class PersistenceEnvironment
{
    // Runs each instance's environment callbacks and returns the raw values, so tests can see whether they're the
    // database resource itself or an expression built around it, without resolving endpoints.
    public static async Task<DatabaseConnectionStrings> GetDatabaseConnectionStrings<TConnection>(
        DistributedApplicationBuilder builder,
        IResourceBuilder<TConnection> database,
        Func<IResourceBuilder<ParticularPlatformResource>, IResourceBuilder<ParticularPlatformResource>> withPersistence,
        CancellationToken cancellationToken = default)
        where TConnection : IResourceWithConnectionString
    {
        var platform = withPersistence(builder.AddParticularPlatform("particular")
            .WithTransportSqlServer(builder.AddDummyConnectionString("transport-connection")));
        var persistence = builder.CreateResourceBuilder<IResource>(database.Resource);
        var error = platform.AddServiceControlErrorInstance("particular-error", persistence);
        var audit = platform.AddServiceControlAuditInstance("particular-audit", error, persistence);

        DistributedApplication app = builder.Build();
        await using var _ = app.ConfigureAwait(false);
        var executionContext = app.Services.GetRequiredService<DistributedApplicationExecutionContext>();

        return new DatabaseConnectionStrings(
            await GetDatabaseConnectionString(error.Resource, executionContext, cancellationToken).ConfigureAwait(false),
            await GetDatabaseConnectionString(audit.Resource, executionContext, cancellationToken).ConfigureAwait(false));
    }

    static async Task<object> GetDatabaseConnectionString(IResource instance, DistributedApplicationExecutionContext executionContext, CancellationToken cancellationToken)
    {
        var context = new EnvironmentCallbackContext(executionContext, [], cancellationToken);

        foreach (var callback in instance.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(context).ConfigureAwait(false);
        }

        return context.EnvironmentVariables[PlatformEnvironment.ServiceControl.DatabaseConnectionString];
    }
}

record DatabaseConnectionStrings(object Error, object Audit);
