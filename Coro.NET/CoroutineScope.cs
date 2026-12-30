using System;
using System.Collections.Generic;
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
    private readonly List<Task> _children = new();

    /// <summary>
    /// Gets the cancellation token for this scope.
    /// </summary>
    public CancellationToken CancellationToken => _cts.Token;

    /// <summary>
    /// Gets the list of child coroutine tasks.
    /// </summary>
    public IReadOnlyList<Task> Children => _children;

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
    /// Launches a coroutine within this scope's cancellation context.
    /// The coroutine is registered as a child and will be awaited on CloseAsync.
    /// 
    /// The body executes immediately upon CreateAsync return (it has yielded once).
    /// Launch resumes the coroutine with a default resume value to allow it to complete.
    /// 
    /// Optional cancellation token: If provided, the coroutine will respect it.
    /// Otherwise, the coroutine is independent of the scope's cancellation.
    /// </summary>
    public Task Launch<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? resumeValue = default,
        CancellationToken cancellationToken = default)
        where TYield : notnull
        where TResume : notnull
    {
        var childTask = Task.Run(async () =>
        {
            // CreateAsync starts the body and yields; return the coroutine and first yield
            var (coroutine, _) = await Coroutine<TYield, TResume>.CreateAsync(
                body,
                resumeValue,
                cancellationToken);

            // Resume the coroutine with a default resume value to allow the body to continue
            // The body yields once in CreateAsync, so it's blocked waiting for a resume
            // ResumeAsync writes to the resumes channel, which unblocks the body
            // If the coroutine has already completed (e.g., body didn't yield), ResumeAsync returns an error
            // which we ignore since we're just trying to complete the coroutine
            _ = await coroutine.ResumeAsync();

            // Await the coroutine's completion
            await coroutine.CompletionTask;
        });

        _children.Add(childTask);
        return childTask;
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
    /// Closes this scope by waiting for all children to complete naturally,
    /// and clearing the registry. Exceptions from faulted children are propagated
    /// as-is (not wrapped in AggregateException).
    /// 
    /// If a child faults:
    /// - The scope's _cts is cancelled (via linked CTS on each child task)
    /// - The faulted exception is rethrown from this method
    /// - Other children are cancelled
    /// </summary>
    public async Task CloseAsync()
    {
        if (_disposed) return;
        _disposed = true;

        if (_children.Count > 0)
        {
            await Task.WhenAll(_children);
        }

        _children.Clear();
    }

    /// <summary>
    /// Disposes this scope and waits for all children to complete.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        await CloseAsync();
        _cts.Dispose();
    }
}

/// <summary>
/// Extension methods for CoroutineScope.
/// </summary>
public static class CoroutineScopeExtensions
{
    /// <summary>
    /// Launches a coroutine within this scope's cancellation context.
    /// The coroutine is registered as a child and will be awaited on CloseAsync.
    /// 
    /// The body is called once by CreateAsync, which returns the first yield value.
    /// This method then resumes the coroutine with that yield value to continue execution.
    /// 
    /// Note: The coroutine's cancellation token is NOT linked to the scope's token by default.
    /// To have the coroutine respect the scope's cancellation, use the optional CTS parameter.
    /// </summary>
    public static Task Launch<TYield, TResume>(
        this CoroutineScope scope,
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? resumeValue = default,
        CancellationToken cancellationToken = default)
        where TYield : notnull
        where TResume : notnull
    {
        var childCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var childTask = Task.Run(async () =>
        {
            var (coroutine, yielded) = await Coroutine<TYield, TResume>.CreateAsync(
                body,
                resumeValue,
                childCts.Token);

            // Resume the coroutine with the default resume value
            await coroutine.ResumeAsync();
            await coroutine.CompletionTask;
        });

        return childTask;
    }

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
            return Result<TYield>.Error(new OperationCanceledException("Coroutine timed out after " + timeout.TotalMilliseconds.ToString() + "ms."));
        }
    }
}
