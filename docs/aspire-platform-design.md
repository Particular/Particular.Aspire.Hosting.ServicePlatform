# Particular.Aspire.ServicePlatform — Platform Design

How `AddParticularPlatform(...)` works end-to-end, from the fluent API call in `AppHost.cs` through configuration, orchestrator startup, and child-readiness propagation to the `Running` state.

## Resource topology

The synthetic parent [`ParticularPlatformResource`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/ParticularPlatformResource.cs) holds no child references — the subscriber discovers children at runtime via `IResourceWithParent<ParticularPlatformResource>`. Transport is an external (consumer-supplied or platform-created) resource attached by annotation. Persistence (RavenDB, SQL Server or PostgreSQL) is a connection-string resource attached to the platform by a `IPlatformPersistenceAnnotation`. ServiceControl and ServicePulse resources are attached as children and discovered by their concrete resource type.

```mermaid
graph TB
    Platform[ParticularPlatformResource<br/><i>synthetic, ExcludeFromManifest</i>]
    Transport[Transport<br/><i>connection string resource</i>]
    Raven[RavenDbPlatformPersistenceResource<br/><i>IResourceWithConnectionString</i>]
    Error[ServiceControlErrorInstanceResource]
    Audit[ServiceControlAuditInstanceResource]
    Monitoring[ServiceControlMonitoringInstanceResource]
    SP[ServicePulseResource]

    Platform -. transport annotation .-> Transport
    Platform -. WithParentRelationship + wait .-> Raven
    Platform ==> Error
    Platform ==> Audit
    Platform ==> Monitoring
    Platform ==> SP

    Platform -.- A1["IPlatformTransportAnnotation\n(Learning / AzureServiceBus /\nRabbitMq / AmazonSqs)"]
    Platform -.- A2[IPlatformPersistenceAnnotation]
    Platform -.- A3[PlatformLicenseAnnotation]

    classDef annotation fill:#fff3cd,stroke:#d4a600,stroke-dasharray: 3 3,color:#333
    classDef external fill:#e8e8e8,stroke:#888,stroke-dasharray: 5 5,color:#333
    classDef synthetic fill:#cfe2ff,stroke:#0d6efd,color:#333
    class A1,A2,A3 annotation
    class Transport external
    class Platform synthetic
```

Legend: `==>` = readiness child (`IResourceWithParent<T>` + `IPlatformComponent`, counted by `PlatformReadinessState`), `-.->` = supporting resource not counted toward readiness (transport and persistence), dashed boxes = annotations carrying config data.

Transport and persistence are wait dependencies of the ServiceControl instances, **not** readiness children: the platform reaches `Running` based only on its `IPlatformComponent` children (error, audit, monitoring, ServicePulse).

## Discovery patterns

At `BeforeStartEvent`, the `PlatformTopologyEventingSubscriber` discovers all child resources of the platform via `IResourceWithParent<ParticularPlatformResource>`, then runs four steps:

1. **Validate topology:** if no children are present, publishes `RuntimeUnhealthy` (Error style) on the platform.
2. **Validate container image version alignment:** if the ServiceControl error/audit/monitoring instances have mismatched container image tags, logs a warning.
3. **Validate license:** resolves the license parameter; if it is empty, logs a warning listing the search paths (or an error if no default search path exists).
4. **Register child count** in `PlatformReadinessState`.

At `ResourceReadyEvent`, the subscriber finds the parent platform via the child's `Parent` property and calls `readinessState.MarkReady(platform, child.Name)`. When the last child becomes ready (and the expected count is greater than zero), the platform state changes to `Running` exactly once.

At `ResourceStoppedEvent`, if a platform child stops, the platform's state changes to `RuntimeUnhealthy`.

> See [Aspire Custom Integration Guide — Resource type design](aspire-integration-guide.md#resource-type-design) and [Synthetic parent resources](aspire-integration-guide.md#synthetic-parent-resources) for best practices on keeping resource classes and annotation shapes minimal, and for the rationale behind synthetic grouping nodes like `ParticularPlatformResource`.

### Annotations — for external references

Used for: [`IPlatformTransportAnnotation`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Transport/IPlatformTransportAnnotation.cs), [`PlatformLicenseAnnotation`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Licensing/PlatformLicenseAnnotation.cs), [`IPlatformPersistenceAnnotation`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Persistence/IPlatformPersistenceAnnotation.cs).

Annotations attached to the platform resource hold references to configuration or resources that exist outside the readiness-child tree:

- **Transport** — consumer-supplied (such as `builder.AddAzureServiceBus(...)`) or platform-created (Learning transport creates its own connection-string resource). The integration doesn't own or extend those resource types; instead, a new annotation type is authored per transport. All transport annotations implement `IPlatformTransportAnnotation`; `WithTransportFrom(platform)` invokes `ApplyTo(...)` to project `TRANSPORTTYPE` + `CONNECTIONSTRING` onto platform components (Azure Service Bus and RabbitMQ share the `PlatformTransportAnnotation` base). Each annotation should stay minimal — only fields intrinsic to the transport itself. Configuration that describes how a *specific component* uses the transport (e.g., the SC error instance's throughput-reporting credentials for ASB) belongs on the component as an opt-in extension, not on the transport annotation. See [Opt-in extensions on child resources](#opt-in-extensions-on-child-resources) below.
- **License parameter** — a plain `ParameterResource` named `{platform-name}-license` (secret), created in `AddParticularPlatform` and held in `PlatformLicenseAnnotation`. Its `Default` value has an auto-discovery search path (see [License configuration](#license-configuration)).
- **Persistence reference** — `IPlatformPersistenceAnnotation` is attached by `WithStorageRavenDB(...)` (and, transitively, `AddStorageRavenDB(...)`), `WithStorageSqlServer(...)` or `WithStoragePostgreSql(...)` to record which persistence resource the platform uses. The public API calls it *storage*, as ServiceControl does, to avoid confusion with NServiceBus persistence; the internal types keep the *persistence* name. The `Persistence` methods of 1.x (`AddPersistenceRavenDb`, `WithPersistenceRavenDb`, and `WithPersistence` on the instances) are obsolete and forward to the `Storage` ones. The annotation holds a reference to the persistence `IResource` and an `ApplyConfig(EnvironmentCallbackContext)` method that projects the persistence env vars onto a consuming component.

> **Key Design:** When supporting a new transport (or persistence) integration, **do not subclass or extend existing annotation/resource types**. Instead, create a new annotation class for the integration, with any additional fields needed. This ensures configuration boundaries and extensibility, without growing or tightly coupling the platform's core annotations.

> See [Anti-patterns to avoid](aspire-integration-guide.md#anti-patterns-to-avoid) and [Mental model](aspire-integration-guide.md#mental-model) in the Aspire Custom Integration Guide for a full list of architectural anti-patterns (including annotation misuse) and the reasoning behind treating resources as a discriminated union of annotations.

### Typed children — for platform-owned resources with fixed identity

Used for: [`ServiceControlErrorInstanceResource`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/ServiceControlErrorInstanceResource.cs), [`ServiceControlAuditInstanceResource`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/ServiceControlAuditInstanceResource.cs), [`ServiceControlMonitoringInstanceResource`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/ServiceControlMonitoringInstanceResource.cs), [`ServicePulseResource`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/ServicePulseResource.cs).

Each of these is owned by the platform and has a single, fixed role. All implement [`IPlatformComponent`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/IPlatformComponent.cs) and `IResourceWithParent<ParticularPlatformResource>`. The subscriber finds them by class type, e.g.:

```csharp
var errorInstance = children.OfType<ServiceControlErrorInstanceResource>().SingleOrDefault();
```

No annotation is needed — the concrete type *is* the identity. `IResourceWithParent<ParticularPlatformResource>` on each resource supplies both the discovery path and the readiness coupling.

### Marker annotation — for platform-owned persistence with multiple implementations

Used for: [`IPlatformPersistenceAnnotation`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Persistence/IPlatformPersistenceAnnotation.cs) (implemented by `RavenDbPlatformPersistenceAnnotation`, `SqlServerPlatformPersistenceAnnotation` and `PostgreSqlPlatformPersistenceAnnotation`).

Persistence is **not** modelled as a typed readiness child. The persistence resource itself is an ordinary connection-string resource: the platform-owned `RavenDbPlatformPersistenceResource` (a `ContainerResource, IResourceWithConnectionString`), or a consumer-supplied resource for SQL Server and PostgreSQL. The link to the platform is carried by an annotation attached to the platform, which also knows how to project its env vars onto a consuming component:

```csharp
interface IPlatformPersistenceAnnotation : IResourceAnnotation {
    IResource Resource { get; }                       // the persistence resource
    void ApplyConfig(EnvironmentCallbackContext context);  // projects e.g. RAVENDB_CONNECTIONSTRING
}
```

The SQL Server and PostgreSQL annotations also implement the internal `IRelationalPlatformPersistenceAnnotation`, which adds the connection's default schema (`dbo` / `public`) and the message body storage passed to `WithStorageSqlServer` / `WithStoragePostgreSql`. Instances that use one of them accept the per-instance database settings described in [Database schema and message body storage](#database-schema-and-message-body-storage); RavenDB-backed instances reject them. The marker keeps that distinction out of the RavenDB types.

`WithStoragePostgreSql(database, messageBodyStorage, settings => ...)` can also configure token authentication through `PostgreSqlStorageSettings` (`TokenAuthentication` = `AzureEntraId` or `AwsRdsIam`, `Username`, `TokenScope`). The annotation then projects `DATABASE_CONNECTIONSTRING` as the database resource followed by `;Username=...;Token Authentication=...` (and `;Token Scope=...`), which ServiceControl reads and removes before connecting. It's a persistence setting rather than an instance setting because every instance that shares the database connects as the same role:

- `Username` is an `IExpressionValue`, so it can be a parameter or a deployment output such as `AzureUserAssignedIdentityResource.PrincipalName`. It is inserted unquoted, because quoting only works on a resolved value.
- On Azure Container Apps, Aspire gives each container app its own managed identity and registers it as a PostgreSQL Entra administrator under the identity's name, which would give the error and audit instances different roles. Giving them a shared user-assigned identity (`AddAzureUserAssignedIdentity` / `WithAzureUserAssignedIdentity`) and using its principal name as `Username` avoids that without this package depending on `Aspire.Hosting.Azure`. Aspire also sets `AZURE_CLIENT_ID` and `AZURE_TOKEN_CREDENTIALS` on the container apps, which the default Azure credential chain uses.
- The database resource itself, not its connection string expression, is the first value of the expression, so publishing environments still see the instances referencing the database.

A ServiceControl instance receives persistence in two steps:

1. The component's `WithStorage(storage)` extension validates that `persistence` is a registered platform persistence (via `ParticularPlatformResource.TryGetPersistenceConfig`), then attaches a `WaitAnnotation` (`WaitUntilHealthy`), a dashboard relationship, and a copy of the matching `IPlatformPersistenceAnnotation`.
2. At env-var projection time the error/audit instance reads its `IPlatformPersistenceAnnotation` and calls `ApplyConfig(context)`. If no persistence annotation is present, it throws.

When adding a new persistence implementation:

- If the platform runs the database itself, create a new resource type (e.g., `RavenDbPlatformPersistenceResource`) — an ordinary connection-string resource. SQL Server and PostgreSQL don't have one: the consumer supplies the database.
- Create a new annotation type (e.g., `SqlServerPlatformPersistenceAnnotation`) implementing `IPlatformPersistenceAnnotation`, projecting that backend's env vars from `ApplyConfig`; **do not extend existing annotations**.
- Expose `With...` (and, when the platform runs the database, `Add...`) extensions that attach the annotation.

### Additional annotations on child resources

- [`RemoteInstanceAnnotation`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/RemoteInstanceAnnotation.cs) — lets error instances point to remote audit. Holds the audit resource (`Instance`) and a `ReferenceExpression` (`Endpoint`); the error instance projects them into `REMOTEINSTANCES` as a JSON array of `{"api_uri": "..."}` entries, keeping only the first of the audit instances that share a store (see [Database schema and message body storage](#database-schema-and-message-body-storage)).
- [`ThroughputQueueAnnotation`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/ThroughputQueueAnnotation.cs) — carries the usage queue name between error/monitoring.
- [`ThroughputReportingAnnotation`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/ThroughputReporting/ThroughputReportingAnnotation.cs) — marker annotation attached to an error instance if throughput reporting requires extra configuration. Records the `IThroughputReportingProvider` that supplied the configuration so validators/publish hooks/tests can introspect the wire-up. The provider itself projects the env vars (see [Opt-in extensions](#opt-in-extensions-on-child-resources)).
- [`RunModeAnnotation`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/RunModeAnnotation.cs) — carries the `PlatformRunMode` for a ServiceControl instance (see [Run modes](#run-modes)).
- [`DatabaseSchemaAnnotation`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/DatabaseSchemaAnnotation.cs) and [`MessageBodyStorageAnnotation`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/MessageBodyStorage/MessageBodyStorageAnnotation.cs) — the schema and the `MessageBodyStorageProvider` of an error or audit instance backed by SQL Server or PostgreSQL, when the instance sets its own (see [Database schema and message body storage](#database-schema-and-message-body-storage)).

### Opt-in extensions on child resources

Some component configuration is genuinely optional (the user opts in by chaining a `With...` method on the child builder). The convention follows three pieces:

1. **A data-carrying or marker annotation.** Some opt-ins own their value directly (e.g., `ThroughputQueueAnnotation` holds the queue name). Pluggable opt-ins use a thin marker that carries a provider instance (e.g., `ThroughputReportingAnnotation` holds an `IThroughputReportingProvider`); the provider owns the values and the env vars are the projection.
2. **Centralised `const string` env-var names** in the [`PlatformEnvironment`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/PlatformEnvironment.cs) static class (e.g., `PlatformEnvironment.ServiceControl.LicensingComponent.ServiceControlThroughputDataQueue`, `PlatformEnvironment.ServiceControl.LicensingComponent.AzureServiceBus.ServiceBusName`). Each env-var contract lives in one place, organised by the component/transport that consumes it.
3. **An extension method** on `IResourceBuilder<TComponent>` in the appropriate `…Extensions.cs` file (e.g., `ErrorInstanceExtensions.WithThroughputReporting`). For pluggable opt-ins like throughput reporting it accepts a provider interface (`IThroughputReportingProvider`); `WithThroughputReporting` calls `provider.ApplyTo(errorInstance)` (which validates inputs — e.g. that the platform transport matches the provider — and projects the env vars), then attaches the marker annotation so the wire-up is introspectable.

This shape lets cross-resource consumers read the values back via `TryGetLastAnnotation<T>(...)`. For example, `MonitoringInstanceExtensions.WithThroughputQueueFrom(errorInstance)` reads `ThroughputQueueAnnotation` off the error instance to copy the queue name onto monitoring without forcing the caller to repeat it. New opt-in extensions should mirror the pattern so the same consumer-side reuse stays available.

### Run modes

Each ServiceControl instance (error, audit, monitoring) supports a [`PlatformRunMode`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/PlatformRunMode.cs) set via `WithRunMode(...)`, stored in a `RunModeAnnotation` and projected to a container argument by `WithRunModeArgs()`: `SetupAndRun` (default) → `--setup-and-run`, `Setup` → `--setup`, `Run` → no argument. Audit instances that share a store are the exception; see [Database schema and message body storage](#database-schema-and-message-body-storage).

### Database schema and message body storage

Error and audit instances backed by SQL Server or PostgreSQL have two settings that belong to the instance rather than the persistence, because several instances can share one database:

- `WithDatabaseSchema(schema)` → `DATABASE_SCHEMA`. When unset, ServiceControl uses the connection's default schema for error instances and `sc_audit` for audit instances.
- `WithMessageBodyStorage(provider)` → `MESSAGEBODY_*`. The providers are `MessageBodyStorageFileSystem` (a named volume), `MessageBodyStorageAzureBlob` (`FromConnectionString` / `FromServiceUri`) and `MessageBodyStorageS3`. Instances that don't set their own use the provider passed to `WithPersistenceSqlServer(database, messageBodyStorage)` / `WithPersistencePostgreSql(database, messageBodyStorage, ...)`, which `IRelationalPlatformPersistenceAnnotation.MessageBodyStorage` holds. It's a required argument rather than a default, because no location works on every host (see below), so leaving it out is a compile-time error. That provider can't name its volume, container or key prefix, because the instances that use the database are in different stores; registering the persistence throws an `ArgumentException` if it does.

They follow the opt-in pattern (annotation + provider + `PlatformEnvironment` constants) with one difference: the extension methods only record an annotation, and `InstanceStorageSettings.Apply` projects the settings at `BeforeStartEvent`, in both run and publish mode. Each instance subscribes to the event in `Add*Instance`, while the application is built, so the handler runs before the eventing subscribers of publishing environments (such as Azure Container Apps) read the instance's volumes and env vars. Resolving late is needed because:

- The outcome depends on the persistence, the schema and the other instances, which can be configured in any order. For example, the body location is derived from the schema unless it's named explicitly.
- A `FileSystem` volume has to exist as a `ContainerMountAnnotation`, which can't be added from an environment callback.

The *store* of an instance is its persistence resource plus its effective schema (`InstanceStore`). Instances in the same store share a body location, because ServiceControl's retention deletes bodies by time period for the whole store; instances in different stores must not share one. Unless named explicitly, locations are derived from the store: the volume name (via `VolumeNameGenerator`, mounted over `/home/app`, the only directory the images' non-root user owns), the Azure Blob container name and the S3 key prefix. On Azure Container Apps, Aspire creates an Azure Files share per container app rather than per volume name, so instances sharing a store need a shared Azure Blob or S3 location there. That's why the persistence takes the storage as a required argument rather than defaulting to a volume: a volume works for Docker Compose, where the containers share it, but on Container Apps, audit instances that share a store would each keep their bodies on their own share, and the one the error instance queries couldn't read the bodies of messages the others ingested.

Audit instances that share a store ingest into the same tables, so the error instance registers only the first of them as a remote instance; [querying more than one would show each audit message more than once](https://docs.particular.net/servicecontrol/audit-instances/scaling-out-ingestion). The others keep ingesting. This is decided when `REMOTEINSTANCES` is evaluated, so it doesn't depend on the order in which schemas are set.

For the same reason, setup runs once per store, from the first audit instance. At `BeforeStartEvent`, each of the others without a `RunModeAnnotation` gets `Run` and a `WaitAnnotation` on the first instance: `WaitForCompletion` when the first instance runs `Setup` only, `WaitUntilHealthy` otherwise. The annotation is added directly because `WaitFor` also waits for the parent of the dependency, which is the platform, and a resource can't wait for its own parent. In Docker Compose, the wait becomes `depends_on` with `service_started` or `service_completed_successfully`. Compose has no health check for the instance, so `service_started` doesn't guarantee that setup has finished.

Validation at the same point throws when a schema or message body storage is set on an instance that doesn't use SQL Server or PostgreSQL, and when an error and an audit instance resolve to the same store (ServiceControl doesn't support that; audit instances can share a store).

`PlatformTopologyEventingSubscriber` also logs warnings at `BeforeStartEvent` (`MessageBodyStorageValidation`) for combinations that start but lose message bodies. They're warnings rather than errors because whether a volume is shared depends on where the platform is deployed:

- Audit instances that share a store but have different body locations: the error instance only queries one of them, so it can't read the bodies the others ingest.
- Audit instances that share a store and use `MessageBodyStorageFileSystem`, when publishing to anything other than Docker Compose. Containers only share a named volume on one Docker host, which covers running locally and Docker Compose; on Azure Container Apps each container app gets its own share. `Aspire.Hosting.Docker` isn't referenced, so its compute environment is recognized by type name; if that ever changes, the warning appears more often, not less.
- Instances in different stores with the same body location, given explicitly or derived from schema names that only differ in case and punctuation (`audit_one` / `audit-one`). Locations are compared through each provider's internal `Location(store)`, built from the names and manifest expressions without resolving any values. The same location given in two forms, such as a storage account passed once as a parameter and once as a resource, compares as different, so that case can go unwarned, but a warning is never wrong. `MessageBodyStorageProvider` has an internal constructor, so the three providers in this assembly are the only ones and all of them are compared.

### Adding new transports or persistence types

**Do not extend or subclass base platform annotation/resource types for new integrations.**

Instead, follow this process:

1. Create a new annotation type (e.g., `FooTransportAnnotation` implementing `IPlatformTransportAnnotation`, or `BarPersistenceAnnotation` implementing `IPlatformPersistenceAnnotation`) for the new integration, including any extra configuration required by that transport or persistence provider. Attach with `.WithAnnotation(...)`.
2. If a new resource is needed, define a new resource type (an ordinary `IResourceWithConnectionString` for persistence; transport resources are typically consumer-supplied).
3. Connect with `WithParentRelationship`/`WithRelationship` and annotate, without altering base classes.
4. Consumers discover all platform integrations by reading the attached annotation types for transport and persistence; new annotations are automatically discovered if they implement the correct marker interfaces.

**Each integration remains isolated, versionable, and avoids breaking existing integrations.**

## Lifecycle sequence

```mermaid
sequenceDiagram
    autonumber
    participant AH as AppHost.cs
    participant DAB as AppBuilder
    participant Res as Platform resource
    participant Sub as Topology subscriber
    participant Orc as Orchestrator
    participant RNS as Notification service
    participant Child as Child containers
    participant Proj as Consumer projects

    rect rgb(235, 244, 255)
        Note over AH,Res: Configuration phase
        AH->>DAB: AddParticularPlatform("particular")
        DAB->>Res: new ParticularPlatformResource
        DAB->>Res: Create name-license parameter, default = ServicePlatformDefaultLicense
        DAB->>Res: WithInitialState Starting, ExcludeFromManifest, PlatformLicenseAnnotation
        DAB->>Sub: TryAddSingleton PlatformReadinessState + TryAddEventingSubscriber
        AH->>Res: WithTransportLearning() / WithTransportAzureServiceBus(...) / WithTransportRabbitMQ(...) / WithTransportAmazonSqs(...) / WithTransportSqlServer(...)
        Note right of Res: Attach IPlatformTransportAnnotation (Learning also creates and parents its own connection-string resource).
        AH->>Res: AddStorageRavenDB("raven")
        Note right of Res: Create RavenDB connection-string resource (parent relationship + wait). Attach IPlatformPersistenceAnnotation to platform.
        AH->>Res: AddServiceControlErrorInstance / AddServiceControlAuditInstance / AddServiceControlMonitoringInstance / AddServicePulse
        Note right of Res: Each IPlatformComponent child created with Parent=platform. License, transport, persistence, run-mode and WaitAnnotations wired NOW. Env vars projected via callbacks at manifest/runtime time.
    end

    rect rgb(240, 255, 240)
        Note over AH,Proj: Runtime phase
        AH->>Orc: builder.Build().Run()
        Orc->>Sub: BeforeStartEvent
        Sub->>Sub: FindChildren via IResourceWithParent. Validate topology — if no children, PublishUpdate RuntimeUnhealthy.
        Sub->>Sub: Validate SC image-version alignment, validate license (warn/error if empty).
        Sub->>Sub: readinessState.Register(platform, children.Count)

        Orc->>Child: Start respecting WaitAnnotations
        Note right of Child: transport + persistence (via WaitAnnotations) then error/audit/monitoring, ServicePulse references error/monitoring endpoints
        Child-->>RNS: State = Running + Healthy

        loop Per child, as each becomes Ready
            RNS-->>Sub: ResourceReadyEvent
            Sub->>Sub: FindParentPlatform via Parent property. readinessState.MarkReady(platform, child.Name)
        end

        Note over Sub: When MarkReady returns true (last child ready), exactly once
        Sub->>RNS: PublishUpdateAsync(platform, State = Running, Style = Success)

        Orc->>Proj: Projects waiting WaitFor(platform) unblock and start

        opt If a child stops
            RNS-->>Sub: ResourceStoppedEvent
            Sub->>Sub: readinessState.MarkStopped(child.Name)
            Sub->>RNS: PublishUpdateAsync(platform, State = RuntimeUnhealthy, Style = Warn)
        end
    end
```

## Key invariants

- **Platform resource has no mutable state.** Config lives on annotations (`IPlatformTransportAnnotation`, `PlatformLicenseAnnotation`, `IPlatformPersistenceAnnotation`) attached at configuration time.
- **No subclassing of base platform annotation/resource types for extensions.** New transport/persistence integrations are added with new annotation types containing only the relevant fields.
- **Cross-wiring happens at configuration time, order-independently.** `With*` fluent methods attach annotations and register callbacks carrying `ReferenceExpression`s rather than resolved values, so the declaration order of resources doesn't matter — endpoints, connection strings, persistence config, and run-mode args are resolved when env vars/args are projected at manifest/runtime time. See [Late-bound cross-wiring](#late-bound-cross-wiring). The database schema and message body storage of SQL Server and PostgreSQL instances are resolved at `BeforeStartEvent` instead; see [Database schema and message body storage](#database-schema-and-message-body-storage).
- **Platform readiness ↔ all `IPlatformComponent` children ready.** Readiness tracked by [`PlatformReadinessState`](https://github.com/Particular/Particular.Aspire.Hosting.ServicePlatform/blob/main/src/Particular.Aspire.Hosting.ServicePlatform/Platform/PlatformReadinessState.cs). Transport and persistence are wait dependencies, not readiness children.
- **Missing transport is detected when first consumed.** `ParticularPlatformResource.GetTransport()` throws if no transport annotation is present.
- **Missing persistence is detected when first consumed.** A ServiceControl instance throws at env-var projection time if it has no `IPlatformPersistenceAnnotation`.
- **No children → unhealthy state.** Marked `RuntimeUnhealthy` by the eventing subscriber at runtime.
- **Children die with platform.** Lifecycle coupling via `IResourceWithParent<ParticularPlatformResource>`.

> For broader Aspire integration principles — project layout, naming conventions, lifecycle patterns, and connection string design — consult the [Aspire Custom Integration Guide](aspire-integration-guide.md).

## Extension API usage example

```csharp
// AppHost.cs
var transport = builder.AddAzureServiceBus("transport"); // or AddConnectionString / AddRabbitMQ / etc.

var platform = builder.AddParticularPlatform("platform")
    .WithTransportAzureServiceBus(transport); // or .WithTransportLearning()
                                              //    .WithTransportRabbitMQ(RabbitMqRouting.QuorumConventionalRouting, rabbit)
                                              //    .WithTransportAmazonSqs("us-east-1", accessKey, secretKey)

var persistence = platform.AddStorageRavenDB("ravendb");

var tenantId       = builder.AddParameter("asb-tenant-id");
var subscriptionId = builder.AddParameter("asb-subscription-id");
var clientId       = builder.AddParameter("asb-client-id");
var clientSecret   = builder.AddParameter("asb-client-secret", secret: true);

var error = platform.AddServiceControlErrorInstance("servicecontrol", persistence)
    .WithThroughputQueue("particular.throughput")
    .WithThroughputReporting(new ThroughputReportingAzureServiceBus(  // opt-in: SC reports ASB throughput
        tenantId.Resource,
        subscriptionId.Resource,
        clientId.Resource,
        clientSecret.Resource));                                      // serviceBusName + managementUrl optional

// Implicitly wires error → audit: AddServiceControlAuditInstance internally calls
// error.WithRemoteInstance(audit), attaching a RemoteInstanceAnnotation whose
// ReferenceExpression resolves at manifest/runtime time. See "Late-bound cross-wiring" below.
var audit = platform.AddServiceControlAuditInstance("servicecontrol-audit", error, persistence);
var monitoring = platform.AddServiceControlMonitoringInstance("servicecontrol-monitoring")
    .WithThroughputQueueFrom(error);                   // copies the throughput queue name from error
platform.AddServicePulse("servicepulse", error, monitoring);

// Optionally inject license + transport into a consumer project:
builder.AddProject<Projects.MyWorker>("worker")
    .WithParticularPlatform(platform);
```

The matching providers for the other transports are `ThroughputReportingAmazonSqs(accessKey?, secretKey?, profile?, region?, prefix?)` and `ThroughputReportingSqlServer(connectionString?, additionalCatalogs?)`.

RabbitMQ needs no throughput reporting provider. Since ServiceControl 6.5, usage reporting reads queue statistics from the RabbitMQ management API of the transport, and the transport requires that API at startup. With Aspire's `AddRabbitMQ(...)`, call `WithManagementPlugin()` on the resource: ServiceControl infers the management URL from the broker host (port 15672, or 15671 with TLS) and reuses the broker credentials. If a RabbitMQ container has no endpoint named `management` and none targeting port 15672 or 15671, the AppHost logs a warning at startup that names the resource. It only warns, because the management API can be exposed in ways the app model doesn't show. `WithTransportRabbitMQ` does not enable the plugin itself, because that would add an `Aspire.Hosting.RabbitMQ` dependency to a package that otherwise takes any `IResourceWithConnectionString`. For an external broker added with `AddConnectionString(...)`, ServiceControl infers the URL the same way. To override it, add the `ManagementApiUrl`, `ManagementApiUserName`, and `ManagementApiPassword` options to a key/value connection string. ServiceControl ignores these options when the connection string is an `amqp://` URI, which is what `AddRabbitMQ(...)` produces. See the [ServiceControl RabbitMQ transport documentation](https://docs.particular.net/servicecontrol/transports#rabbitmq).

### Late-bound cross-wiring

The example above hides one piece of wiring: `error` is declared before `audit`, yet `REMOTEINSTANCES` on the error instance must point at the audit endpoint. This works because cross-wiring is captured as a deferred expression, not a value:

1. `AddServiceControlAuditInstance(name, error, persistence)` constructs the audit resource and, as a side effect, calls `error.WithRemoteInstance(audit)`. This is what makes the `error` parameter meaningful.
2. `WithRemoteInstance` attaches a `RemoteInstanceAnnotation` to the error instance, holding a `ReferenceExpression` over `audit.GetEndpoint(ServiceControlAuditInstanceResource.HttpEndpointName)`. No URL is resolved at this point.
3. `ServiceControlErrorInstanceResource` registers an env-var callback that, at manifest generation and at orchestrator startup, reads all `RemoteInstanceAnnotation`s off itself and projects `REMOTEINSTANCES` (a JSON array of `{"api_uri": "..."}`) from the now-resolvable `ReferenceExpression`s.

The same pattern is used for any cross-resource env var whose right-hand side is an endpoint or connection string from another resource (e.g. ServicePulse's `SERVICECONTROL_URL` and `MONITORING_URL`, or the persistence `RAVENDB_CONNECTIONSTRING` applied via `IPlatformPersistenceAnnotation.ApplyConfig`). This is why declaration order is irrelevant: the only thing the configuration phase needs is the builder reference, not the resolved endpoint.

### License configuration

License configuration options (all on `IResourceBuilder<ParticularPlatformResource>`):

- `.WithLicenseFromFile("license.xml")` — sets the license parameter default to read from a specific file path (`ServicePlatformFileLicense`).
- `.WithLicenseFromText(licenseXml)` — sets the default to inline license XML (`ServicePlatformTextLicense`).
- Default (`ServicePlatformDefaultLicense`): auto-discovers, in order, from:
  1. `license.xml` next to the AppHost binary (`AppDomain.CurrentDomain.BaseDirectory`),
  2. `%LOCALAPPDATA%/ParticularSoftware/license.xml`,
  3. `%PROGRAMDATA%/ParticularSoftware/license.xml` (CommonApplicationData),
  4. the `PARTICULARSOFTWARE_LICENSE` environment variable,
  5. a built-in `"Trial"` license. This final source always resolves, so the default license is never empty — the license-validation warning applies when a `WithLicenseFrom*` override resolves to nothing or the license is `Trial`.

## Env vars applied to each child

Env-var callbacks are registered at configuration time but evaluated when the manifest is generated / the orchestrator starts (see [Late-bound cross-wiring](#late-bound-cross-wiring)).

| Target       | License                        | Transport                              | Persistence                  | Remote instances              | ServicePulse URLs                                             |
| ------------ | ------------------------------ | -------------------------------------- | ---------------------------- | ----------------------------- | ------------------------------------------------------------- |
| Error        | ✅ `PARTICULARSOFTWARE_LICENSE` | ✅ `TRANSPORTTYPE` + `CONNECTIONSTRING` | ✅ `RAVENDB_CONNECTIONSTRING`, or `STORAGETYPE` + `DATABASE_CONNECTIONSTRING` | ✅ `REMOTEINSTANCES` (→ audit) | —                                                             |
| Audit        | ✅                              | ✅                                      | ✅                            | —                             | —                                                             |
| Monitoring   | ✅                              | ✅                                      | —                            | —                             | —                                                             |
| ServicePulse | ✅                              | —                                      | —                            | —                             | ✅ `SERVICECONTROL_URL` (→ error) + `MONITORING_URL` (→ monitoring, or `"!"` when no monitoring) |
| RavenDB      | —                              | —                                      | —                            | —                             | —                                                             |

Queue-name env vars (always applied with defaults; overridable):

- Error → `SERVICEBUS_ERRORQUEUE` via `WithErrorQueueName(name)` (default `error`).
- Audit → `SERVICEBUS_AUDITQUEUE` via `WithAuditQueueName(name)` (default `audit`).
- Monitoring → `MONITORING_INSTANCENAME` via `WithMonitoringQueueName(name)`.

The Error instance can additionally receive opt-in env vars from caller-chained extensions:

- `WithThroughputQueue(name)` → `LICENSINGCOMPONENT_SERVICECONTROLTHROUGHPUTDATAQUEUE`
- `WithThroughputReporting(new ThroughputReportingAzureServiceBus(tenantId, subscriptionId, clientId, clientSecret, serviceBusName?, managementUrl?))` → `LICENSINGCOMPONENT_ASB_TENANTID` + `..._SUBSCRIPTIONID` + `..._CLIENTID` + `..._CLIENTSECRET` (and `..._SERVICEBUSNAME` / `..._MANAGEMENTURL` when those optional arguments are supplied)
- `WithThroughputReporting(new ThroughputReportingRabbitMq(apiUrl?, userName?, password?))` (obsolete) → `LICENSINGCOMPONENT_RABBITMQ_APIURL` + `..._USERNAME` + `..._PASSWORD` (each only when supplied). ServiceControl 6.5 and later ignore these variables; they only affect pinned older image tags.
- `WithThroughputReporting(new ThroughputReportingAmazonSqs(accessKey?, secretKey?, profile?, region?, prefix?))` → `LICENSINGCOMPONENT_AMAZONSQS_ACCESSKEY` + `..._SECRETKEY` + `..._PROFILE` + `..._REGION` + `..._PREFIX` (each only when supplied)
- `WithThroughputReporting(new ThroughputReportingSqlServer(connectionString?, additionalCatalogs?))` → `LICENSINGCOMPONENT_SQLSERVER_CONNECTIONSTRING` + `..._ADDITIONALCATALOGS` (each only when supplied)

Error and audit instances backed by SQL Server or PostgreSQL additionally receive (see [Database schema and message body storage](#database-schema-and-message-body-storage)):

- `STORAGETYPE` (`SQLServer` / `PostgreSQL`) + `DATABASE_CONNECTIONSTRING` from the persistence annotation. The images set `StorageType=RavenDB`; ServiceControl reads the uppercase name first, so it takes precedence. With PostgreSQL token authentication, the connection string also carries `Username`, `Token Authentication` and optionally `Token Scope`.
- `WithDatabaseSchema(schema)` → `DATABASE_SCHEMA`
- `MESSAGEBODY_STORAGETYPE` and the provider's settings: `MESSAGEBODY_FILESYSTEM_STORAGEPATH` (plus a volume), `MESSAGEBODY_AZURE_CONNECTIONSTRING` or `..._SERVICEURI` + `..._MANAGEDIDENTITYCLIENTID` + `..._CONTAINERNAME`, or `MESSAGEBODY_S3_BUCKETNAME` + `..._KEYPREFIX` + `..._REGION` + `..._SERVICEURL` + `..._ACCESSKEYID` + `..._SECRETACCESSKEY` (optional ones only when supplied)

The Monitoring instance can additionally receive `MONITORING_SERVICECONTROLTHROUGHPUTDATAQUEUE` via `WithThroughputQueueFrom(error)` (copies the queue name off the error instance's `ThroughputQueueAnnotation`) or `WithThroughputQueue(name)` (sets it directly).

Wait dependencies: error and audit wait for persistence; error, audit, and monitoring wait for the transport connection resource when one exists (Azure Service Bus, RabbitMQ). ServicePulse references error/monitoring endpoints without explicit waits. Opt-in extensions add env vars but no wait dependencies.

## See Also

- [**Aspire Custom Integration Guide**](aspire-integration-guide.md) — best practices, anti-patterns, mental model, and implementation patterns for building Aspire integrations (recommended reading for anyone extending this platform)
