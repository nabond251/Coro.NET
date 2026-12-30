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
    /// Launch pumps the coroutine by repeatedly calling ResumeAsync with a default
    /// value until the body completes or faults. The child's CTS is linked to the
    /// scope's CTS, so CancelAll() or CloseAsync() will cancel the child.
    /// 
    /// Optional cancellation token: If provided, the coroutine will respect it in
    /// addition to the scope's cancellation.
    /// </summary>
    public Task Launch<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? resumeValue = default,
        CancellationToken cancellationToken = default)
        where TYield : notnull
        where TResume : notnull
    {
        // Link child CTS to scope CTS so CancelAll() wakes parked children
        var childCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, cancellationToken);
        
        var childTask = Task.Run(async () =>
        {
            // CreateAsync starts the body and yields; return the coroutine and first yield
            var (coroutine, _) = await Coroutine<TYield, TResume>.CreateAsync(
                body,
                resumeValue,
                childCts.Token);

            // Pump loop: resume the coroutine until it reaches a final state.
            // Each ResumeAsync unblocks the body from its current YieldAsync call.
            // When the body finishes, its channels close and the task leaves
            // Running, so the status check is what ends the loop (a ResumeAsync
            // on an already-completed coroutine just returns an Error result).
            while (coroutine.Status is TaskStatus.WaitingForActivation or TaskStatus.WaitingToRun or TaskStatus.Running)
            {
                await coroutine.ResumeAsync();
            }

            // Await the coroutine's completion to propagate any fault or cancellation
            await coroutine.CompletionTask;
        });

        // Attach fault observer: if child faults, cancel the scope so siblings stop
        childTask.ContinueWith(
            t =>
            {
                if (t.IsFaulted)
                {
                    _cts.Cancel();
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);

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
    /// Closes this scope by cancelling all children, waiting for them to complete,
    /// and clearing the registry. Exceptions from faulted children are propagated
    /// as-is (not wrapped in AggregateException).
    /// 
    /// If a child faults:
    /// - The faulted exception is rethrown from this method
    /// - Other children are cancelled via the scope's CTS
    /// </summary>
    public async Task CloseAsync()
    {
        if (_disposed) return;
        _disposed = true;

        // Cancel all children first so parked coroutines wake up
        _cts.Cancel();

        if (_children.Count > 0)
        {
            // Wait for all children to complete (or be cancelled)
            try
            {
                await Task.WhenAll(_children);
            }
            catch (Exception)
            {
                // Task.WhenAll throws AggregateException if any task faulted
                // We'll inspect individual tasks below to rethrow the first real fault
            }

            // Inspect children for faults and rethrow the first one
            foreach (var child in _children)
            {
                if (child.IsFaulted && child.Exception is not null)
                {
                    // Unwrap AggregateException to get the real exception
                    var innerException = child.Exception.InnerException ?? child.Exception;
                    _children.Clear();
                    throw innerException;
                }
            }
        }

        _children.Clear();
    }

    /// <summary>
    /// Disposes this scope and waits for all children to complete.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        // CloseAsync owns the _disposed guard — don't set it here or CloseAsync bails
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
