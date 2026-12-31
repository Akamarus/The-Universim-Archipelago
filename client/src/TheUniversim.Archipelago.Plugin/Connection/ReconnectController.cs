using TheUniversim.Archipelago.Core.Connection;

namespace TheUniversim.Archipelago.Plugin.Connection;

public sealed class ReconnectController : IDisposable
{
    private readonly object _sync = new object();
    private readonly IArchipelagoGateway _gateway;
    private readonly Func<TimeSpan, CancellationToken, Task> _delayAsync;
    private readonly Action<string> _warning;
    private CancellationTokenSource? _connectionLifetime;
    private ConnectionRequest? _desiredRequest;
    private PendingRetry? _pendingRetry;
    private Task? _retryWorker;
    private long _generation;
    private bool _disposed;

    public ReconnectController(
        IArchipelagoGateway gateway,
        Func<TimeSpan, CancellationToken, Task>? delayAsync = null,
        Action<string>? warning = null)
    {
        _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        _delayAsync = delayAsync ?? Task.Delay;
        _warning = warning ?? (_ => { });
        _gateway.StateChanged += OnStateChanged;
    }

    public async Task<LoginSnapshot> ConnectAsync(
        ConnectionRequest request,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        CancellationTokenSource lifetime =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationTokenSource? previous;
        lock (_sync)
        {
            previous = _connectionLifetime;
            _connectionLifetime = lifetime;
            _desiredRequest = request;
            _pendingRetry = null;
            _generation++;
        }

        CancelAndDispose(previous);
        try
        {
            return await _gateway.ConnectAsync(request, lifetime.Token)
                .ConfigureAwait(false);
        }
        catch
        {
            if (cancellationToken.IsCancellationRequested)
            {
                ClearLifetime(lifetime);
            }

            throw;
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        CancellationTokenSource? lifetime;
        lock (_sync)
        {
            lifetime = _connectionLifetime;
            _connectionLifetime = null;
            _desiredRequest = null;
            _pendingRetry = null;
            _generation++;
        }

        CancelAndDispose(lifetime);
        await _gateway.DisconnectAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        CancellationTokenSource? lifetime;
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _gateway.StateChanged -= OnStateChanged;
            lifetime = _connectionLifetime;
            _connectionLifetime = null;
            _desiredRequest = null;
            _pendingRetry = null;
            _generation++;
        }

        CancelAndDispose(lifetime);
    }

    private void OnStateChanged(ConnectionState state)
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            if (state.Phase != ConnectionPhase.WaitingToReconnect
                || state.Request is null
                || state.RetryDelay is null
                || _connectionLifetime is null
                || _connectionLifetime.IsCancellationRequested
                || !state.Request.Equals(_desiredRequest))
            {
                if (state.Phase != ConnectionPhase.Connecting)
                {
                    _pendingRetry = null;
                }

                return;
            }

            _pendingRetry = new PendingRetry(
                _generation,
                state.Request,
                state.RetryDelay.Value,
                _connectionLifetime.Token);
            if (_retryWorker is null || _retryWorker.IsCompleted)
            {
                _retryWorker = Task.Run(DrainRetriesAsync);
            }
        }
    }

    private async Task DrainRetriesAsync()
    {
        while (true)
        {
            PendingRetry? retry;
            lock (_sync)
            {
                retry = _pendingRetry;
                _pendingRetry = null;
                if (retry is null)
                {
                    _retryWorker = null;
                    return;
                }
            }

            try
            {
                await _delayAsync(retry.Delay, retry.CancellationToken)
                    .ConfigureAwait(false);
                lock (_sync)
                {
                    if (_disposed
                        || retry.Generation != _generation
                        || !retry.Request.Equals(_desiredRequest))
                    {
                        continue;
                    }
                }

                await _gateway.ConnectAsync(retry.Request, retry.CancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // A changed endpoint, manual disconnect, or shutdown owns cancellation.
            }
            catch (Exception exception)
            {
                _warning($"Archipelago reconnect attempt failed ({exception.GetType().Name}).");
            }
        }
    }

    private void ClearLifetime(CancellationTokenSource lifetime)
    {
        lock (_sync)
        {
            if (!ReferenceEquals(_connectionLifetime, lifetime))
            {
                return;
            }

            _connectionLifetime = null;
            _desiredRequest = null;
            _pendingRetry = null;
            _generation++;
        }

        lifetime.Dispose();
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(ReconnectController));
        }
    }

    private static void CancelAndDispose(CancellationTokenSource? source)
    {
        if (source is null)
        {
            return;
        }

        source.Cancel();
        source.Dispose();
    }

    private sealed class PendingRetry
    {
        public PendingRetry(
            long generation,
            ConnectionRequest request,
            TimeSpan delay,
            CancellationToken cancellationToken)
        {
            Generation = generation;
            Request = request;
            Delay = delay;
            CancellationToken = cancellationToken;
        }

        public long Generation { get; }

        public ConnectionRequest Request { get; }

        public TimeSpan Delay { get; }

        public CancellationToken CancellationToken { get; }
    }
}
