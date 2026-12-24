using Coro.NET;
using System.Collections;

static IEnumerator ResumeCo(Coenumerator.Context context)
{
    var args = (Tuple<int, int, int>)context.Value;
    Console.WriteLine($"co {args.Item1} {args.Item2} {args.Item3}");
    yield return null;
}

var co = Coenumerator.Create(ResumeCo);

var status = co.Resume(Tuple.Create(1, 2, 3));
Console.WriteLine(status);
