namespace Coro.NET
{
    public interface IYielder<TYield, TResume>
    {
        Task<TResume?> YieldAsync(TYield? value = default);
    }
}