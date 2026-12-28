using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Channels;

namespace Coro.NET;

public class Coroutine<TYield, TResume>(Func<Coroutine<TYield, TResume>, TResume?, Task<TYield>> body)
{
    private readonly Channel<TYield?> yields = Channel.CreateBounded<TYield?>(1);
    private readonly Channel<TResume?> resumes = Channel.CreateBounded<TResume?>(1);

    private Task? task;

    public TaskStatus? Status => this.task?.Status;

    public static Coroutine<TYield, TResume> Create(Func<Coroutine<TYield, TResume>, TResume?, Task<TYield>> body)
    {
        var co = new Coroutine<TYield, TResume>(body);
        return co;
    }

    public async Task<TResume?> YieldAsync(TYield? value = default)
    {
        await this.yields.Writer.WriteAsync(value);
        return await this.resumes.Reader.ReadAsync();
    }

    public async Task<(bool, TYield?)> ResumeAsync(TResume? value = default)
    {
        bool status;
        TYield? result;

        if (task is null)
        {
            task ??= Task.Run(async () =>
            {
                var final = await body(this, value);
                await this.yields.Writer.WriteAsync(final);
                yields.Writer.TryComplete();
                resumes.Writer.TryComplete();
            });

            try
            {
                result = await this.yields.Reader.ReadAsync();
                status = true;
            }
            catch (ChannelClosedException)
            {
                // The coroutine has finished executing.
                result = default;
                status = false;
            }
        }
        else
        {
            try
            {
                await this.resumes.Writer.WriteAsync(value);
                result = await this.yields.Reader.ReadAsync();
                status = true;
            }
            catch (ChannelClosedException)
            {
                // The coroutine has finished executing.
                result = default;
                status = false;
            }
        }

        return (status, result);
    }
}
