using Coro.NET;

var co = Coroutine.Create(async (yield) =>
{
    Console.WriteLine("hi");
});

await co.ResumeAsync();
