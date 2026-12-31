using TheUniversim.Archipelago.Core.Threading;
using CoreWriter = TheUniversim.Archipelago.Core.Persistence.SerializedFileWriter;

namespace TheUniversim.Archipelago.Plugin.Persistence;

internal sealed class SerializedFileWriter
{
    private readonly CoreWriter _writer = new CoreWriter();

    internal Task<bool> Enqueue(
        WorldEpoch epoch,
        string path,
        byte[] content) =>
        _writer.Enqueue(epoch.Current, path, content);

    internal Task<int> FlushAsync(
        WorldEpoch epoch,
        CancellationToken cancellationToken) =>
        _writer.FlushAsync(
            epoch.IsActive ? epoch.Current : long.MinValue,
            cancellationToken);
}
