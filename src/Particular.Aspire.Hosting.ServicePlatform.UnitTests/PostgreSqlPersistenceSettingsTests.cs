namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using NUnit.Framework;
using Persistence;
using TestResources;

public class PostgreSqlPersistenceSettingsTests
{
    [Test]
    public void Should_reject_a_username_without_token_authentication()
    {
        using var context = new TestPublishingContext();
        var builder = context.Builder;
        var platform = builder.AddParticularPlatform("particular");

        var exception = Assert.Throws<ArgumentException>(() => platform.WithPersistencePostgreSql(
            builder.AddDummyConnectionString("servicecontrol-db"),
            new MessageBodyStorageFileSystem(),
            settings => settings.Username = ReferenceExpression.Create($"servicecontrol")));

        Assert.That(exception.Message, Does.Contain("only apply to token authentication"));
    }

    [Test]
    public void Should_reject_a_token_scope_for_AWS()
    {
        using var context = new TestPublishingContext();
        var builder = context.Builder;
        var platform = builder.AddParticularPlatform("particular");

        var exception = Assert.Throws<ArgumentException>(() => platform.WithPersistencePostgreSql(
            builder.AddDummyConnectionString("servicecontrol-db"),
            new MessageBodyStorageFileSystem(),
            settings =>
            {
                settings.TokenAuthentication = PostgreSqlTokenAuthentication.AwsRdsIam;
                settings.TokenScope = "https://ossrdbms-aad.database.windows.net/.default";
            }));

        Assert.That(exception.Message, Does.Contain("only applies to PostgreSqlTokenAuthentication.AzureEntraId"));
    }

    [Test]
    public async Task Should_skip_token_authentication_when_the_database_has_a_password()
    {
        var builder = new DistributedApplicationBuilder([]);
        var database = builder.AddAzurePostgresFlexibleServer("postgres").RunAsContainer().AddDatabase("servicecontrol");

        var connectionStrings = await GetDatabaseConnectionStrings(builder, database, CancellationToken.None).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(connectionStrings.Error, Is.SameAs(database.Resource));
            Assert.That(connectionStrings.Audit, Is.SameAs(database.Resource));
        }
    }

    [Test]
    public async Task Should_apply_token_authentication_when_the_database_has_no_password()
    {
        var builder = new DistributedApplicationBuilder([]);
        var database = builder.AddAzurePostgresFlexibleServer("postgres").AddDatabase("servicecontrol");

        var connectionStrings = await GetDatabaseConnectionStrings(builder, database, CancellationToken.None).ConfigureAwait(false);

        AssertTokenAuthentication(connectionStrings);
    }

    [Test]
    public async Task Should_apply_token_authentication_when_the_database_reports_no_connection_properties()
    {
        var builder = new DistributedApplicationBuilder([]);
        var database = builder.AddDummyConnectionString("servicecontrol-db");

        var connectionStrings = await GetDatabaseConnectionStrings(builder, database, CancellationToken.None).ConfigureAwait(false);

        AssertTokenAuthentication(connectionStrings);
    }

    static void AssertTokenAuthentication(DatabaseConnectionStrings connectionStrings)
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(connectionStrings.Error, Is.InstanceOf<ReferenceExpression>());
            Assert.That(connectionStrings.Audit, Is.InstanceOf<ReferenceExpression>());
            Assert.That((connectionStrings.Error as ReferenceExpression)?.ValueExpression, Does.Contain("Token Authentication=AzureEntraId"));
            Assert.That((connectionStrings.Audit as ReferenceExpression)?.ValueExpression, Does.Contain("Token Authentication=AzureEntraId"));
        }
    }

    static Task<DatabaseConnectionStrings> GetDatabaseConnectionStrings<TConnection>(DistributedApplicationBuilder builder, IResourceBuilder<TConnection> database, CancellationToken cancellationToken)
        where TConnection : IResourceWithConnectionString =>
        PersistenceEnvironment.GetDatabaseConnectionStrings(
            builder,
            database,
            platform => platform.WithPersistencePostgreSql(database, new MessageBodyStorageFileSystem(), settings => settings.TokenAuthentication = PostgreSqlTokenAuthentication.AzureEntraId),
            cancellationToken);
}
