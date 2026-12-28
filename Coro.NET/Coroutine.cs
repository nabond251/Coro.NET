using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Channels;

namespace Coro.NET;

public class Coroutine(Func<Coroutine, object?, Task<object?>> body)
{
    private readonly Channel<object?> yields = Channel.CreateBounded<object?>(1);
    private readonly Channel<object?> resumes = Channel.CreateBounded<object?>(1);

    private Task? task;

    public TaskStatus? Status => this.task?.Status;

    public static Coroutine Create(Func<Coroutine, object?, Task<object?>> body)
    {
        var co = new Coroutine(body);
        return co;
    }

    public async Task<object?> YieldAsync(object? value = null)
    {
        await this.yields.Writer.WriteAsync(value);
        return await this.resumes.Reader.ReadAsync();
    }

    public async Task<(bool, object?)> ResumeAsync(object? value = null)
    {
        bool status;
        object? result;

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
            catch (ChannelClosedException ex)
            {
                // The coroutine has finished executing.
                result = ex;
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
            catch (ChannelClosedException ex)
            {
                // The coroutine has finished executing.
                result = ex;
                status = false;
            }
        }

        return (status, result);
    }
}
