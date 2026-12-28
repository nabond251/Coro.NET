using Funcky.Monads;

namespace Coro.NET
{
    public interface IResumable<TYield, TResume>
        where TYield : notnull
    {
        TaskStatus? Status { get; }

        Task<Result<TYield>> ResumeAsync(TResume? value = default);
    }
}