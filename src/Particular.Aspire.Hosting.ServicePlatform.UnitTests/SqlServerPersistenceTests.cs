namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using NUnit.Framework;
using TestResources;

// Azure SQL carries its authentication in the connection string, so the database resource is passed through as is.
public class SqlServerPersistenceTests
{
    [Test]
    public async Task Should_pass_through_the_Entra_ID_connection_string()
    {
        var builder = new DistributedApplicationBuilder([]);
        var database = builder.AddAzureSqlServer("sql").AddDatabase("servicecontrol");

        var connectionStrings = await GetDatabaseConnectionStrings(builder, database, CancellationToken.None).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(connectionStrings.Error, Is.SameAs(database.Resource));
            Assert.That(connectionStrings.Audit, Is.SameAs(database.Resource));
            Assert.That(database.Resource.Parent.ConnectionStringExpression.ValueExpression, Does.Contain("Authentication=\"Active Directory Default\""));
        }
    }

    [Test]
    public async Task Should_pass_through_the_password_connection_string_when_running_as_container()
    {
        var builder = new DistributedApplicationBuilder([]);
        var database = builder.AddAzureSqlServer("sql").RunAsContainer().AddDatabase("servicecontrol");

        var connectionStrings = await GetDatabaseConnectionStrings(builder, database, CancellationToken.None).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(connectionStrings.Error, Is.SameAs(database.Resource));
            Assert.That(connectionStrings.Audit, Is.SameAs(database.Resource));
            Assert.That(((IResourceWithConnectionString)database.Resource).GetConnectionProperties().Select(p => p.Key), Does.Contain("Password"));
            Assert.That(database.Resource.Parent.ConnectionStringExpression.ValueExpression, Does.Not.Contain("Active Directory Default"));
        }
    }

    static Task<DatabaseConnectionStrings> GetDatabaseConnectionStrings<TConnection>(DistributedApplicationBuilder builder, IResourceBuilder<TConnection> database, CancellationToken cancellationToken)
        where TConnection : IResourceWithConnectionString =>
        PersistenceEnvironment.GetDatabaseConnectionStrings(builder, database, platform => platform.WithPersistenceSqlServer(database, new MessageBodyStorageFileSystem()), cancellationToken);
}
