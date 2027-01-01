// <copyright file="Coroutine{TYield,TResume}.cs" company="Soli Deo Gloria Apps">
// Copyright (c) Soli Deo Gloria Apps. All rights reserved.
// </copyright>

using Funcky.Monads;
using System.Threading.Channels;

namespace Coro.NET;

/// <summary>
/// Represents an async coroutine that starts executing immediately upon construction.
/// Similar to how a Task starts when it's created, the body executes synchronously during construction.
/// </summary>
/// <typeparam name="TYield">The type of values yielded by the coroutine.</typeparam>
/// <typeparam name="TResume">The type of values resumed into the coroutine.</typeparam>
public class Coroutine<TYield, TResume> :
    IYielder<TYield, TResume>, IResumable<TYield, TResume>, IAsyncDisposable
    where TYield : notnull
    where TResume : notnull
{
    private readonly Channel<TYield> yields;
    private readonly Channel<TResume?> resumes;
    private readonly CoroutineYielder<TYield, TResume> yielder;

    /// <summary>
    /// Initializes a new instance of the <see cref="Coroutine{TYield, TResume}"/> class.
    /// Assign-only: the body invocation task arrives pre-built from the factory,
    /// which owns body execution and channel creation.
    /// </summary>
    /// <param name="yields">Channel carrying values yielded by the body.</param>
    /// <param name="resumes">Channel carrying resume values supplied by the driver.</param>
    /// <param name="yielder">The yielder the body sees in place of this coroutine.</param>
    /// <param name="completionTask">The body invocation task, already started.</param>
    internal Coroutine(
        Channel<TYield> yields,
        Channel<TResume?> resumes,
        CoroutineYielder<TYield, TResume> yielder,
        Task completionTask)
    {
        this.yields = yields;
        this.resumes = resumes;
        this.yielder = yielder;
        this.CompletionTask = completionTask;
    }

    /// <summary>
    /// Gets the current status of the coroutine's underlying task.
    /// </summary>
    public TaskStatus Status => this.CompletionTask.Status;

    /// <summary>
    /// Gets the task that observes the coroutine body: completes when the body
    /// finishes, faults with the body's exception if it throws, or cancels if the
    /// cancellation token fires.
    /// </summary>
    public Task CompletionTask { get; }

    /// <summary>
    /// Yields a value to the coroutine and waits for the next resume value.
    /// </summary>
    /// <param name="value">The value to yield to the driver.</param>
    /// <returns>The next resume value supplied by the driver.</returns>
    public Task<TResume?> YieldAsync(TYield value)
    {
        return this.yielder.YieldAsync(value);
    }

    /// <summary>
    /// Resumes the coroutine with a value and waits for the next yielded value.
    /// </summary>
    /// <param name="value">The resume value passed into the coroutine body.</param>
    /// <returns>The next yielded value, or an error if the coroutine completed.</returns>
    public async Task<Result<TYield>> ResumeAsync(TResume? value = default)
    {
        Result<TYield> result;

        try
        {
            // Driver-side I/O: explicit None per CA2016. Cancellation flows into the
            // coroutine's contract (CompletionTask, Result) — ResumeAsync must return
            // a Result, never throw, so the coroutine's token is deliberately unused.
            await this.resumes.Writer.WriteAsync(value, CancellationToken.None);
            result = await this.yields.Reader.ReadAsync(CancellationToken.None);
        }
        catch (ChannelClosedException)
        {
            result = Result<TYield>.Error(new InvalidOperationException("Coroutine completed"));
        }

        return result;
    }

    /// <summary>
    /// Completes the coroutine: awaits the body if it is still running, then
    /// completes the yield and resume channels.
    /// </summary>
    /// <returns>A task that completes when the body has finished and the channels are completed.</returns>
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
            _ = await this.yields.Reader.WaitToReadAsync(CancellationToken.None);
        }
        catch
        {
            // WaitToReadAsync after Complete() cannot fault: the channel is empty
            // and completed, so it simply returns false. Catch is purely defensive.
        }

        try
        {
            _ = await this.resumes.Reader.WaitToReadAsync(CancellationToken.None);
        }
        catch
        {
            // Same as above: Complete() without an exception means WaitToReadAsync
            // returns false rather than throwing. Defensive only.
        }
    }
}
