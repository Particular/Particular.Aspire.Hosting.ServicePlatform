namespace Particular.Aspire.Hosting.ServicePlatform.UnitTests;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using NUnit.Framework;
using Persistence;
using TestResources;

// The Persistence methods are renamed to Storage. The old names are obsolete with a warning in 1.x and must keep doing the
// same as the new ones until they're removed.
#pragma warning disable CS0618 // Verifies the obsolete API still works
public class ObsoletePersistenceApiTests
{
    [Test]
    public void AddPersistenceRavenDb_registers_RavenDB_storage()
    {
        using var context = new TestPublishingContext();
        var platform = context.Builder.AddParticularPlatform("particular");

        var ravenDb = platform.AddPersistenceRavenDb("particular-persistence");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ravenDb.Resource.Name, Is.EqualTo("particular-persistence"));
            Assert.That(StorageOf(platform.Resource), Is.SameAs(ravenDb.Resource));
        }
    }

    [Test]
    public void WithPersistenceRavenDb_registers_RavenDB_storage()
    {
        using var context = new TestPublishingContext();
        var ravenDb = context.Builder.AddDummyConnectionString("ravendb");

        var platform = context.Builder.AddParticularPlatform("particular")
            .WithPersistenceRavenDb(ravenDb);

        Assert.That(StorageOf(platform.Resource), Is.SameAs(ravenDb.Resource));
    }

    [Test]
    public void WithPersistence_sets_the_storage_of_the_instances()
    {
        using var context = new TestPublishingContext();
        var platform = context.Builder.AddParticularPlatform("particular").WithTransportLearning();
        var first = platform.AddStorageRavenDB("first");
        var second = platform.AddStorageRavenDB("second");

        var error = platform.AddServiceControlErrorInstance("error", first)
            .WithPersistence(second);
        var audit = platform.AddServiceControlAuditInstance("audit", error, first)
            .WithPersistence(second);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(StorageOf(error.Resource), Is.SameAs(second.Resource));
            Assert.That(StorageOf(audit.Resource), Is.SameAs(second.Resource));
        }
    }

    static IResource? StorageOf(IResource resource) =>
        resource.TryGetLastAnnotation<IPlatformPersistenceAnnotation>(out var storage) ? storage.Resource : null;
}
