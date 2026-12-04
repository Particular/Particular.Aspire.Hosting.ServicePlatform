namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using System.Linq;
using global::Aspire.Hosting;
using NUnit.Framework;
using Persistence;
using TestResources;

// AddDefaultComponents has no default persistence: SQL Server and PostgreSQL also need message body storage, so the
// persistence is always an explicit choice
public class DefaultComponentsTests
{
    [Test]
    public void Should_throw_when_no_persistence_is_registered()
    {
        using var context = new TestPublishingContext();
        var platform = context.Builder.AddParticularPlatform("particular");

        var exception = Assert.Throws<InvalidOperationException>(() => platform.AddDefaultComponents());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception.Message, Does.Contain("No persistence is registered for platform 'particular'"));
            Assert.That(context.Builder.Resources.OfType<RavenDbPlatformPersistenceResource>(), Is.Empty);
        }
    }
}
