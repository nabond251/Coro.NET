using Coro.NET;

var co = Coroutine<(int, int), object?>.Create(async (coroutine, args) =>
{
    return (6, 7);
});
Console.WriteLine(await co.ResumeAsync());