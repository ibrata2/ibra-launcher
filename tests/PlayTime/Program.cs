// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using AmericasLauncher.Services;

static long At(double seconds) => (long)Math.Round(seconds * Stopwatch.Frequency);
static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

var a = new PlayRun("Vodka", At(10));
var b = new PlayRun("Community", At(70));
Check(a.Count(At(70)) == 60, "First minute");
Check(a.Count(At(70)) == 0 && a.Count(At(50)) == 0, "Repeated or stale checkpoint");
Check(a.Count(At(130)) == 60, "A stale checkpoint must not be counted twice");
Check(a.Count(At(14530)) == 120 && a.Seconds == 240, "Four hours asleep");
Check(a.Count(At(14540)) == 10 && a.Seconds == 250, "Normal time resumes immediately");
Check(b.Count(At(111)) == 41 && b.Seconds == 41, "Independent runner totals");
var shortRun = new PlayRun("Darner", 0);
long saved = 0;
for (int i = 1; i <= 300; i++) saved += shortRun.Count(At(i * 0.2));
Check(saved == 60 && shortRun.Seconds == saved, "Frequent checkpoints preserve fractional seconds");
Console.WriteLine("Play time checks passed.");
