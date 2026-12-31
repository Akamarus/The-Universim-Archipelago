using System;
using System.IO;
using Game.Services.Saves;
using Newtonsoft.Json;

namespace TheUniversim.Archipelago.Plugin.Persistence;

public enum SaveIdentityLoadStatus
{
    Loaded,
    Missing,
    Corrupt,
}

public sealed class SaveIdentityLoadResult
{
    public SaveIdentityLoadResult(SaveIdentityLoadStatus status, Guid? worldGuid = null)
    {
        Status = status;
        WorldGuid = worldGuid;
    }

    public SaveIdentityLoadStatus Status { get; }

    public Guid? WorldGuid { get; }
}

public sealed class SaveEnvelopeIdentityStore
{
    public const string EntryName = "archipelago.json";

    public void Write(string directory, string fileName, Guid worldGuid)
    {
        ValidatePath(directory, fileName);

        if (worldGuid == Guid.Empty)
        {
            throw new ArgumentException("World identity cannot be empty.", nameof(worldGuid));
        }

        using var envelope = new SaveEnvelope(
            fileName,
            SaveEnvelope.Mode.WriteNewOrExisting,
            directory);

        envelope.SaveEntry(
            EntryName,
            new IdentityEntry(worldGuid),
            SaveEnvelope.EntryCompression.Fast,
            false,
            false);
    }

    public SaveIdentityLoadResult Load(string directory, string fileName)
    {
        ValidatePath(directory, fileName);

        try
        {
            using var envelope = new SaveEnvelope(
                fileName,
                SaveEnvelope.Mode.Read,
                directory);

            if (!envelope.HasEntry(EntryName))
            {
                return new SaveIdentityLoadResult(SaveIdentityLoadStatus.Missing);
            }

            var entry = new IdentityEntry();
            envelope.LoadEntry(EntryName, entry, string.Empty);

            return entry.WorldGuid == Guid.Empty
                ? new SaveIdentityLoadResult(SaveIdentityLoadStatus.Corrupt)
                : new SaveIdentityLoadResult(SaveIdentityLoadStatus.Loaded, entry.WorldGuid);
        }
        catch (Exception)
        {
            return new SaveIdentityLoadResult(SaveIdentityLoadStatus.Corrupt);
        }
    }

    private static void ValidatePath(string directory, string fileName)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Save directory is required.", nameof(directory));
        }

        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("Save file name is required.", nameof(fileName));
        }
    }

    private sealed class IdentityEntry : ISaveFileEntry
    {
        private const int CurrentSchemaVersion = 1;

        public IdentityEntry()
        {
        }

        public IdentityEntry(Guid worldGuid)
        {
            WorldGuid = worldGuid;
        }

        public Guid WorldGuid { get; private set; }

        public byte[] Serialize()
        {
            var document = new IdentityDocument
            {
                SchemaVersion = CurrentSchemaVersion,
                WorldGuid = WorldGuid,
            };

            return System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(document));
        }

        public Stream SerializeNonAlloc()
        {
            return new MemoryStream(Serialize(), writable: false);
        }

        public void Deserialize(byte[] data)
        {
            var document = JsonConvert.DeserializeObject<IdentityDocument>(
                System.Text.Encoding.UTF8.GetString(data));

            if (document is null ||
                document.SchemaVersion != CurrentSchemaVersion ||
                document.WorldGuid == Guid.Empty)
            {
                throw new InvalidDataException("The Archipelago save identity is invalid.");
            }

            WorldGuid = document.WorldGuid;
        }
    }

    private sealed class IdentityDocument
    {
        [JsonProperty("schema_version")]
        public int SchemaVersion { get; set; }

        [JsonProperty("world_guid")]
        public Guid WorldGuid { get; set; }
    }
}
