using Coro.NET;
using System.Collections;

static IEnumerator ResumeCo(Args<int, int, int> args)
{
    Console.WriteLine($"co {args.Item1} {args.Item2} {args.Item3}");
    yield return null;
}

var co = Coenumerator<int, int, int>.Create(ResumeCo);

var status = co.Resume(1, 2, 3);
Console.WriteLine(status);
