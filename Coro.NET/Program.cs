using Coro.NET;
using System.Collections;

static IEnumerator ResumeYieldCo(Coenumerator.Context context)
{
    var (a, b) = (ValueTuple<int, int>)context.Value;
    yield return (a + b, a - b);
}

var co = Coenumerator.Create(ResumeYieldCo);
var enumerator = co.GetEnumerator();

var status = co.Resume((20, 10));
var result = enumerator.Current;
Console.WriteLine($"{status} {result}");
