using Coro.NET;
using System.Collections;

static IEnumerator ResumeCo(Coenumerator co)
{
    Console.WriteLine($"co {co.v1} {co.v2} {co.v3}");
    yield return null;
}

var co = Coenumerator.Create(ResumeCo);

var status = co.Resume(1, 2, 3);
Console.WriteLine(status);
