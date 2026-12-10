namespace AudioFool.Core.Tests;

/// <summary>
/// Measures what a piece of code allocates on the test's thread. The runtime itself
/// sometimes allocates there mid-measure (the JIT moving the code to optimised form),
/// so the code runs once to warm up, then is measured over several rounds and the
/// fewest bytes count: an allocation of the code's own shows in every round, the
/// runtime's in one or two.
/// </summary>
internal static class Allocations
{
    public static long Fewest(Action run, int rounds = 5)
    {
        run();

        var fewest = long.MaxValue;
        for (var round = 0; round < rounds; round++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            run();
            fewest = Math.Min(fewest, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        return fewest;
    }
}
