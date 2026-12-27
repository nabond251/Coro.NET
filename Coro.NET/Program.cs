using Coro.NET;

var co = Coroutine.Create(async (yield) =>
{
    Console.WriteLine("hi");
});

Console.WriteLine(co);
Console.WriteLine(co.Status);

await co.ResumeAsync();
Console.WriteLine(co.Status);
