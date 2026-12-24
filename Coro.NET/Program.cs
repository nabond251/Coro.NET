using Coro.NET;
using System.Collections;

static IEnumerator ResumeCo(Coenumerator<Tuple<int, int, int>>.Context context)
{
    Console.WriteLine($"co {context.Value.Item1} {context.Value.Item2} {context.Value.Item3}");
    yield return null;
}

var co = Coenumerator<Tuple<int, int, int>>.Create(ResumeCo);

var status = co.Resume(Tuple.Create(1, 2, 3));
Console.WriteLine(status);
