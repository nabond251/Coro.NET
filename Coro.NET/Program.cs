using Coro.NET;

var (co, yielded) = await Coroutine<(int, int), (object?, object?)>.CreateAsync(async (coroutine, args) =>
{
    return (6, 7);
});
Console.WriteLine(yielded);