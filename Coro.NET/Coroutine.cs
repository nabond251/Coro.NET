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
    private Task task;
    private readonly Channel<TYield> yields;
    private readonly Channel<TResume?> resumes;
    private readonly Func<Coroutine<TYield, TResume>, TResume?, Task> body;

    public Coroutine(
        Channel<TYield> yields,
        Channel<TResume?> resumes,
        Func<Coroutine<TYield, TResume>, TResume?, Task> body,
        TResume? initialResumeValue = default)
    {
        this.yields = yields;
        this.resumes = resumes;
        this.body = body;
        this.task = body(this, initialResumeValue);
    }

    /// <summary>
    /// Gets the current status of the coroutine's underlying task.
    /// </summary>
    public TaskStatus Status => this.task.Status;

    /// <summary>
    /// Creates a coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// The body may yield multiple times and eventually completes without a final return value.
    /// </summary>
    public static IResumable<TYield, TResume> Create(
        Func<Coroutine<TYield, TResume>, TResume?, Task> body,
        TResume? initialResumeValue = default)
    {
        var yields = Channel.CreateBounded<TYield>(1);
        var resumes = Channel.CreateBounded<TResume?>(1);
        var co = new Coroutine<TYield, TResume>(
            yields,
            resumes,
            async (coroutine, args) =>
            {
                await body(coroutine, args);
                yields.Writer.TryComplete();
                resumes.Writer.TryComplete();
            },
            initialResumeValue);
        return co;
    }

    /// <summary>
    /// Creates a coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// </summary>
    public static IResumable<TYield, TResume> Create(
        Action<Coroutine<TYield, TResume>, TResume?> body,
        TResume? initialResumeValue = default)
    {
        var yields = Channel.CreateBounded<TYield>(1);
        var resumes = Channel.CreateBounded<TResume?>(1);
        var co = new Coroutine<TYield, TResume>(
            yields,
            resumes,
            async (coroutine, args) =>
            {
                body(coroutine, args);
                yields.Writer.TryComplete();
                resumes.Writer.TryComplete();
            },
            initialResumeValue);
        return co;
    }

    /// <summary>
    /// Creates a coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// The body yields a final value upon completion.
    /// </summary>
    public static IResumable<TYield, TResume> Create(
        Func<Coroutine<TYield, TResume>, TResume?, Task<TYield>> body,
        TResume? initialResumeValue = default)
    {
        var yields = Channel.CreateBounded<TYield>(1);
        var resumes = Channel.CreateBounded<TResume?>(1);
        var co = new Coroutine<TYield, TResume>(
            yields,
            resumes,
            async (coroutine, args) =>
            {
                var final = await body(coroutine, args);
                await yields.Writer.WriteAsync(final);
                yields.Writer.TryComplete();
                resumes.Writer.TryComplete();
            },
            initialResumeValue);
        return co;
    }

    /// <summary>
    /// Creates a coroutine that starts executing immediately when constructed.
    /// The body executes synchronously during construction, similar to how a Task starts.
    /// The body yields a final value upon completion.
    /// </summary>
    public static IResumable<TYield, TResume> Create(
        Func<Coroutine<TYield, TResume>, TResume?, TYield> body,
        TResume? initialResumeValue = default)
    {
        var yields = Channel.CreateBounded<TYield>(1);
        var resumes = Channel.CreateBounded<TResume?>(1);
        var co = new Coroutine<TYield, TResume>(
            yields,
            resumes,
            async (coroutine, args) =>
            {
                var final = body(coroutine, args);
                await yields.Writer.WriteAsync(final);
                yields.Writer.TryComplete();
                resumes.Writer.TryComplete();
            },
            initialResumeValue);
        return co;
    }

    /// <summary>
    /// Yields a value to the coroutine and waits for the next resume value.
    /// </summary>
    public async Task<TResume?> YieldAsync(TYield value)
    {
        await yields.Writer.WriteAsync(value);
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
