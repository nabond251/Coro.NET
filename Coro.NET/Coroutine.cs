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
public class Coroutine<TYield, TResume> :
    IYielder<TYield, TResume>, IResumable<TYield, TResume>, IAsyncDisposable
    where TYield : notnull
    where TResume : notnull
{
    private static async Task<(IResumable<TY, TR> Coroutine, Result<TY> Yielded)> StartAsync<TY, TR>(
        Func<IYielder<TY, TR>, TR?, Task> body,
        Func<IYielder<TY, TR>, TR?, Task<TY>>? bodyAsync,
        Func<IYielder<TY, TR>, TR?, TY>? bodySync,
        TR? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    where TY : notnull
    where TR : notnull
    {
        var yields = Channel.CreateBounded<TY>(1);
        var resumes = Channel.CreateBounded<TR?>(1);
        var co = new Coroutine<TY, TR>(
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
                        _ = await bodyAsync(coroutine, args);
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
                return (co, Result<TY>.Error(ex));
            }

            return (co, Result<TY>.Error(new InvalidOperationException("Coroutine completed without yielding")));
        }
    }

    private static async Task<(IResumable<TY, TR> Coroutine, Result<TY> Yielded)> StartAsyncAction<TY, TR>(
        Action<IYielder<TY, TR>, TR?> body,
        TR? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    where TY : notnull
    where TR : notnull
    {
        var yields = Channel.CreateBounded<TY>(1);
        var resumes = Channel.CreateBounded<TR?>(1);
        var co = new Coroutine<TY, TR>(
            yields,
            resumes,
            (coroutine, args) =>
            {
                try
                {
                    body(coroutine, args);
                }
                finally
                {
                    _ = yields.Writer.TryComplete();
                    _ = resumes.Writer.TryComplete();
                }

                return Task.CompletedTask;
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
                return (co, Result<TY>.Error(ex));
            }

            return (co, Result<TY>.Error(new InvalidOperationException("Coroutine completed without yielding")));
        }
    }

    private static async Task<(IResumable<TY, TR> Coroutine, Result<TY> Yielded)> StartAsyncFunc<TY, TR>(
        Func<IYielder<TY, TR>, TR?, TY> body,
        TR? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    where TY : notnull
    where TR : notnull
    {
        var yields = Channel.CreateBounded<TY>(1);
        var resumes = Channel.CreateBounded<TR?>(1);
        var co = new Coroutine<TY, TR>(
            yields,
            resumes,
            async (coroutine, args) =>
            {
                try
                {
                    var final = body(coroutine, args);
                    await yields.Writer.WriteAsync(final);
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
                return (co, Result<TY>.Error(ex));
            }

            return (co, Result<TY>.Error(new InvalidOperationException("Coroutine completed without yielding")));
        }
    }

    private readonly Channel<TYield> yields;
    private readonly Channel<TResume?> resumes;
    private readonly CancellationToken cancellationToken;

    public Coroutine(
        Channel<TYield> yields,
        Channel<TResume?> resumes,
        Func<Coroutine<TYield, TResume>, TResume?, Task> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    {
        this.yields = yields;
        this.resumes = resumes;
        this.cancellationToken = cancellationToken;
        this.CompletionTask = body(this, initialResumeValue);
    }

    /// <summary>
    /// Gets the current status of the coroutine's underlying task.
    /// </summary>
    public TaskStatus Status => this.CompletionTask.Status;

    /// <summary>
    /// Observes the coroutine body task: completes when the body finishes, faults with
    /// the body's exception if it throws, or cancels if the cancellation token fires.
    /// </summary>
    public Task CompletionTask { get; }

    /// <summary>
    /// Creates an async coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// The body may yield multiple times and eventually completes without a final return value.
    /// </summary>
    public static Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> CreateAsync(
        Func<IYielder<TYield, TResume>, TResume?, Task> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    {
        return StartAsync(body, null, null, initialResumeValue, cancellationToken);
    }

    /// <summary>
    /// Creates an async coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// </summary>
    public static Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> CreateAsync(
        Action<IYielder<TYield, TResume>, TResume?> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    {
        return StartAsyncAction(body, initialResumeValue, cancellationToken);
    }

    /// <summary>
    /// Creates an async coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// The body yields a final value upon completion.
    /// </summary>
    public static Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> CreateAsync(
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    {
        return StartAsync(body, body, null, initialResumeValue, cancellationToken);
    }

    /// <summary>
    /// Creates an async coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// The body yields a final value upon completion.
    /// </summary>
    public static Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> CreateAsync(
        Func<IYielder<TYield, TResume>, TResume?, TYield> body,
        TResume? initialResumeValue = default,
        CancellationToken cancellationToken = default)
    {
        return StartAsyncFunc(body, initialResumeValue, cancellationToken);
    }

    /// <summary>
    /// Yields a value to the coroutine and waits for the next resume value.
    /// </summary>
    public async Task<TResume?> YieldAsync(TYield value)
    {
        await this.yields.Writer.WriteAsync(value, this.cancellationToken);
        _ = await this.resumes.Reader.WaitToReadAsync(this.cancellationToken);
        return await this.resumes.Reader.ReadAsync();
    }

    /// <summary>
    /// Resumes the coroutine with a value and waits for the next yielded value.
    /// </summary>
    public async Task<Result<TYield>> ResumeAsync(TResume? value = default)
    {
        Result<TYield> result;

        try
        {
            await this.resumes.Writer.WriteAsync(value);
            result = await this.yields.Reader.ReadAsync();
        }
        catch (ChannelClosedException)
        {
            result = Result<TYield>.Error(new InvalidOperationException("Coroutine completed"));
        }

        return result;
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);

        if (!this.CompletionTask.IsCompleted)
        {
            await this.CompletionTask;
        }

        this.yields.Writer.Complete();
        this.resumes.Writer.Complete();

        try
        {
            _ = await this.yields.Reader.WaitToReadAsync();
        }
        catch { }
        try
        {
            _ = await this.resumes.Reader.WaitToReadAsync();
        }
        catch { }
    }
}
