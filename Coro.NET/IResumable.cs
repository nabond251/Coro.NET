using Funcky.Monads;

namespace Coro.NET
{
    public interface IResumable<TYield, TResume>
        where TYield : notnull
    {
        TaskStatus Status { get; }

        /// <summary>
        /// Observes the coroutine body: completes when the body finishes, faults with
        /// the body's exception if it throws, or cancels if its cancellation token fires.
        /// </summary>
        Task CompletionTask { get; }

        Task<Result<TYield>> ResumeAsync(TResume? value = default);
    }
}