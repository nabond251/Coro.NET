using Coro.NET;
using System.Collections;

static IEnumerator ResumeYieldCo(Coenumerator.Context context)
{
    yield return null;
    var (a, b) = (ValueTuple<int, int>)(context.Value ??
        throw new ArgumentException("Invalid arguments"));
    Console.WriteLine($"co {a} {b}");
    yield break;
}

var co = Coenumerator.Create(ResumeYieldCo);
var enumerator = co.GetEnumerator();

co.Resume();
co.Resume((4, 5));
