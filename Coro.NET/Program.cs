using Coro.NET;

var co = Coroutine.Create(async (coroutine) =>
{
    for (int i = 1; i <= 10; i++)
    {
        Console.WriteLine($"co {i}");
        await coroutine.YieldAsync(i);
    }
});

await co.ResumeAsync();
Console.WriteLine(co.Status);

await co.ResumeAsync();
await co.ResumeAsync();
await co.ResumeAsync();
await co.ResumeAsync();
await co.ResumeAsync();
await co.ResumeAsync();
await co.ResumeAsync();
await co.ResumeAsync();
await co.ResumeAsync();
await co.ResumeAsync();

Console.WriteLine(await co.ResumeAsync());