using Coro.NET;

var co = Coroutine.Create(async (coroutine, args) =>
{
    Console.WriteLine($"co {await coroutine.YieldAsync()}");
});
await co.ResumeAsync();
await co.ResumeAsync((4, 5));
