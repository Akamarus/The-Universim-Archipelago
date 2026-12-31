using System.Text;
using TheUniversim.Archipelago.Core.Persistence;

namespace TheUniversim.Archipelago.Plugin.Persistence;

public enum SidecarLoadStatus
{
    Loaded,
    RecoveredBackup,
    Missing,
    IdentityMismatch,
    Corrupt,
}

public sealed class SidecarLoadResult
{
    internal SidecarLoadResult(
        SidecarLoadStatus status,
        ClientSidecar? sidecar)
    {
        Status = status;
        Sidecar = sidecar;
    }

    public SidecarLoadStatus Status { get; }

    public ClientSidecar? Sidecar { get; }
}

public enum JournalLoadStatus
{
    Loaded,
    RecoveredBackup,
    Missing,
    IdentityMismatch,
    Corrupt,
}

public sealed class JournalLoadResult
{
    internal JournalLoadResult(
        JournalLoadStatus status,
        CheckJournal? journal)
    {
        Status = status;
        Journal = journal;
    }

    public JournalLoadStatus Status { get; }

    public CheckJournal? Journal { get; }
}

public sealed class SidecarStore
{
    public void Save(string path, ClientSidecar sidecar)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Sidecar path must not be empty.", nameof(path));
        }

        if (sidecar is null)
        {
            throw new ArgumentNullException(nameof(sidecar));
        }

        byte[] content = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
            .GetBytes(sidecar.Serialize());
        AtomicWrite(path, content);
    }

    public void SaveJournal(string path, CheckJournal journal)
    {
        if (journal is null)
        {
            throw new ArgumentNullException(nameof(journal));
        }

        byte[] content = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
            .GetBytes(journal.Serialize());
        AtomicWrite(path, content);
    }

    public JournalLoadResult LoadJournal(
        string path,
        WorldIdentity expectedIdentity)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Journal path must not be empty.", nameof(path));
        }

        if (expectedIdentity is null)
        {
            throw new ArgumentNullException(nameof(expectedIdentity));
        }

        string fullPath = Path.GetFullPath(path);
        JournalReadResult primary = TryReadJournal(fullPath, expectedIdentity);
        if (primary.Status == JournalReadStatus.Matched)
        {
            return new JournalLoadResult(JournalLoadStatus.Loaded, primary.Journal);
        }

        if (primary.Status == JournalReadStatus.IdentityMismatch)
        {
            return new JournalLoadResult(JournalLoadStatus.IdentityMismatch, null);
        }

        JournalReadResult backup = TryReadJournal(fullPath + ".bak", expectedIdentity);
        if (backup.Status == JournalReadStatus.Matched)
        {
            return new JournalLoadResult(
                JournalLoadStatus.RecoveredBackup,
                backup.Journal);
        }

        if (backup.Status == JournalReadStatus.IdentityMismatch)
        {
            return new JournalLoadResult(JournalLoadStatus.IdentityMismatch, null);
        }

        bool anyDocument = primary.Status != JournalReadStatus.Missing
            || backup.Status != JournalReadStatus.Missing;
        return new JournalLoadResult(
            anyDocument ? JournalLoadStatus.Corrupt : JournalLoadStatus.Missing,
            null);
    }

    private static void AtomicWrite(string path, byte[] content)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("State path must not be empty.", nameof(path));
        }

        string fullPath = Path.GetFullPath(path);
        string? directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException("State path has no parent directory.");
        }

        Directory.CreateDirectory(directory);
        string temporaryPath = fullPath + ".new";
        string backupPath = fullPath + ".bak";
        try
        {
            using (var stream = new FileStream(
                       temporaryPath,
                       FileMode.Create,
                       FileAccess.Write,
                       FileShare.None,
                       4096,
                       FileOptions.WriteThrough))
            {
                stream.Write(content, 0, content.Length);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(fullPath))
            {
                File.Replace(
                    temporaryPath,
                    fullPath,
                    backupPath,
                    ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(temporaryPath, fullPath);
            }
        }
        catch
        {
            TryDeleteTemporary(temporaryPath);
            throw;
        }
    }

    public SidecarLoadResult Load(string path, WorldIdentity expectedIdentity)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Sidecar path must not be empty.", nameof(path));
        }

        if (expectedIdentity is null)
        {
            throw new ArgumentNullException(nameof(expectedIdentity));
        }

        string fullPath = Path.GetFullPath(path);
        string backupPath = fullPath + ".bak";
        SidecarReadResult primary = TryRead(fullPath, expectedIdentity);
        if (primary.Status == SidecarReadStatus.Matched)
        {
            return new SidecarLoadResult(SidecarLoadStatus.Loaded, primary.Sidecar);
        }

        if (primary.Status == SidecarReadStatus.IdentityMismatch)
        {
            return new SidecarLoadResult(SidecarLoadStatus.IdentityMismatch, null);
        }

        SidecarReadResult backup = TryRead(backupPath, expectedIdentity);
        if (backup.Status == SidecarReadStatus.Matched)
        {
            return new SidecarLoadResult(
                SidecarLoadStatus.RecoveredBackup,
                backup.Sidecar);
        }

        if (backup.Status == SidecarReadStatus.IdentityMismatch)
        {
            return new SidecarLoadResult(SidecarLoadStatus.IdentityMismatch, null);
        }

        bool anyDocument = primary.Status != SidecarReadStatus.Missing
            || backup.Status != SidecarReadStatus.Missing;
        return new SidecarLoadResult(
            anyDocument ? SidecarLoadStatus.Corrupt : SidecarLoadStatus.Missing,
            null);
    }

    private static SidecarReadResult TryRead(
        string path,
        WorldIdentity expectedIdentity)
    {
        if (!File.Exists(path))
        {
            return new SidecarReadResult(SidecarReadStatus.Missing, null);
        }

        try
        {
            ClientSidecar sidecar = ClientSidecar.Deserialize(File.ReadAllText(path));
            return sidecar.Matches(expectedIdentity)
                ? new SidecarReadResult(SidecarReadStatus.Matched, sidecar)
                : new SidecarReadResult(SidecarReadStatus.IdentityMismatch, null);
        }
        catch (Exception exception) when (
            exception is InvalidDataException
            || exception is IOException
            || exception is UnauthorizedAccessException)
        {
            return new SidecarReadResult(SidecarReadStatus.Corrupt, null);
        }
    }

    private static JournalReadResult TryReadJournal(
        string path,
        WorldIdentity expectedIdentity)
    {
        if (!File.Exists(path))
        {
            return new JournalReadResult(JournalReadStatus.Missing, null);
        }

        try
        {
            CheckJournal journal = CheckJournal.Deserialize(File.ReadAllText(path));
            return journal.Identity.Equals(expectedIdentity)
                ? new JournalReadResult(JournalReadStatus.Matched, journal)
                : new JournalReadResult(JournalReadStatus.IdentityMismatch, null);
        }
        catch (Exception exception) when (
            exception is InvalidDataException
            || exception is IOException
            || exception is UnauthorizedAccessException)
        {
            return new JournalReadResult(JournalReadStatus.Corrupt, null);
        }
    }

    private static void TryDeleteTemporary(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (
            exception is IOException
            || exception is UnauthorizedAccessException)
        {
        }
    }

    private enum SidecarReadStatus
    {
        Matched,
        Missing,
        IdentityMismatch,
        Corrupt,
    }

    private sealed class SidecarReadResult
    {
        internal SidecarReadResult(
            SidecarReadStatus status,
            ClientSidecar? sidecar)
        {
            Status = status;
            Sidecar = sidecar;
        }

        internal SidecarReadStatus Status { get; }

        internal ClientSidecar? Sidecar { get; }
    }

    private enum JournalReadStatus
    {
        Matched,
        Missing,
        IdentityMismatch,
        Corrupt,
    }

    private sealed class JournalReadResult
    {
        internal JournalReadResult(
            JournalReadStatus status,
            CheckJournal? journal)
        {
            Status = status;
            Journal = journal;
        }

        internal JournalReadStatus Status { get; }

        internal CheckJournal? Journal { get; }
    }
}
