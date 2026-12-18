using System;
using System.Threading.Tasks;

namespace Flap.CSharp;

// The generated `Run`, `RunTask` and `Suspend` return the value of the work. These take work that returns nothing, which
// C# cannot pass as a `Func<T>`: without them a caller would have to return a dummy value.
public static partial class ConsoleDriver
{
    /// <summary>
    /// Run <paramref name="work"/> under a spinner that shows <paramref name="message"/>, and finish it with a success
    /// line, or a failure line if the work throws (the exception is rethrown). For work that returns nothing; see the
    /// generic <c>Run</c> for work that returns a value. C# twin of <c>Driver.run</c>.
    /// </summary>
    public static void Run(
        this global::Flap.Console.Terminal term, global::Flap.Console.Spinner spinner, string message, Action work) =>
        Run<int>(term, spinner, message, () =>
        {
            work();
            return 0;
        });

    /// <summary>
    /// Run <paramref name="work"/> under a spinner until the task completes. For work that returns nothing; see the
    /// generic <c>RunTask</c> for work that returns a value. C# twin of <c>Driver.runTask</c>.
    /// </summary>
    public static Task RunTask(
        this global::Flap.Console.Terminal term, global::Flap.Console.Spinner spinner, string message, Func<Task> work) =>
        RunTask<int>(term, spinner, message, async () =>
        {
            await work().ConfigureAwait(false);
            return 0;
        });

    /// <summary>
    /// Run <paramref name="work"/> with the progress display suspended, so it can write to the terminal itself. For work
    /// that returns nothing; see the generic <c>Suspend</c> for work that returns a value. C# twin of <c>Driver.suspend</c>.
    /// </summary>
    public static void Suspend(this global::Flap.Console.Driver.Group g, Action work) =>
        Suspend<int>(g, () =>
        {
            work();
            return 0;
        });
}
