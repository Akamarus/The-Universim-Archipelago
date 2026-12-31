using System.Collections.ObjectModel;
using System.Security.Cryptography;

namespace TheUniversim.Archipelago.Core.Compatibility;

public sealed class GameBuildFingerprint
{
    private GameBuildFingerprint(IDictionary<string, string> assemblySha256)
    {
        AssemblySha256 = new ReadOnlyDictionary<string, string>(assemblySha256);
    }

    public IReadOnlyDictionary<string, string> AssemblySha256 { get; }

    public static GameBuildFingerprint CaptureFromDirectory(
        string managedDirectory,
        IEnumerable<string> assemblyFiles)
    {
        if (managedDirectory is null)
        {
            throw new ArgumentNullException(nameof(managedDirectory));
        }

        if (assemblyFiles is null)
        {
            throw new ArgumentNullException(nameof(assemblyFiles));
        }

        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string assemblyFile in assemblyFiles)
        {
            string path = Path.Combine(managedDirectory, assemblyFile);
            using FileStream stream = File.OpenRead(path);
            using SHA256 sha256 = SHA256.Create();
            string hash = BitConverter.ToString(sha256.ComputeHash(stream))
                .Replace("-", string.Empty);
            hashes.Add(assemblyFile, hash);
        }

        return new GameBuildFingerprint(hashes);
    }
}
