namespace Aspire.Hosting;

using System;
using Aspire.Hosting.ApplicationModel;
using Particular.Aspire.Hosting.ServicePlatform;
using Particular.Aspire.Hosting.ServicePlatform.MessageBodyStorage;
using Particular.Aspire.Hosting.ServicePlatform.Platform;
using Particular.Obsoletes;

/// <summary>
/// Extension methods for configuring a ServiceControl Audit instance resource.
/// </summary>
public static class AuditInstanceExtensions
{
    extension(IResourceBuilder<ServiceControlAuditInstanceResource> auditInstance)
    {
        /// <summary>
        /// Configures where this audit instance stores its data.
        /// </summary>
        /// <param name="storage">The storage resource to use, previously registered on the platform with <c>AddStorageRavenDB</c>, <c>WithStorageRavenDB</c>, <c>WithStorageSqlServer</c> or <c>WithStoragePostgreSql</c>.</param>
        /// <returns>The audit instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlAuditInstanceResource> WithStorage(IResourceBuilder<IResource> storage)
            => auditInstance.WithPersistenceAnnotation(storage);

        /// <summary>
        /// Configures the persistence backend for this audit instance.
        /// </summary>
        /// <param name="persistence">The persistence resource to use, previously registered via a platform persistence extension.</param>
        /// <returns>The audit instance resource builder for chaining.</returns>
        [ObsoleteMetadata(Message = "Persistence is renamed to storage, the term ServiceControl uses", ReplacementTypeOrMember = "WithStorage", TreatAsErrorFromVersion = "2", RemoveInVersion = "3")]
        [Obsolete("Persistence is renamed to storage, the term ServiceControl uses. Use 'WithStorage' instead. Will be treated as an error from version 2.0.0. Will be removed in version 3.0.0.", false)]
        public IResourceBuilder<ServiceControlAuditInstanceResource> WithPersistence(IResourceBuilder<IResource> persistence)
            => auditInstance.WithStorage(persistence);

        /// <summary>
        /// Sets the database schema this audit instance keeps its tables in. Applies to SQL Server and PostgreSQL persistence only.
        /// When not set, the instance uses the <c>sc_audit</c> schema.
        /// </summary>
        /// <remarks>
        /// An Error and an Audit instance can share a database, but not a schema. Audit instances that use the same database and
        /// schema share their data and their message body location. The schema is created during setup if it doesn't exist.
        /// </remarks>
        /// <param name="schema">The schema name.</param>
        /// <returns>The audit instance resource builder for chaining.</returns>
        /// <exception cref="ArgumentException">Thrown if <paramref name="schema"/> is null, empty or white space.</exception>
        public IResourceBuilder<ServiceControlAuditInstanceResource> WithDatabaseSchema(string schema)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(schema);
            return auditInstance.WithAnnotation(new DatabaseSchemaAnnotation(schema), ResourceAnnotationMutationBehavior.Replace);
        }

        /// <summary>
        /// Sets where this audit instance stores message bodies. Applies to SQL Server and PostgreSQL persistence only.
        /// When not set, the instance uses the message body storage set when its SQL Server or PostgreSQL persistence was registered.
        /// </summary>
        /// <param name="provider">The message body storage to use (e.g., <see cref="MessageBodyStorageAzureBlob"/>).</param>
        /// <returns>The audit instance resource builder for chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="provider"/> is null.</exception>
        public IResourceBuilder<ServiceControlAuditInstanceResource> WithMessageBodyStorage(MessageBodyStorageProvider provider)
        {
            ArgumentNullException.ThrowIfNull(provider);
            return auditInstance.WithAnnotation(new MessageBodyStorageAnnotation(provider), ResourceAnnotationMutationBehavior.Replace);
        }

        /// <summary>
        /// Sets the name of the audit queue that this instance will consume messages from.
        /// </summary>
        /// <param name="queueName">The name of the audit queue.</param>
        /// <returns>The audit instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlAuditInstanceResource> WithAuditQueueName(string queueName) =>
            auditInstance.WithEnvironment(PlatformEnvironment.ServiceControl.AuditQueue, queueName);

        /// <summary>
        /// Sets the name of the audit queue that this instance will consume messages from.
        /// </summary>
        /// <param name="queueName">The name of the audit queue.</param>
        /// <returns>The audit instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlAuditInstanceResource> WithAuditQueueName<T>(T queueName) where T : IManifestExpressionProvider, IValueProvider =>
            auditInstance.WithEnvironment(PlatformEnvironment.ServiceControl.AuditQueue, queueName);

        /// <summary>
        /// Sets the run mode for this audit instance, controlling whether the container performs setup,
        /// runs the instance, or both. Defaults to <see cref="PlatformRunMode.SetupAndRun"/> when not configured, except when
        /// an audit instance added earlier stores its data in the same SQL Server or PostgreSQL database and schema. This
        /// instance then defaults to <see cref="PlatformRunMode.Run"/> and starts after that one, which runs setup.
        /// </summary>
        /// <param name="runMode">The run mode to use.</param>
        /// <returns>The audit instance resource builder for chaining.</returns>
        public IResourceBuilder<ServiceControlAuditInstanceResource> WithRunMode(PlatformRunMode runMode) =>
            auditInstance.WithAnnotation(new RunModeAnnotation(runMode), ResourceAnnotationMutationBehavior.Replace);
    }
}
