using Coro.NET;

var co = Coroutine.Create(async (coroutine, args) =>
{
    var (a, b, c) = ((int, int, int))(args ?? throw new ArgumentNullException(nameof(args)));
    Console.WriteLine($"co {a} {b} {c}");
});

await co.ResumeAsync((1, 2, 3));
