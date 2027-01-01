// <copyright file="Coroutine.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Funcky.Monads;
using System.Threading.Channels;

namespace Coro.NET;

/// <summary>
/// Represents an async coroutine that starts executing immediately upon construction.
/// Similar to how a Task starts when it's created, the body executes synchronously during construction.
/// </summary>
public static class Coroutine
{
    /// <summary>
    /// Creates an async coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// The body may yield multiple times and eventually completes without a final return value.
    /// </summary>
    /// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
    /// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
    /// <param name="body">The asynchronous coroutine body; it may yield multiple times and completes without a final value.</param>
    /// <param name="initialResumeValue">The resume value passed to the body when it first starts.</param>
    /// <param name="cancellationToken">Token that cancels the coroutine when signalled.</param>
    /// <returns>A task whose result is the started coroutine and the first value it yielded.</returns>
    public static Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> CreateAsync<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, Task> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
        where TYield : notnull
        where TResume : notnull
    {
        return StartAsync(body, null, null, initialResumeValue, cancellationToken);
    }

    /// <summary>
    /// Creates an async coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// </summary>
    /// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
    /// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
    /// <param name="body">The synchronous coroutine body; it may yield multiple times and completes without a final value.</param>
    /// <param name="initialResumeValue">The resume value passed to the body when it first starts.</param>
    /// <param name="cancellationToken">Token that cancels the coroutine when signalled.</param>
    /// <returns>A task whose result is the started coroutine and the first value it yielded.</returns>
    public static Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> CreateAsync<TYield, TResume>(
        Action<IYielder<TYield, TResume>, TResume?> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
        where TYield : notnull
        where TResume : notnull
    {
        return StartAsyncAction(body, initialResumeValue, cancellationToken);
    }

    /// <summary>
    /// Creates an async coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// The body yields a final value upon completion.
    /// </summary>
    /// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
    /// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
    /// <param name="body">The asynchronous coroutine body; it yields a final value upon completion.</param>
    /// <param name="initialResumeValue">The resume value passed to the body when it first starts.</param>
    /// <param name="cancellationToken">Token that cancels the coroutine when signalled.</param>
    /// <returns>A task whose result is the started coroutine and the first value it yielded.</returns>
    public static Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> CreateAsync<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
        where TYield : notnull
        where TResume : notnull
    {
        return StartAsync(null, body, null, initialResumeValue, cancellationToken);
    }

    /// <summary>
    /// Creates an async coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// The body yields a final value upon completion.
    /// </summary>
    /// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
    /// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
    /// <param name="body">The synchronous coroutine body; it yields a final value upon completion.</param>
    /// <param name="initialResumeValue">The resume value passed to the body when it first starts.</param>
    /// <param name="cancellationToken">Token that cancels the coroutine when signalled.</param>
    /// <returns>A task whose result is the started coroutine and the first value it yielded.</returns>
    public static Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> CreateAsync<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, TYield> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
        where TYield : notnull
        where TResume : notnull
    {
        return StartAsyncFunc(body, initialResumeValue, cancellationToken);
    }

    private static async Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> StartAsync<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, Task>? body,
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>>? bodyAsync,
        Func<IYielder<TYield, TResume>, TResume?, TYield>? bodySync,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    where TYield : notnull
    where TResume : notnull
    {
        var yields = Channel.CreateBounded<TYield>(1);
        var resumes = Channel.CreateBounded<TResume?>(1);
        var co = new Coroutine<TYield, TResume>(
            yields,
            resumes,
            async (coroutine, args) =>
            {
                try
                {
                    if (body != null)
                    {
                        await body(coroutine, args);
                    }
                    else if (bodyAsync != null)
                    {
                        var final = await bodyAsync(coroutine, args);
                        await yields.Writer.WriteAsync(final, cancellationToken);
                    }
                    else if (bodySync != null)
                    {
                        _ = bodySync(coroutine, args);
                    }
                }
                finally
                {
                    _ = yields.Writer.TryComplete();
                    _ = resumes.Writer.TryComplete();
                }
            },
            initialResumeValue,
            cancellationToken);

        try
        {
            // Cancellation is owned by the coroutine's linked token (passed to the
            // constructor above): when it fires, the channels complete and this read
            // surfaces the cancellation as Result.Error via CompletionTask — passing
            // the caller's token here would instead throw directly, bypassing that
            // contract. Explicit None per CA2016.
            var result = await yields.Reader.ReadAsync(CancellationToken.None);
            return (co, result);
        }
        catch (ChannelClosedException)
        {
            try
            {
                await co.CompletionTask;
            }
            catch (Exception ex)
            {
                return (co, Result<TYield>.Error(ex));
            }

            return (co, Result<TYield>.Error(new InvalidOperationException("Coroutine completed without yielding")));
        }
    }

    private static async Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> StartAsyncAction<TYield, TResume>(
        Action<IYielder<TYield, TResume>, TResume?> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    where TYield : notnull
    where TResume : notnull
    {
        var yields = Channel.CreateBounded<TYield>(1);
        var resumes = Channel.CreateBounded<TResume?>(1);
        var co = new Coroutine<TYield, TResume>(
            yields,
            resumes,
            (coroutine, args) =>
            {
                try
                {
                    body(coroutine, args);
                    return Task.CompletedTask;
                }
                catch (Exception ex)
                {
                    // A synchronous fault must land on CompletionTask (surfaced as
                    // Result.Error via the channel-closed path below), not escape the
                    // constructor and fault the CreateAsync task itself.
                    return Task.FromException(ex);
                }
                finally
                {
                    _ = yields.Writer.TryComplete();
                    _ = resumes.Writer.TryComplete();
                }
            },
            initialResumeValue,
            cancellationToken);

        try
        {
            // Cancellation is owned by the coroutine's linked token (passed to the
            // constructor above): when it fires, the channels complete and this read
            // surfaces the cancellation as Result.Error via CompletionTask — passing
            // the caller's token here would instead throw directly, bypassing that
            // contract. Explicit None per CA2016.
            var result = await yields.Reader.ReadAsync(CancellationToken.None);
            return (co, result);
        }
        catch (ChannelClosedException)
        {
            try
            {
                await co.CompletionTask;
            }
            catch (Exception ex)
            {
                return (co, Result<TYield>.Error(ex));
            }

            return (co, Result<TYield>.Error(new InvalidOperationException("Coroutine completed without yielding")));
        }
    }

    private static async Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> StartAsyncFunc<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, TYield> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    where TYield : notnull
    where TResume : notnull
    {
        var yields = Channel.CreateBounded<TYield>(1);
        var resumes = Channel.CreateBounded<TResume?>(1);
        var co = new Coroutine<TYield, TResume>(
            yields,
            resumes,
            async (coroutine, args) =>
            {
                try
                {
                    var final = body(coroutine, args);
                    await yields.Writer.WriteAsync(final, cancellationToken);
                }
                finally
                {
                    _ = yields.Writer.TryComplete();
                    _ = resumes.Writer.TryComplete();
                }
            },
            initialResumeValue,
            cancellationToken);

        try
        {
            // Cancellation is owned by the coroutine's linked token (passed to the
            // constructor above): when it fires, the channels complete and this read
            // surfaces the cancellation as Result.Error via CompletionTask — passing
            // the caller's token here would instead throw directly, bypassing that
            // contract. Explicit None per CA2016.
            var result = await yields.Reader.ReadAsync(CancellationToken.None);
            return (co, result);
        }
        catch (ChannelClosedException)
        {
            try
            {
                await co.CompletionTask;
            }
            catch (Exception ex)
            {
                return (co, Result<TYield>.Error(ex));
            }

            return (co, Result<TYield>.Error(new InvalidOperationException("Coroutine completed without yielding")));
        }
    }
}
