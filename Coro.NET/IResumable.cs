namespace Coro.NET
{
    public interface IResumable<TYield, TResume>
    {
        TaskStatus? Status { get; }

        Task<(bool, TYield?)> ResumeAsync(TResume? value = default);
    }
}