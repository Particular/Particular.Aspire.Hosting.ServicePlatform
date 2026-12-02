namespace Aspire.Hosting;

using System;
using Aspire.Hosting.ApplicationModel;
using Particular.Aspire.Hosting.ServicePlatform;
using Particular.Aspire.Hosting.ServicePlatform.Platform;

/// <summary>
/// Extension methods for configuring a ServiceControl Monitoring instance resource.
/// </summary>
public static class MonitoringInstanceExtensions
{
    extension(IResourceBuilder<ServiceControlMonitoringInstanceResource> monitoring)
    {
        /// <summary>
        /// Configures the throughput data queue for this monitoring instance to match the queue configured
        /// on the specified error instance.
        /// </summary>
        /// <param name="errorInstance">The error instance whose throughput queue configuration should be used.</param>
        /// <returns>The monitoring instance resource builder for chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="errorInstance"/> is null.</exception>
        public IResourceBuilder<ServiceControlMonitoringInstanceResource> WithThroughputQueueFrom(
            IResourceBuilder<ServiceControlErrorInstanceResource> errorInstance)
        {
            ArgumentNullException.ThrowIfNull(errorInstance);
            return monitoring
                .WithEnvironment(ctx =>
                {
                    if (errorInstance.Resource.TryGetLastAnnotation<ThroughputQueueAnnotation>(out var throughput))
                    {
                        ctx.EnvironmentVariables[PlatformEnvironment.Monitoring.ServiceControlThroughputDataQueue] = throughput.QueueName;
                    }
                })
                .WithRelationship(errorInstance.Resource, "Throughput source");
        }

        /// <summary>
        /// Sets the name of the throughput data queue for this monitoring instance. Use this when the queue address
        /// needs to differ from the error instance, for example when using MSMQ with monitoring on a different machine.
        /// </summary>
        /// <param name="queueName">The name of the throughput data queue.</param>
        /// <returns>The monitoring instance resource builder for chaining.</returns>
        /// <seealso href="https://docs.particular.net/servicecontrol/monitoring-instances/configuration#usage-reporting-monitoringservicecontrolthroughputdataqueue"/>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="queueName"/> is null.</exception>
        public IResourceBuilder<ServiceControlMonitoringInstanceResource> WithThroughputQueue(
            string queueName)
        {
            ArgumentNullException.ThrowIfNull(queueName);
            return monitoring.WithEnvironment(ctx =>
            {
                ctx.EnvironmentVariables[PlatformEnvironment.Monitoring.ServiceControlThroughputDataQueue] = queueName;
            });
        }

        /// <summary>
        /// Sets the name of the monitoring queue that this instance will consume messages from.
        /// </summary>
        /// <param name="queueName">The name of the monitoring queue.</param>
        /// <returns>The monitoring instance resource builder for chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="queueName"/> is null.</exception>
        public IResourceBuilder<ServiceControlMonitoringInstanceResource> WithMonitoringQueueName(string queueName)
        {
            ArgumentNullException.ThrowIfNull(queueName);
            return monitoring
                .WithEnvironment(PlatformEnvironment.Monitoring.InstanceName, queueName);
        }

        /// <summary>
        /// Sets the name of the monitoring queue that this instance will consume messages from.
        /// </summary>
        /// <param name="queueName">The name of the monitoring queue.</param>
        /// <returns>The monitoring instance resource builder for chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="queueName"/> is null.</exception>
        public IResourceBuilder<ServiceControlMonitoringInstanceResource> WithMonitoringQueueName<T>(T queueName) where T : IManifestExpressionProvider, IValueProvider
        {
            ArgumentNullException.ThrowIfNull(queueName);
            return monitoring
                .WithEnvironment(PlatformEnvironment.Monitoring.InstanceName, queueName);
        }

        /// <summary>
        /// Sets the run mode for this monitoring instance, controlling whether the container performs setup,
        /// runs the instance, or both. Defaults to <see cref="PlatformRunMode.SetupAndRun"/> when not configured.
        /// </summary>
        /// <param name="runMode">The run mode to use.</param>
        /// <returns>The monitoring instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlMonitoringInstanceResource> WithRunMode(PlatformRunMode runMode) =>
            monitoring.WithAnnotation(new RunModeAnnotation(runMode), ResourceAnnotationMutationBehavior.Replace);
    }
}
