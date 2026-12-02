# Particular.Aspire.Hosting.ServicePlatform

The `Particular.Aspire.Hosting.ServicePlatform` package is an [Aspire](https://aspire.dev/) hosting integration that runs the Particular Platform (the ServiceControl instances, ServicePulse, persistence, and message transport) as part of an Aspire AppHost. It is intended for developers and technical leads who run the platform locally during development and want the same AppHost to carry through to publish-mode deployments, without maintaining a separate set of infrastructure scripts.

See the [Aspire documentation](https://docs.particular.net/platform/aspire) for more details on how to use it.

## Installation

Add the package to your Aspire AppHost project:

```sh
dotnet add package Particular.Aspire.Hosting.ServicePlatform
```

## Quick start

Add the Particular Service Platform to your AppHost with sensible defaults:

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var platform = builder
    .AddParticularPlatform("particular")
    .AddDefaultComponents();

builder.Build().Run();
```

`AddDefaultComponents()` wires up the Learning transport, a RavenDB persistence container, ServiceControl error/audit/monitoring instances, and ServicePulse.

To attach an NServiceBus endpoint to the platform so it picks up the configured transport and license:

```csharp
builder.AddProject<Projects.MyEndpoint>("my-endpoint")
    .WithParticularPlatform(platform);
```

For production use, swap the defaults for a real transport, persistence store, and license:

```csharp
var asb = builder.AddAzureServiceBus("asb");
var ravenDb = builder.AddRavenDB("ravendb");

builder
    .AddParticularPlatform("particular")
    .WithTransportAzureServiceBus(asb)
    .WithPersistenceRavenDb(ravenDb)
    .WithLicenseFromFile("license.xml")
    .AddDefaultComponents();
```

ServiceControl can also store its data in an existing SQL Server or PostgreSQL database. The Error and Audit instances can share the database; each uses its own schema and stores message bodies on its own volume unless configured otherwise:

```csharp
var serviceControlDb = builder.AddConnectionString("servicecontrol-db");
var blobServiceUri = builder.AddParameter("blob-service-uri");

var platform = builder
    .AddParticularPlatform("particular")
    .WithTransportAzureServiceBus(asb)
    .WithPersistenceSqlServer(serviceControlDb); // or .WithPersistencePostgreSql(...)

var error = platform.AddServiceControlErrorInstance("error", serviceControlDb)
    .WithMessageBodyStorage(MessageBodyStorageAzureBlob.FromServiceUri(blobServiceUri.Resource));

platform.AddServiceControlAuditInstance("audit", error, serviceControlDb)
    .WithDatabaseSchema("audit");

platform.AddDefaultComponents();
```

To [scale out audit ingestion](https://docs.particular.net/servicecontrol/audit-instances/scaling-out-ingestion), add several Audit instances with the same database and schema. Only the first of them that keeps running is registered as a remote instance of the Error instance, so ServicePulse doesn't show each audit message more than once. The first one also runs setup; the others run without setup and start after it, unless their run mode is set with `WithRunMode`.

Message bodies are stored in a location derived from the database and schema names, unless it's set explicitly, for example with `MessageBodyStorageAzureBlob.FromServiceUri(uri, settings => settings.ContainerName = "bodies")`. Instances in different schemas must not share a location, so schemas whose names only differ in punctuation, such as `audit_one` and `audit-one`, need an explicit location for one of them.

SQL Server needs Full-Text Search installed, which the `mcr.microsoft.com/mssql/server` images don't include.

PostgreSQL can authenticate with a token from Microsoft Entra ID (Azure Database for PostgreSQL) or AWS IAM (Amazon RDS and Aurora) instead of a password. On Azure Container Apps, give the Error and Audit instances a shared user-assigned identity, so that they connect as the same database role:

```csharp
var identity = builder.AddAzureUserAssignedIdentity("servicecontrol-identity");
var serviceControlDb = builder.AddAzurePostgresFlexibleServer("postgres").AddDatabase("servicecontrol");

var platform = builder
    .AddParticularPlatform("particular")
    .WithTransportAzureServiceBus(asb)
    .WithPersistencePostgreSql(serviceControlDb, settings =>
    {
        settings.TokenAuthentication = PostgreSqlTokenAuthentication.AzureEntraId; // or AwsRdsIam
        settings.Username = identity.Resource.PrincipalName; // a parameter, or ReferenceExpression.Create($"role-name")
    });

var error = platform.AddServiceControlErrorInstance("error", serviceControlDb)
    .WithAzureUserAssignedIdentity(identity);

platform.AddServiceControlAuditInstance("audit", error, serviceControlDb)
    .WithAzureUserAssignedIdentity(identity);
```

When the database runs locally as a container with a password (for example with `RunAsContainer()`), only set token authentication in publish mode.

## How to Test Locally

The tests in `src/Particular.Aspire.Hosting.ServicePlatform.UnitTests` are approval tests that exercise the Aspire `publish` operation and verify the generated manifest. They do not start any runtime services, so no databases, message brokers, or containers need to be running on the host machine.

### Required infrastructure

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) — the version pinned in [`global.json`](global.json).

No connection string configuration or Docker container is required to run the tests.

### Building and running the tests

From the repository root:

```sh
dotnet build src/Particular.Aspire.Hosting.ServicePlatform.slnx
dotnet test  src/Particular.Aspire.Hosting.ServicePlatform.slnx
```

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

Licensed under the [RPL-1.5](LICENSE.md). See also [SECURITY.md](SECURITY.md) for the security policy.
