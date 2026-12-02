namespace Particular.Aspire.Hosting.ServicePlatform.Platform;

using System;
using System.Collections.Generic;
using System.Linq;
using global::Aspire.Hosting.ApplicationModel;
using Particular.Aspire.Hosting.ServicePlatform.Persistence;

/// <summary>
/// Represents a ServiceControl Error instance running as a container resource within the Particular Service Platform.
/// The error instance ingests failed messages, manages retries, and serves as the primary ServiceControl API endpoint.
/// </summary>
public sealed class ServiceControlErrorInstanceResource : ContainerResource, IPlatformComponent,
    IResourceWithParent<ParticularPlatformResource>
{
    internal ServiceControlErrorInstanceResource([ResourceName] string name, ParticularPlatformResource parent) :
        base(name)
    {
        Parent = parent;
        Annotations.Add(new EnvironmentCallbackAnnotation(context =>
        {
            if (!this.TryGetLastAnnotation<IPlatformPersistenceAnnotation>(out var annotation))
            {
                throw new InvalidOperationException($"No persistence found for {Name}");
            }

            annotation.ApplyConfig(context);
            context.EnvironmentVariables[PlatformEnvironment.ServiceControl.RemoteInstances] = RemoteInstancesExpression;
        }));
    }

    internal const string HttpEndpointName = "http";
    internal const string DefaultErrorQueueName = "error";

    /// <summary>
    /// The parent platform resource that this error instance belongs to.
    /// </summary>
    public ParticularPlatformResource Parent { get; }

    ReferenceExpression RemoteInstancesExpression
    {
        get
        {
            var builder = new ReferenceExpressionBuilder();

            //cannot use braces in the builder.Append because it unescapes them at the next layer
            //so precompute them
            var jsonNodes = QueryableRemotes(Annotations.OfType<RemoteInstanceAnnotation>())
                .Select(x =>
                    ReferenceExpression.Create($"{{\"api_uri\": \"{x.Endpoint}\"}}")
                ).ToList();

            builder.AppendLiteral("[");
            for (var index = 0; index < jsonNodes.Count; index++)
            {
                var node = jsonNodes[index];
                if (index > 0)
                {
                    builder.AppendLiteral(",");
                }
                builder.Append($"{node}");
            }

            builder.AppendLiteral("]");
            return builder.Build();
        }
    }

    // Audit instances that only run setup exit afterwards, so they can't be queried. Audit instances that share a store
    // ingest into the same tables, so querying more than one of them would show each audit message more than once. Only
    // the first one registered that keeps running is queried; the others keep ingesting. This runs when the environment
    // is evaluated, so the run mode, persistence and schema of each instance are final.
    static IEnumerable<RemoteInstanceAnnotation> QueryableRemotes(IEnumerable<RemoteInstanceAnnotation> remotes)
    {
        var stores = new List<InstanceStore>();
        foreach (var remote in remotes)
        {
            if (remote.Instance.TryGetLastAnnotation<RunModeAnnotation>(out var runMode) && runMode.Mode == PlatformRunMode.Setup)
            {
                continue;
            }

            if (InstanceStore.TryResolve(remote.Instance, out var store))
            {
                if (stores.Exists(registered => registered.IsSameStoreAs(store)))
                {
                    continue;
                }

                stores.Add(store);
            }

            yield return remote;
        }
    }
}
