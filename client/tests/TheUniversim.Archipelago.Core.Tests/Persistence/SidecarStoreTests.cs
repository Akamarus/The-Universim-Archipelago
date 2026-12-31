using TheUniversim.Archipelago.Core.Persistence;
using TheUniversim.Archipelago.Plugin.Persistence;

namespace TheUniversim.Archipelago.Core.Tests.Persistence;

public sealed class SidecarStoreTests
{
    [Fact]
    public void Second_atomic_save_keeps_the_previous_document_as_backup()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            string path = Path.Combine(directory, "client.json");
            WorldIdentity identity = Identity();
            ClientSidecar first = Sidecar(identity, receivedItemIds: Array.Empty<long>());
            ClientSidecar second = Sidecar(identity, receivedItemIds: new[] { 35_272_001L });
            var store = new SidecarStore();

            store.Save(path, first);
            store.Save(path, second);

            Assert.Equal(second, ClientSidecar.Deserialize(File.ReadAllText(path)));
            Assert.Equal(first, ClientSidecar.Deserialize(File.ReadAllText(path + ".bak")));
            Assert.False(File.Exists(path + ".new"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Malformed_primary_recovers_matching_backup_without_overwriting_evidence()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            string path = Path.Combine(directory, "client.json");
            WorldIdentity identity = Identity();
            ClientSidecar backup = Sidecar(identity, receivedItemIds: Array.Empty<long>());
            File.WriteAllText(path, "{malformed");
            File.WriteAllText(path + ".bak", backup.Serialize());

            SidecarLoadResult result = new SidecarStore().Load(path, identity);

            Assert.Equal(SidecarLoadStatus.RecoveredBackup, result.Status);
            Assert.Equal(backup, result.Sidecar);
            Assert.Equal("{malformed", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Malformed_primary_and_backup_fail_closed_and_preserve_both_files()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            string path = Path.Combine(directory, "client.json");
            File.WriteAllText(path, "bad-primary");
            File.WriteAllText(path + ".bak", "bad-backup");

            SidecarLoadResult result = new SidecarStore().Load(path, Identity());

            Assert.Equal(SidecarLoadStatus.Corrupt, result.Status);
            Assert.Null(result.Sidecar);
            Assert.Equal("bad-primary", File.ReadAllText(path));
            Assert.Equal("bad-backup", File.ReadAllText(path + ".bak"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Identity_mismatch_never_falls_back_to_cache_from_another_world()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            string path = Path.Combine(directory, "client.json");
            WorldIdentity storedIdentity = Identity();
            new SidecarStore().Save(path, Sidecar(storedIdentity, Array.Empty<long>()));

            SidecarLoadResult result = new SidecarStore().Load(
                path,
                new WorldIdentity(Guid.NewGuid(), "seed", 1, 1));

            Assert.Equal(SidecarLoadStatus.IdentityMismatch, result.Status);
            Assert.Null(result.Sidecar);
            Assert.True(File.Exists(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Journal_backup_recovers_pending_checks_after_primary_corruption()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            string path = Path.Combine(directory, "journal.json");
            WorldIdentity identity = Identity();
            var first = new CheckJournal(identity, new[] { 35_273_001L });
            var second = new CheckJournal(identity, new[] { 35_273_001L, 35_273_002L });
            var store = new SidecarStore();
            store.SaveJournal(path, first);
            store.SaveJournal(path, second);
            File.WriteAllText(path, "corrupt-primary");

            JournalLoadResult result = store.LoadJournal(path, identity);

            Assert.Equal(JournalLoadStatus.RecoveredBackup, result.Status);
            Assert.Equal(new[] { 35_273_001L }, result.Journal?.PendingCheckIds);
            Assert.Equal("corrupt-primary", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Corrupt_journal_never_becomes_an_empty_journal()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            string path = Path.Combine(directory, "journal.json");
            File.WriteAllText(path, "corrupt-primary");
            File.WriteAllText(path + ".bak", "corrupt-backup");

            JournalLoadResult result = new SidecarStore().LoadJournal(path, Identity());

            Assert.Equal(JournalLoadStatus.Corrupt, result.Status);
            Assert.Null(result.Journal);
            Assert.Equal("corrupt-primary", File.ReadAllText(path));
            Assert.Equal("corrupt-backup", File.ReadAllText(path + ".bak"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static WorldIdentity Identity() =>
        new WorldIdentity(Guid.NewGuid(), "seed", 1, 1);

    private static ClientSidecar Sidecar(
        WorldIdentity identity,
        IReadOnlyCollection<long> receivedItemIds) =>
        new ClientSidecar(
            identity,
            "client-id",
            "localhost",
            38281,
            "Universim Prototype",
            receivedItemIds.Count,
            receivedItemIds,
            Array.Empty<long>(),
            "0.1.0",
            "catalog-sha",
            "game-sha");

    private static string CreateTemporaryDirectory()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "the-universim-ap-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
