// <copyright file="CoroutineScopeExtensions.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Funcky.Monads;

namespace Coro.NET;

/// <summary>
/// Extension methods for CoroutineScope.
/// </summary>
public static class CoroutineScopeExtensions
{
    /// <summary>
    /// Runs a coroutine with automatic disposal when the scope is disposed.
    /// </summary>
    /// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
    /// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
    /// <param name="scope">The scope running the coroutine.</param>
    /// <param name="body">The coroutine body to run.</param>
    /// <param name="resumeValue">The resume value passed to the body when it first starts.</param>
    /// <returns>The first value yielded by the coroutine, or an error if it completed without yielding.</returns>
    public static async Task<Result<TYield>> RunScopedAsync<TYield, TResume>(
        this CoroutineScope scope,
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? resumeValue = default)
        where TYield : notnull
        where TResume : notnull
    {
        // CreateAsync starts the body immediately and returns the first yield;
        // we return that yield directly (no extra ResumeAsync needed)
        var (_, result) = await Coroutine.CreateAsync<TYield, TResume>(body, resumeValue, scope.CancellationToken);
        return result;
    }

    /// <summary>
    /// Runs a coroutine with timeout within the scope's cancellation context.
    /// </summary>
    /// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
    /// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
    /// <param name="scope">The scope running the coroutine.</param>
    /// <param name="body">The coroutine body to run.</param>
    /// <param name="timeout">How long the first yield may take before timing out.</param>
    /// <param name="resumeValue">The resume value passed to the body when it first starts.</param>
    /// <returns>The first value yielded by the coroutine, or an error if it timed out, completed without yielding, or faulted.</returns>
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
            // we return that yield directly (no extra ResumeAsync needed).
            // Timeout is cooperative: the body observes cancellation at its yield
            // points, not mid-await, so a parked body is only cut short when it
            // next yields.
            var (_, result) = await Coroutine.CreateAsync<TYield, TResume>(body, resumeValue, timeoutCts.Token);
            return result;
        }
        catch (OperationCanceledException)
        {
            return Result<TYield>.Error(new OperationCanceledException($"Coroutine timed out after {timeout.TotalMilliseconds}ms."));
        }
        finally
        {
            timeoutCts.Dispose();
        }
    }
}
