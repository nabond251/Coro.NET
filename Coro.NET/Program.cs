using Coro.NET;

var co = Coroutine.Create(async (coroutine, args) =>
{
    var (a, b) = ((int, int))(args ?? throw new ArgumentNullException(nameof(args)));
    await coroutine.YieldAsync((a + b, a - b));
});

Console.WriteLine(await co.ResumeAsync((20, 10)));
