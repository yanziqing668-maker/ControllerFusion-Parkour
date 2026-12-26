using System;
using ControllerFusion.Samples;

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException(detail);
    Console.WriteLine("PASS  " + detail);
}

// Synthetic inputs exercise the same C# types as the scene. No Unity time or physics.
var run = new CircuitSession();
run.Restart(CircuitMode.Full, CircuitRules.Default, 0);
Check(!run.TryStart(0, 0.19f) && run.TryStart(1, 0.2f), "start at 0.20 m");
Check(run.TryFinish(13) && run.BestSeconds == 12, "full course record = 12 synthetic seconds");
run.Restart(CircuitMode.AirRelay, CircuitRules.Default, 14);
Check(run.BestSeconds == null && run.TryStart(15, 143.2f, 143f), "independent relay record and local origin");
Check(run.TryFail() && !run.TryFinish(16) && run.BestSeconds == null, "failed attempt cannot score");
run.Exit();
run.Restart(CircuitMode.Full, CircuitRules.Default, 17);
Check(run.BestSeconds == 12 && run.TryStart(18, 0.3f), "same rules retain the full course record");
var delayed = new CircuitRules(1.2f, 4, 6, 0.2f, 1);
run.Restart(CircuitMode.Full, delayed, 19);
Check(run.BestSeconds == null && !run.TryStart(20, 0.3f) && run.TryStart(21, 1.2f),
    "changed rules reset records and move the start line");
