#pragma warning disable CS1591

namespace Particular.Aspire.Hosting.ServicePlatform.ThroughputReporting;

using System;
using global::Aspire.Hosting.ApplicationModel;
using Particular.Obsoletes;
using Platform;

[ObsoleteMetadata(Message = "ServiceControl 6.5 and later ignore these settings. Usage reporting uses the RabbitMQ management API of the transport: call WithManagementPlugin() on Aspire's RabbitMQ resource, or set ManagementApiUrl, ManagementApiUserName, and ManagementApiPassword in a key/value transport connection string", TreatAsErrorFromVersion = "2", RemoveInVersion = "3")]
[Obsolete("ServiceControl 6.5 and later ignore these settings. Usage reporting uses the RabbitMQ management API of the transport: call WithManagementPlugin() on Aspire's RabbitMQ resource, or set ManagementApiUrl, ManagementApiUserName, and ManagementApiPassword in a key/value transport connection string. Will be removed in version 3.0.0.", true)]
public sealed class ThroughputReportingRabbitMq : IThroughputReportingProvider
{
    public ThroughputReportingRabbitMq(IExpressionValue? apiUrl, IExpressionValue? userName, IExpressionValue? password) => throw new NotImplementedException();

    public void ApplyTo(IResourceBuilder<ServiceControlErrorInstanceResource> errorInstance) => throw new NotImplementedException();
}
