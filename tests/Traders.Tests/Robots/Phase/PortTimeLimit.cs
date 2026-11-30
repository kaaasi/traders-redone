using System.Runtime.ExceptionServices;

namespace Traders.Tests.Robots;

/// <summary>
/// Abort guard of the test setup for ports whose loops end only under a condition (rejection loops, breadth-first searches;
/// routines/_vorlage.md, #312 R10F-1): the port runs on a background thread and the test fails with a clear message when it has
/// not returned within the limit, instead of hanging the whole run. A port that does not return keeps its thread until the test
/// process ends; the test is red either way.
/// </summary>
internal static class PortTimeLimit
{
    /// <summary>Default limit: far above every regular call (milliseconds), far below the hang guard of tools/pruefen.sh.</summary>
    public static readonly TimeSpan Default = TimeSpan.FromSeconds(60);

    /// <summary>Runs <paramref name="port"/>; fails naming <paramref name="what"/> if it does not return within the limit.</summary>
    public static void Run(Action port, string what, TimeSpan? limit = null) => Run(() =>
    {
        port();
        return 0;
    }, what, limit);

    /// <summary>As <see cref="Run(Action, string, TimeSpan?)"/> for a port with a result.</summary>
    public static T Run<T>(Func<T> port, string what, TimeSpan? limit = null)
    {
        var time = limit ?? Default;
        T result = default!;
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = port();
            }
            catch (Exception e)
            {
                error = ExceptionDispatchInfo.Capture(e);
            }
        }) { IsBackground = true, Name = what };
        thread.Start();
        if (!thread.Join(time))
            Assert.Fail($"{what}: the port did not return within {time.TotalSeconds:F0} s (loop without end, #312)");
        error?.Throw();
        return result;
    }
}
