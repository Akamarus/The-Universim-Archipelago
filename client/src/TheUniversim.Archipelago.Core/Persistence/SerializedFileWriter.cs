using System.Collections.Concurrent;

namespace TheUniversim.Archipelago.Core.Persistence;

public sealed class SerializedFileWriter
{
    private readonly ConcurrentQueue<WriteRequest> _pending =
        new ConcurrentQueue<WriteRequest>();
    private readonly SemaphoreSlim _flushGate = new SemaphoreSlim(1, 1);

    public Task<bool> Enqueue(long epoch, string path, byte[] content)
    {
        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }

        var completion = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _pending.Enqueue(new WriteRequest(
            epoch,
            path,
            (byte[])content.Clone(),
            completion));
        return completion.Task;
    }

    public async Task<int> FlushAsync(
        long currentEpoch,
        CancellationToken cancellationToken)
    {
        await _flushGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            int written = 0;
            while (_pending.TryDequeue(out WriteRequest? request))
            {
                if (request.Epoch != currentEpoch)
                {
                    request.Completion.TrySetResult(false);
                    continue;
                }

                try
                {
                    string? directory = Path.GetDirectoryName(request.Path);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    using (var stream = new FileStream(
                        request.Path,
                        FileMode.Create,
                        FileAccess.Write,
                        FileShare.None,
                        4096,
                        useAsync: true))
                    {
                        await stream.WriteAsync(
                            request.Content,
                            0,
                            request.Content.Length,
                            cancellationToken).ConfigureAwait(false);
                    }

                    request.Completion.TrySetResult(true);
                    written++;
                }
                catch (OperationCanceledException)
                {
                    request.Completion.TrySetCanceled();
                    throw;
                }
                catch (Exception exception)
                {
                    request.Completion.TrySetException(exception);
                    throw;
                }
            }

            return written;
        }
        finally
        {
            _flushGate.Release();
        }
    }

    private sealed class WriteRequest
    {
        internal WriteRequest(
            long epoch,
            string path,
            byte[] content,
            TaskCompletionSource<bool> completion)
        {
            Epoch = epoch;
            Path = path;
            Content = content;
            Completion = completion;
        }

        internal long Epoch { get; }

        internal string Path { get; }

        internal byte[] Content { get; }

        internal TaskCompletionSource<bool> Completion { get; }
    }
}
