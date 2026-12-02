namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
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
            settings =>
            {
                settings.TokenAuthentication = PostgreSqlTokenAuthentication.AwsRdsIam;
                settings.TokenScope = "https://ossrdbms-aad.database.windows.net/.default";
            }));

        Assert.That(exception.Message, Does.Contain("only applies to PostgreSqlTokenAuthentication.AzureEntraId"));
    }

    [Test]
    public void Should_reject_an_empty_token_scope()
    {
        using var context = new TestPublishingContext();
        var builder = context.Builder;
        var platform = builder.AddParticularPlatform("particular");

        var exception = Assert.Throws<ArgumentException>(() => platform.WithPersistencePostgreSql(
            builder.AddDummyConnectionString("servicecontrol-db"),
            settings =>
            {
                settings.TokenAuthentication = PostgreSqlTokenAuthentication.AzureEntraId;
                settings.TokenScope = "";
            }));

        Assert.That(exception.Message, Does.Contain("TokenScope can't be empty"));
    }
}
