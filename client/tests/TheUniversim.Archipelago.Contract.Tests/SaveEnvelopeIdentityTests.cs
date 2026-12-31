using System.IO.Compression;
using System.Text;
using TheUniversim.Archipelago.Plugin.Persistence;

namespace TheUniversim.Archipelago.Contract.Tests;

public sealed class SaveEnvelopeIdentityTests
{
    [Fact]
    public void Metadata_round_trip_preserves_every_vanilla_entry_byte_for_byte()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            const string fileName = "synthetic.tu";
            string path = Path.Combine(directory, fileName);
            IReadOnlyDictionary<string, byte[]> vanilla = CreateSyntheticSave(path);
            Guid worldGuid = Guid.NewGuid();
            var store = new SaveEnvelopeIdentityStore();

            store.Write(directory, fileName, worldGuid);
            SaveIdentityLoadResult result = store.Load(directory, fileName);

            Assert.Equal(SaveIdentityLoadStatus.Loaded, result.Status);
            Assert.Equal(worldGuid, result.WorldGuid);
            using ZipArchive archive = ZipFile.OpenRead(path);
            foreach (KeyValuePair<string, byte[]> expected in vanilla)
            {
                ZipArchiveEntry entry = Assert.IsType<ZipArchiveEntry>(
                    archive.GetEntry(expected.Key));
                using Stream stream = entry.Open();
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                Assert.Equal(expected.Value, memory.ToArray());
            }

            Assert.Single(
                archive.Entries,
                entry => entry.FullName == SaveEnvelopeIdentityStore.EntryName);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Repeated_write_replaces_metadata_instead_of_adding_duplicate_entries()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            const string fileName = "synthetic.tu";
            string path = Path.Combine(directory, fileName);
            CreateSyntheticSave(path);
            var store = new SaveEnvelopeIdentityStore();
            store.Write(directory, fileName, Guid.NewGuid());
            Guid replacement = Guid.NewGuid();

            store.Write(directory, fileName, replacement);

            Assert.Equal(replacement, store.Load(directory, fileName).WorldGuid);
            using ZipArchive archive = ZipFile.OpenRead(path);
            Assert.Single(
                archive.Entries,
                entry => entry.FullName == SaveEnvelopeIdentityStore.EntryName);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Missing_and_corrupt_metadata_are_distinct_fail_closed_states()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            const string missingName = "missing.tu";
            const string corruptName = "corrupt.tu";
            CreateSyntheticSave(Path.Combine(directory, missingName));
            CreateSyntheticSave(
                Path.Combine(directory, corruptName),
                "not-json");
            var store = new SaveEnvelopeIdentityStore();

            SaveIdentityLoadResult missing = store.Load(directory, missingName);
            SaveIdentityLoadResult corrupt = store.Load(directory, corruptName);

            Assert.Equal(SaveIdentityLoadStatus.Missing, missing.Status);
            Assert.Null(missing.WorldGuid);
            Assert.Equal(SaveIdentityLoadStatus.Corrupt, corrupt.Status);
            Assert.Null(corrupt.WorldGuid);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static IReadOnlyDictionary<string, byte[]> CreateSyntheticSave(
        string path,
        string? metadata = null)
    {
        var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["version.json"] = Encoding.UTF8.GetBytes("{\"saveVersion\":341}"),
            ["summary.json"] = Encoding.UTF8.GetBytes("{\"name\":\"proof\"}"),
            ["global.dat"] = new byte[] { 0, 1, 2, 3, 255 },
            ["hash.json"] = Encoding.UTF8.GetBytes("{\"entryHashes\":{}}"),
        };
        using (ZipArchive archive = ZipFile.Open(
                   path,
                   ZipArchiveMode.Create,
                   Encoding.UTF8))
        {
            foreach (KeyValuePair<string, byte[]> pair in entries)
            {
                ZipArchiveEntry entry = archive.CreateEntry(pair.Key);
                using Stream stream = entry.Open();
                stream.Write(pair.Value, 0, pair.Value.Length);
            }

            if (metadata is not null)
            {
                ZipArchiveEntry entry = archive.CreateEntry(
                    SaveEnvelopeIdentityStore.EntryName);
                using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
                writer.Write(metadata);
            }
        }

        return entries;
    }

    private static string CreateTemporaryDirectory()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "the-universim-ap-envelope-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
