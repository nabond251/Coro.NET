using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Channels;

namespace Coro.NET;

public class Coroutine
{
    private readonly Channel<object?> yields = Channel.CreateBounded<object?>(1);
    private readonly Channel<object?> resumes = Channel.CreateBounded<object?>(1);

    private Task? task;

    public async Task<(bool, object?)> ResumeAsync(object? value = null)
    {
        task ??= Task.Run(async () =>
        {
            Console.WriteLine("hi");
            yields.Writer.TryComplete();
        });

        await this.resumes.Writer.WriteAsync(value);

        bool status;
        object? result;
        try
        {
            result = await this.yields.Reader.ReadAsync();
            status = true;
        }
        catch (ChannelClosedException)
        {
            // The coroutine has finished executing.
            result = null;
            status = false;
        }

        return (status, result);
    }
}
