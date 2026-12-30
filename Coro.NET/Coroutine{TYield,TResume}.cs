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
    private readonly CancellationToken cancellationToken;

    /// <summary>
    /// Initializes a new instance of the <see cref="Coroutine{TYield, TResume}"/> class and starts the body immediately.
    /// </summary>
    /// <param name="yields">Channel carrying values yielded by the body.</param>
    /// <param name="resumes">Channel carrying resume values supplied by the driver.</param>
    /// <param name="body">The coroutine body to execute.</param>
    /// <param name="initialResumeValue">The resume value passed to the body when it first starts.</param>
    /// <param name="cancellationToken">Token that cancels the coroutine when signalled.</param>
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
    public async Task<TResume?> YieldAsync(TYield value)
    {
        await this.yields.Writer.WriteAsync(value, this.cancellationToken);
        _ = await this.resumes.Reader.WaitToReadAsync(this.cancellationToken);
        return await this.resumes.Reader.ReadAsync(this.cancellationToken);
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
