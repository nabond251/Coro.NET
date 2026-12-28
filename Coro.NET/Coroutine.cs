using Funcky.Monads;
using System.Threading.Channels;

namespace Coro.NET;

public class Coroutine<TYield, TResume>(
    Channel<TYield> yields,
    Channel<TResume?> resumes,
    Func<Coroutine<TYield, TResume>, TResume?, Task<TYield>> body) :
    IYielder<TYield, TResume>, IResumable<TYield, TResume>, IAsyncDisposable
    where TYield : notnull
    where TResume : notnull
{
    private Task? task;

    public TaskStatus? Status => this.task?.Status;

    public static IResumable<TYield, TResume> Create(
        Func<IYielder<TYield, TResume>, TResume?, Task> body)
    {
        var co = new Coroutine<TYield, TResume>(
            Channel.CreateBounded<TYield>(1),
            Channel.CreateBounded<TResume?>(1),
            async (coroutine, args) =>
            {
                await body(coroutine, args);
                return default!;
            });
        return co;
    }

    public static IResumable<TYield, TResume> Create(
        Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body)
    {
        var co = new Coroutine<TYield, TResume>(
            Channel.CreateBounded<TYield>(1),
            Channel.CreateBounded<TResume?>(1),
            body);
        return co;
    }

    public async Task<TResume?> YieldAsync(TYield value)
    {
        await yields.Writer.WriteAsync(value);
        return await resumes.Reader.ReadAsync();
    }

    public async Task<Result<TYield>> ResumeAsync(TResume? value = default)
    {
        Result<TYield> result;

        if (task is null)
        {
            task = Task.Run(async () =>
            {
                var final = await body(this, value);
                await yields.Writer.WriteAsync(final);
                yields.Writer.TryComplete();
                resumes.Writer.TryComplete();
            });

            try
            {
                result = await yields.Reader.ReadAsync();
            }
            catch (ChannelClosedException)
            {
                // The coroutine has finished executing.
                result = Result<TYield>.Error(new InvalidOperationException("Coroutine completed"));
            }
        }
        else
        {
            try
            {
                await resumes.Writer.WriteAsync(value);
                result = await yields.Reader.ReadAsync();
            }
            catch (ChannelClosedException)
            {
                // The coroutine has finished executing.
                result = Result<TYield>.Error(new InvalidOperationException("Coroutine completed"));
            }
        }

        return result;
    }

    public async ValueTask DisposeAsync()
    {
        if (task is not null)
        {
            if (!task.IsCompleted)
            {
                await task;
            }
            task = null;
        }

        yields.Writer.Complete();
        resumes.Writer.Complete();

        try { await yields.Reader.WaitToReadAsync(); } catch { }
        try { await resumes.Reader.WaitToReadAsync(); } catch { }
    }
}
