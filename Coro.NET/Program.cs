using Coro.NET;

static IEnumerator<object?> ResumeYieldCo(Coenumerator<object?, ValueTuple<int, int>>.Context context)
{
    yield return null;
    var (a, b) = context.Value;
    Console.WriteLine($"co {a} {b}");
    yield break;
}

var co = Coenumerator<object?, ValueTuple<int, int>>.Create(ResumeYieldCo);
var enumerator = co.GetEnumerator();

co.Resume();
co.Resume((4, 5));
