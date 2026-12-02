namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using System;
using global::Aspire.Hosting;
using NUnit.Framework;
using TestResources;

public class PersistenceValidationTests
{
    [Test]
    public void Should_reject_adding_an_instance_with_a_persistence_the_platform_does_not_know()
    {
        using var context = new TestPublishingContext();
        var builder = context.Builder;
        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportAzureServiceBus(builder.AddDummyConnectionString("transport-connection"));

        var unknown = builder.AddDummyConnectionString("unknown-db");

        var exception = Assert.Throws<ArgumentException>(() => platform.AddServiceControlErrorInstance("error", unknown));

        Assert.That(exception.Message, Does.Contain("'unknown-db' isn't a persistence of platform 'particular'"));
        Assert.That(exception.ParamName, Is.EqualTo("persistence"));
    }

    [Test]
    public void Should_reject_switching_an_instance_to_a_persistence_the_platform_does_not_know()
    {
        using var context = new TestPublishingContext();
        var builder = context.Builder;
        var platform = builder
            .AddParticularPlatform("particular")
            .WithTransportAzureServiceBus(builder.AddDummyConnectionString("transport-connection"));

        var error = platform.AddServiceControlErrorInstance("error", platform.AddPersistenceRavenDb("ravendb"));
        var unknown = builder.AddDummyConnectionString("unknown-db");

        var exception = Assert.Throws<ArgumentException>(() => error.WithPersistence(unknown));

        Assert.That(exception.Message, Does.Contain("'unknown-db' isn't a persistence of platform 'particular'"));
        Assert.That(exception.ParamName, Is.EqualTo("persistence"));
    }
}
