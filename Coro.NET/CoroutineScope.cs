// <copyright file="CoroutineScope.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

namespace Coro.NET;

/// <summary>
/// Manages a group of coroutines with shared cancellation token.
/// Provides structured concurrency with explicit cancellation support.
/// </summary>
public class CoroutineScope : IAsyncDisposable
{
    private readonly List<Task> children = [];
    private readonly CancellationTokenSource cts;
    private bool disposed;

    private CoroutineScope(CancellationTokenSource cts)
    {
        this.cts = cts;
    }

    /// <summary>
    /// Gets the cancellation token for this scope.
    /// </summary>
    public CancellationToken CancellationToken => this.cts.Token;

    /// <summary>
    /// Gets the list of child coroutine tasks.
    /// </summary>
    public IReadOnlyList<Task> Children => this.children;

    /// <summary>
    /// Creates a new CoroutineScope with default cancellation token.
    /// </summary>
    /// <returns>A new CoroutineScope with an independent cancellation source.</returns>
    public static CoroutineScope Create()
    {
        return new CoroutineScope(new CancellationTokenSource());
    }

    /// <summary>
    /// Creates a scope whose cancellation is linked to an external token.
    /// </summary>
    /// <param name="cancellationToken">Token linked into the scope's cancellation source.</param>
    /// <returns>A new CoroutineScope linked to the given token.</returns>
    public static CoroutineScope Create(CancellationToken cancellationToken)
    {
        return new CoroutineScope(CancellationTokenSource.CreateLinkedTokenSource(cancellationToken));
    }

    /// <summary>
    /// Launches a coroutine within this scope's cancellation context.
    /// The coroutine is registered as a child and will be joined on CloseAsync.
    ///
    /// The body executes immediately upon CreateAsync return (it has yielded once).
    /// Launch returns the coroutine handle and its first yielded value; the caller
    /// drives the handshake by calling ResumeAsync on the handle. The child's CTS
    /// is linked to the scope's CTS, so CancelAllAsync() or CloseAsync() will
    /// cancel the child.
    ///
    /// Launch never throws for a faulted body: it returns the handle with an error
    /// Result, and a fault observer cancels the scope so siblings stop.
    ///
    /// Optional cancellation token: If provided, the coroutine will respect it in
    /// addition to the scope's cancellation.
    /// </summary>
    /// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
    /// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
    /// <param name="body">The coroutine body to launch.</param>
    /// <param name="resumeValue">The resume value passed to the body when it first starts.</param>
    /// <param name="cancellationToken">Optional token cancelled alongside the scope's.</param>
    /// <returns>The coroutine handle and its first yielded value, or an error Result if the body faulted or completed without yielding.</returns>
    public async Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> Launch<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? resumeValue = default,
        CancellationToken cancellationToken = default)
        where TYield : notnull
        where TResume : notnull
    {
        // Link child CTS to scope CTS so CancelAllAsync() wakes parked children
        var childCts = CancellationTokenSource.CreateLinkedTokenSource(this.cts.Token, cancellationToken);

        // CreateAsync starts the body and returns at its first yield (or with an
        // error result if the body faulted or completed without yielding).
        var (coroutine, result) = await Coroutine.CreateAsync(body, resumeValue, childCts.Token);

        // Always-run continuation: cancel the scope if the child faulted so siblings
        // stop, and always dispose the linked child CTS (CompletionTask only completes
        // once the coroutine body has finished, so childCts.Token is no longer observed).
        _ = coroutine.CompletionTask.ContinueWith(
            t =>
            {
                if (t.IsFaulted)
                {
                    this.cts.Cancel();
                }

                childCts.Dispose();
            },
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);

        // CloseAsync joins this task; a faulted one is rethrown there.
        this.children.Add(coroutine.CompletionTask);
        return (coroutine, result);
    }

    /// <summary>
    /// Runs a coroutine within this scope's cancellation context.
    /// </summary>
    /// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
    /// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
    /// <param name="body">The coroutine body to run.</param>
    /// <param name="resumeValue">The resume value passed to the body when it first starts.</param>
    /// <returns>The first value yielded by the coroutine, or an error if it completed without yielding.</returns>
    public async Task<Result<TYield>> RunAsync<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? resumeValue = default)
        where TYield : notnull
        where TResume : notnull
    {
        // CreateAsync starts the body immediately and returns the first yield as Result<TYield>;
        // we return that yield directly (no extra ResumeAsync needed)
        var (_, result) = await Coroutine.CreateAsync(body, resumeValue, this.cts.Token);

        return result;
    }

    /// <summary>
    /// Runs multiple coroutines concurrently within this scope.
    /// </summary>
    /// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
    /// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
    /// <param name="bodies">The coroutine bodies to run.</param>
    /// <param name="resumeValue">The resume value passed to each body when it first starts.</param>
    /// <returns>A successful result containing one entry per body, in body order; each entry is that body's first yielded value or error.</returns>
    public async Task<Result<List<Result<TYield>>>> RunAllAsync<TYield, TResume>(
        IEnumerable<Func<IYielder<TYield, TResume>, TResume?, Task<TYield>>> bodies,
        TResume? resumeValue = default)
        where TYield : notnull
        where TResume : notnull
    {
        // Start every body immediately (ToList forces all CreateAsync calls to run
        // before the first await), so bodies execute concurrently within this scope.
        var starts = bodies
            .Select(body => Coroutine.CreateAsync(body, resumeValue, this.cts.Token))
            .ToList();

        // Await in body order; each CreateAsync resolves at that body's first yield.
        var results = new List<Result<TYield>>();
        foreach (var start in starts)
        {
            var (_, result) = await start;
            results.Add(result);
        }

        return new Ok<List<Result<TYield>>>(results);
    }

    /// <summary>
    /// Cancels all coroutines in this scope.
    /// </summary>
    /// <returns>A task that completes when cancellation has been signalled.</returns>
    public async Task CancelAllAsync()
    {
        await this.cts.CancelAsync();
    }

    /// <summary>
    /// Closes this scope by cancelling all children, waiting for them to complete,
    /// and clearing the registry. Exceptions from faulted children are propagated
    /// as-is (not wrapped in AggregateException).
    ///
    /// If a child faults:
    /// - The faulted exception is rethrown from this method
    /// - Other children are cancelled via the scope's CTS.
    /// </summary>
    /// <returns>A task that completes when all children have finished and the registry is cleared.</returns>
    public async Task CloseAsync()
    {
        if (this.disposed)
        {
            return;
        }

        this.disposed = true;

        // Cancel all children first so parked coroutines wake up
        await this.cts.CancelAsync();

        if (this.children.Count > 0)
        {
            // Wait for all children to complete (or be cancelled)
            try
            {
                await Task.WhenAll(this.children);
            }
            catch (Exception)
            {
                // Task.WhenAll throws AggregateException if any task faulted
                // We'll inspect individual tasks below to rethrow the first real fault
            }

            // Inspect children for faults and rethrow the first one
            foreach (var child in this.children)
            {
                if (child.IsFaulted && child.Exception is not null)
                {
                    // Unwrap AggregateException to get the real exception
                    var innerException = child.Exception.InnerException ?? child.Exception;
                    this.children.Clear();
                    throw innerException;
                }
            }
        }

        this.children.Clear();
    }

    /// <summary>
    /// Disposes this scope and waits for all children to complete.
    /// </summary>
    /// <returns>A task that completes when the scope is closed and its source disposed.</returns>
    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);

        // CloseAsync owns the disposed guard — don't set it here or CloseAsync bails
        await this.CloseAsync();
        this.cts.Dispose();
    }
}
