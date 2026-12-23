// SPDX-License-Identifier: GPL-2.0-only
using System.Diagnostics;
using AmericasLauncher.Services;

var failures = 0;
void Check(bool ok, string what)
{
    if (ok) return;
    failures++;
    Console.Error.WriteLine("FAILED: " + what);
}

using (var self = RunningProcess.Open(Environment.ProcessId))
{
    Check(self != null, "this process can be opened");
    Check(string.Equals(self?.Path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase), "its path is read");
    Check(self?.HasExited == false, "it has not exited");
}

// A child of our own to end: it waits on the network stack for half a minute and draws nothing.
using var child = Process.Start(new ProcessStartInfo("ping.exe", "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
using (var running = RunningProcess.Open(child.Id))
{
    Check(running != null, "a child can be opened");
    Check(running?.HasExited == false, "the child is running");
    Check(running?.Terminate() == true, "the child can be ended");
    Check(child.WaitForExit(5000), "the child ends");
    Check(running?.HasExited == true, "its end is seen through the held handle");
}

Check(RunningProcess.Open(int.MaxValue - 3) == null, "a process that does not exist is null");

if (failures > 0) return 1;
Console.WriteLine("RunningProcess: all checks passed");
return 0;
