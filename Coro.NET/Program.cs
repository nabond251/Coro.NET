using Coro.NET;
using System.Collections;

static IEnumerator ResumeYieldCo(Coenumerator.Context context)
{
    yield return null;
    var (a, b) = (ValueTuple<int, int>)context.Value;
    Console.WriteLine($"co {a} {b}");
    yield return null;
}

var co = Coenumerator.Create(ResumeYieldCo);
var enumerator = co.GetEnumerator();

co.Resume(null!);
co.Resume((4, 5));
