namespace Particular.Aspire.Hosting.ServicePlatform.Transport;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using global::Aspire.Hosting.ApplicationModel;

class RabbitMqTransportAnnotation(RabbitMqRouting routing, IResourceWithConnectionString connectionSource) : PlatformTransportAnnotation
{
    const string ManagementEndpointName = "management";
    const int ManagementPort = 15672;
    const int ManagementTlsPort = 15671;

    /// <inheritdoc />
    public override string TransportType { get; } = $"RabbitMQ.{routing}";

    /// <inheritdoc />
    public override IResourceWithConnectionString ConnectionSource { get; } = connectionSource;

    // A heuristic: the management API could be exposed in ways the app model doesn't show, so callers should only warn.
    // Detected by image name to avoid a dependency on Aspire.Hosting.RabbitMQ.
    public bool IsManagementApiLikelyMissing([NotNullWhen(true)] out ContainerResource? container)
    {
        container = ConnectionSource as ContainerResource;
        if (container is null || !IsRabbitMqImage(container))
        {
            return false;
        }

        return !container.Annotations.OfType<EndpointAnnotation>().Any(e =>
            e.Name.Equals(ManagementEndpointName, StringComparison.OrdinalIgnoreCase)
            || e.TargetPort is ManagementPort or ManagementTlsPort);
    }

    static bool IsRabbitMqImage(ContainerResource container) =>
        container.TryGetLastAnnotation<ContainerImageAnnotation>(out var image)
        && image.Image.Split('/')[^1].Equals("rabbitmq", StringComparison.OrdinalIgnoreCase);
}
