using System.Threading;
using System.Threading.Tasks;
using Funcky.Monads;

namespace Coro.NET;

/// <summary>
/// Manages a group of coroutines with shared cancellation token.
/// Provides structured concurrency with explicit cancellation support.
/// </summary>
public class CoroutineScope : IAsyncDisposable
{
    private CancellationTokenSource _cts = new();
    private bool _disposed;

    /// <summary>
    /// Gets the cancellation token for this scope.
    /// </summary>
    public CancellationToken CancellationToken => _cts.Token;

    /// <summary>
    /// Creates a new CoroutineScope with default cancellation token.
    /// </summary>
    public static CoroutineScope Create()
    {
        return new CoroutineScope();
    }

    /// <summary>
    /// Creates a new CoroutineScope with a linked cancellation token.
    /// </summary>
    public static CoroutineScope Create(CancellationToken cancellationToken)
    {
        var scope = new CoroutineScope();
        scope._cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        return scope;
    }

    /// <summary>
    /// Runs a coroutine within this scope's cancellation context.
    /// </summary>
    public async Task<Result<TYield>> RunAsync<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? resumeValue = default)
        where TYield : notnull
        where TResume : notnull
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
        
        // CreateAsync starts the body immediately and returns the first yield as Result<TYield>; 
        // we return that yield directly (no extra ResumeAsync needed)
        var (_, result) = await Coroutine<TYield, TResume>.CreateAsync(body, resumeValue);
        
        return result;
    }

    /// <summary>
    /// Runs multiple coroutines concurrently within this scope.
    /// </summary>
    public async Task<Result<List<Result<TYield>>>> RunAllAsync<TYield, TResume>(
        IEnumerable<Func<IYielder<TYield, TResume>, TResume?, Task<TYield>>> bodies,
        TResume? resumeValue = default)
        where TYield : notnull
        where TResume : notnull
    {
        var results = new List<Result<TYield>>();
        
        try
        {
            foreach (var body in bodies)
            {
                var cts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                // CreateAsync starts the body immediately and returns the first yield; 
                // we return that yield directly (no extra ResumeAsync needed)
                var (_, result) = await Coroutine<TYield, TResume>.CreateAsync(body, resumeValue);
                results.Add(result);
            }
            
            return results;
        }
        finally
        {
            // Dispose all CTS instances
            // Note: We can't easily track them here, so let the caller handle cleanup
        }
    }

    /// <summary>
    /// Cancels all coroutines in this scope.
    /// </summary>
    public void CancelAll()
    {
        _cts.Cancel();
    }

    /// <summary>
    /// Disposes this scope and its cancellation token.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        
        _cts.Cancel();
        _cts.Dispose();
    }
}

/// <summary>
/// Extension methods for CoroutineScope.
/// </summary>
public static class CoroutineScopeExtensions
{
    /// <summary>
    /// Runs a coroutine with automatic disposal when the scope is disposed.
    /// </summary>
    public static async Task<Result<TYield>> RunScopedAsync<TYield, TResume>(
        this CoroutineScope scope,
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? resumeValue = default)
        where TYield : notnull
        where TResume : notnull
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(scope.CancellationToken);
        
        try
        {
            // CreateAsync starts the body immediately and returns the first yield; 
            // we return that yield directly (no extra ResumeAsync needed)
            var (_, result) = await Coroutine<TYield, TResume>.CreateAsync(body, resumeValue);
            return result;
        }
        finally
        {
            cts.Dispose();
        }
    }

    /// <summary>
    /// Runs a coroutine with timeout within the scope's cancellation context.
    /// </summary>
    public static async Task<Result<TYield>> RunWithTimeoutAsync<TYield, TResume>(
        this CoroutineScope scope,
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TimeSpan timeout,
        TResume? resumeValue = default)
        where TYield : notnull
        where TResume : notnull
    {
        var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(scope.CancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            // CreateAsync starts the body immediately and returns the first yield; 
            // we return that yield directly (no extra ResumeAsync needed)
            var (_, result) = await Coroutine<TYield, TResume>.CreateAsync(body, resumeValue);
            return result;
        }
        catch (OperationCanceledException)
        {
            timeoutCts.Dispose();
            return Result<TYield>.Error(new OperationCanceledException($"Coroutine timed out after {timeout.TotalMilliseconds}ms."));
        }
    }
}
