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
    private static async Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> StartAsync<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, Task> body,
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
                    if (body != null) await body(coroutine, args);
                    else if (bodyAsync != null) await bodyAsync(coroutine, args);
                    else if (bodySync != null) bodySync(coroutine, args);
                }
                finally
                {
                    yields.Writer.TryComplete();
                    resumes.Writer.TryComplete();
                }
            },
            initialResumeValue,
            cancellationToken);

        try
        {
            var result = await yields.Reader.ReadAsync();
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
            async (coroutine, args) =>
            {
                try
                {
                    body(coroutine, args);
                }
                finally
                {
                    yields.Writer.TryComplete();
                    resumes.Writer.TryComplete();
                }
            },
            initialResumeValue,
            cancellationToken);

        try
        {
            var result = await yields.Reader.ReadAsync();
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
                    await yields.Writer.WriteAsync(final);
                }
                finally
                {
                    yields.Writer.TryComplete();
                    resumes.Writer.TryComplete();
                }
            },
            initialResumeValue,
            cancellationToken);

        try
        {
            var result = await yields.Reader.ReadAsync();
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

    private Task task;
    private readonly Channel<TYield> yields;
    private readonly Channel<TResume?> resumes;
    private readonly Func<Coroutine<TYield, TResume>, TResume?, Task> body;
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
        this.body = body;
        this.cancellationToken = cancellationToken;
        this.task = body(this, initialResumeValue);
    }

    /// <summary>
    /// Gets the current status of the coroutine's underlying task.
    /// </summary>
    public TaskStatus Status => this.task.Status;

    /// <summary>
    /// Observes the coroutine body task: completes when the body finishes, faults with
    /// the body's exception if it throws, or cancels if the cancellation token fires.
    /// </summary>
    public Task CompletionTask => this.task;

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
        await yields.Writer.WriteAsync(value, cancellationToken);
        await resumes.Reader.WaitToReadAsync(cancellationToken);
        return await resumes.Reader.ReadAsync();
    }

    /// <summary>
    /// Resumes the coroutine with a value and waits for the next yielded value.
    /// </summary>
    public async Task<Result<TYield>> ResumeAsync(TResume? value = default)
    {
        Result<TYield> result;

        try
        {
            await resumes.Writer.WriteAsync(value);
            result = await yields.Reader.ReadAsync();
        }
        catch (ChannelClosedException)
        {
            result = Result<TYield>.Error(new InvalidOperationException("Coroutine completed"));
        }

        return result;
    }

    public async ValueTask DisposeAsync()
    {
        if (!this.task.IsCompleted)
        {
            await this.task;
        }

        yields.Writer.Complete();
        resumes.Writer.Complete();

        try { await yields.Reader.WaitToReadAsync(); } catch { }
        try { await resumes.Reader.WaitToReadAsync(); } catch { }
    }
}
