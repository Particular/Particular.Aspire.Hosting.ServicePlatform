namespace Aspire.Hosting;

using System;
using Aspire.Hosting.ApplicationModel;
using Particular.Aspire.Hosting.ServicePlatform;
using Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;
using Particular.Aspire.Hosting.ServicePlatform.Platform;
using Particular.Obsoletes;
using Particular.Aspire.Hosting.ServicePlatform.ThroughputReporting;

/// <summary>
/// Extension methods for configuring a ServiceControl Error instance resource.
/// </summary>
public static class ErrorInstanceExtensions
{
    extension(IResourceBuilder<ServiceControlErrorInstanceResource> errorInstance)
    {
        /// <summary>
        /// Configures where this error instance stores its data.
        /// </summary>
        /// <param name="storage">The storage resource to use, previously registered on the platform with <c>AddStorageRavenDB</c>, <c>WithStorageRavenDB</c>, <c>WithStorageSqlServer</c> or <c>WithStoragePostgreSql</c>.</param>
        /// <returns>The error instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlErrorInstanceResource> WithStorage(IResourceBuilder<IResource> storage)
            => errorInstance.WithPersistenceAnnotation(storage);

        /// <summary>
        /// Configures the persistence backend for this error instance.
        /// </summary>
        /// <param name="persistence">The persistence resource to use, previously registered via a platform persistence extension.</param>
        /// <returns>The error instance resource builder for chaining.</returns>
        [ObsoleteMetadata(Message = "Persistence is renamed to storage, the term ServiceControl uses", ReplacementTypeOrMember = "WithStorage", TreatAsErrorFromVersion = "2", RemoveInVersion = "3")]
        [Obsolete("Persistence is renamed to storage, the term ServiceControl uses. Use 'WithStorage' instead. Will be treated as an error from version 2.0.0. Will be removed in version 3.0.0.", false)]
        public IResourceBuilder<ServiceControlErrorInstanceResource> WithPersistence(IResourceBuilder<IResource> persistence)
            => errorInstance.WithStorage(persistence);

        /// <summary>
        /// Sets the database schema this error instance keeps its tables in. Applies to SQL Server and PostgreSQL persistence only.
        /// When not set, the instance uses the default schema of its connection.
        /// </summary>
        /// <remarks>
        /// An Error and an Audit instance can share a database, but not a schema. The schema is created during setup if it doesn't exist.
        /// </remarks>
        /// <param name="schema">The schema name.</param>
        /// <returns>The error instance resource builder for chaining.</returns>
        /// <exception cref="ArgumentException">Thrown if <paramref name="schema"/> is null, empty or white space.</exception>
        public IResourceBuilder<ServiceControlErrorInstanceResource> WithDatabaseSchema(string schema)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(schema);
            return errorInstance.WithAnnotation(new DatabaseSchemaAnnotation(schema), ResourceAnnotationMutationBehavior.Replace);
        }

        /// <summary>
        /// Sets where this error instance stores message bodies. Applies to SQL Server and PostgreSQL persistence only.
        /// When not set, the instance uses the message body storage set when its SQL Server or PostgreSQL persistence was registered.
        /// </summary>
        /// <param name="provider">The message body storage to use (e.g., <see cref="MessageBodyStorageAzureBlob"/>).</param>
        /// <returns>The error instance resource builder for chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="provider"/> is null.</exception>
        public IResourceBuilder<ServiceControlErrorInstanceResource> WithMessageBodyStorage(MessageBodyStorageProvider provider)
        {
            ArgumentNullException.ThrowIfNull(provider);
            return errorInstance.WithAnnotation(new MessageBodyStorageAnnotation(provider), ResourceAnnotationMutationBehavior.Replace);
        }

        /// <summary>
        /// Registers a ServiceControl Audit instance as a remote instance of this error instance,
        /// allowing ServiceControl to aggregate data from the audit instance.
        /// </summary>
        /// <param name="instance">The audit instance to register as a remote instance.</param>
        /// <returns>The error instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlErrorInstanceResource> WithRemoteInstance(IResourceBuilder<ServiceControlAuditInstanceResource> instance) =>
            errorInstance
                .WithAnnotation(new RemoteInstanceAnnotation(
                    instance.Resource,
                    ReferenceExpression.Create($"{instance.Resource.GetEndpoint(ServiceControlAuditInstanceResource.HttpEndpointName)}")))
                .WithRelationship(instance.Resource, "Remote instance");

        /// <summary>
        /// Sets the name of the queue used for throughput data reporting.
        /// </summary>
        /// <param name="queueName">The name of the throughput data queue.</param>
        /// <returns>The error instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlErrorInstanceResource> WithThroughputQueue(string queueName) =>
            errorInstance
                .WithAnnotation(new ThroughputQueueAnnotation(queueName))
                .WithEnvironment(PlatformEnvironment.ServiceControl.LicensingComponent.ServiceControlThroughputDataQueue, queueName);

        /// <summary>
        /// Sets the name of the error queue that this instance will consume messages from.
        /// </summary>
        /// <param name="queueName">The name of the error queue.</param>
        /// <returns>The error instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlErrorInstanceResource> WithErrorQueueName(string queueName) =>
            errorInstance.WithEnvironment(PlatformEnvironment.ServiceControl.ErrorQueue, queueName);

        /// <summary>
        /// Sets the name of the error queue that this instance will consume messages from.
        /// </summary>
        /// <param name="queueName">The name of the error queue.</param>
        /// <returns>The error instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlErrorInstanceResource> WithErrorQueueName<T>(T queueName) where T : IManifestExpressionProvider, IValueProvider =>
            errorInstance.WithEnvironment(PlatformEnvironment.ServiceControl.ErrorQueue, queueName);

        /// <summary>
        /// Sets the run mode for this error instance, controlling whether the container performs setup,
        /// runs the instance, or both. Defaults to <see cref="PlatformRunMode.SetupAndRun"/> when not configured.
        /// </summary>
        /// <param name="runMode">The run mode to use.</param>
        /// <returns>The error instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlErrorInstanceResource> WithRunMode(PlatformRunMode runMode) =>
            errorInstance.WithAnnotation(new RunModeAnnotation(runMode), ResourceAnnotationMutationBehavior.Replace);

        /// <summary>
        /// Configures throughput reporting for this error instance using the specified provider.
        /// </summary>
        /// <param name="provider">The throughput reporting provider to use (e.g., <see cref="ThroughputReportingAzureServiceBus"/>).</param>
        /// <returns>The error instance resource builder for chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="provider"/> is null.</exception>
        public IResourceBuilder<ServiceControlErrorInstanceResource> WithThroughputReporting(IThroughputReportingProvider provider)
        {
            ArgumentNullException.ThrowIfNull(provider);
            provider.ApplyTo(errorInstance);
            return errorInstance.WithAnnotation(new ThroughputReportingAnnotation(provider));
        }
    }
}
