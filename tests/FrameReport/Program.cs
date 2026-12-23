// SPDX-License-Identifier: GPL-3.0-only
using System.Globalization;
using System.Text;
using System.Text.Json;
using AmericasLauncher.Services;

// Only this test executable is launched by the capture checks. It emits no ETW events.
if (args.Length > 0)
{
    if (!OperatingSystem.IsWindows() || args[0] != "--session_name" || !args[1].StartsWith("AmericasLauncher-")) return 2;
    if (args.Contains("--terminate_existing_session"))
    {
        using var stop = EventWaitHandle.OpenExisting(args[1]);
        stop.Set();
        return 0;
    }
    var pid = args[Array.IndexOf(args, "--process_id") + 1];
    var seconds = args[Array.IndexOf(args, "--timed") + 1];
    if (seconds == "11")
    {
        using var wait = new EventWaitHandle(false, EventResetMode.ManualReset, args[1]);
        wait.WaitOne(10000);
        return 0;
    }
    if (seconds == "12") return 1;
    Console.WriteLine("ProcessID,SwapChainAddress,MsBetweenPresents");
    for (int i = 0; i < 500; i++) Console.WriteLine($"{pid},AAA,20");
    return 0;
}

static void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
    Console.WriteLine("PASS " + message);
}

static void Refuse(Action action)
{
    try { action(); }
    catch (InvalidDataException) { return; }
    throw new Exception("Accepted an invalid or ambiguous capture.");
}

const string header = "Application,ProcessID,SwapChainAddress,MsBetweenPresents\r\n";
static FrameReport Parse(string rows) => FrameReport.Read(new StringReader(header + rows));
CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pl-PL");
var simple = Parse("\"C:\\Users\\Somebody, Name\\game.exe\",42,0x11,0\r\napp,42,0x11,10.5\r\napp,42,0x11,29.5");
Check(simple.Intervals == 2 && simple.AverageFps == 50 && simple.Seconds == .04 &&
    simple.Low1Fps == null && simple.Low01Fps == null, "weighted rate, decimal point, quoting and short sample");
var varied = FrameReport.Read(new StringReader("MsBetweenPresents,ProcessID,SwapChainAddress,MsCPUWait\nNA,7,AA,40\n" +
    "20,7,AA,16\n30,7,aa,17\n400,7,BB,250\n10,7,AA,7"), 7);
Check(varied.AverageFps == 50 && varied.MedianMs == 20 && varied.MaxMs == 30 && varied.SwapChains == 2,
    "reordered columns, missing first interval and primary swap chain");
var samples = new StringBuilder();
foreach (var ms in new[] { 501, 500, 251, 250, 101, 100, 60, 50, 40, 30 }.Concat(Enumerable.Repeat(10, 990)))
    samples.AppendLine($"game,99,ABC,{ms}");
var report = Parse(samples.ToString());
Check(report.Intervals == 1000 && report.P95Ms == 10 && report.P99Ms == 10 && report.MaxMs == 501 &&
    report.Over100Ms == 5 && report.Over250Ms == 3 && report.Over500Ms == 1, "nearest ranks and strict hitch thresholds");
Check(report.Low01Fps == 1000.0 / 501 && Math.Abs(report.Low1Fps!.Value - 10000.0 / 1883) < 1e-8,
    "slowest 1 and 10 frame rates");
Check(report.PeakFrameTimes.Length == 200 && report.PeakFrameTimes[0] == 501 && report.PeakFrameTimes[^1] == 10,
    "chronological chart keeps spikes");
var export = FrameReport.Export(simple, report);
using var json = JsonDocument.Parse(export);
Check(!export.Contains("Somebody") && !export.Contains("game.exe") && !export.Contains("PeakFrameTimes") &&
    json.RootElement.GetProperty("A").GetProperty("Low1Fps").ValueKind == JsonValueKind.Null &&
    json.RootElement.GetProperty("B").GetProperty("Intervals").GetInt32() == 1000, "share only numerical results");
foreach (var bad in new[] { "0", "-1", "NA", "NaN", "Infinity", "10,5", "", "1e99", "1e-300", "\"9" })
    Refuse(() => Parse($"x,1,A,10\nx,1,A,{bad}\nx,1,A,22"));
Refuse(() => Parse("x,1,A,10\nx,1,A,11\nx,2,B,8"));
Refuse(() => Parse("x,1,A,10\nx,1,A,11\nx,1,B,20\nx,1,B,22"));
Refuse(() => FrameReport.Read(new StringReader(header + "x,1,A,20\nx,1,A,10"), 2));
Refuse(() => FrameReport.Read(new StringReader(header.Replace("MsBetweenPresents", "DisplayedTime") + "x,1,A,1\nx,1,A,2")));
Refuse(() => FrameReport.Read(new StringReader(header.Replace("Application", "ProcessID") + "1,1,A,1\n1,1,A,2")));
Refuse(() => Parse(""));
Refuse(() => Parse("x,1,A,10"));
Check(true, "invalid values, empty, malformed, missing or duplicate columns and mixed targets refused");
var dir = Directory.CreateTempSubdirectory("FrameReport-");
try
{
    var file = Path.Combine(dir.FullName, "local.csv");
    File.WriteAllText(file, header + samples, Encoding.UTF8);
    Check(FrameReport.ReadFile(file).Intervals == 1000, "UTF-8 BOM on Windows CSV");
    try { FrameReport.ReadFile(file, new CancellationToken(true)); throw new Exception("Cancellation ignored."); }
    catch (OperationCanceledException) { }
    using (var large = File.OpenWrite(file)) large.SetLength(128L * 1024 * 1024 + 1);
    Refuse(() => FrameReport.ReadFile(file));
    Check(true, "cancelled and oversized imports refused");
}
finally { dir.Delete(true); }

if (OperatingSystem.IsWindows())
{
    var tool = Environment.ProcessPath!;
    var target = FrameCapture.Find("Test game", tool).Single(p => p.Pid == Environment.ProcessId);
    var command = FrameCapture.Command(tool, target.Pid, 10, "test-session");
    Check(!command.UseShellExecute && command.CreateNoWindow &&
        command.ArgumentList.SequenceEqual(new[] { "--session_name", "test-session", "--process_id",
            target.Pid.ToString(), "--delay", "5", "--timed", "10", "--terminate_after_timed",
            "--terminate_on_proc_exit", "--no_track_input", "--no_console_stats", "--output_stdout", "--v1_metrics" }),
        "one PID, timed output to memory, no elevation or global stop");
    var stop = FrameCapture.Command(tool, target.Pid, 10, "specific-session", true);
    Check(stop.ArgumentList.SequenceEqual(new[] { "--session_name", "specific-session", "--terminate_existing_session" }),
        "cancel refers only to this session");
    Check(!FrameCapture.IsCurrent(target with { Started = target.Started.AddMinutes(-1) }), "reused process ID refused");
    var capture = await FrameCapture.RunAsync(tool, target, 10, default);
    Check(capture.Seconds == 10 && capture.Intervals == 500, "simulated capture and analysis");
    try { await FrameCapture.RunAsync(tool, target, 20, default); throw new Exception("Accepted a partial run."); }
    catch (InvalidDataException) { }
    try { await FrameCapture.RunAsync(tool, target, 12, default); throw new Exception("Ignored nonzero exit."); }
    catch (InvalidOperationException) { }
    using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
    var elapsed = System.Diagnostics.Stopwatch.StartNew();
    try { await FrameCapture.RunAsync(tool, target, 11, cancel.Token); throw new Exception("Ignored cancellation."); }
    catch (OperationCanceledException) { }
    Check(elapsed.Elapsed.TotalSeconds < 6 && FrameCapture.IsCurrent(target), "early exit, errors and cancellation keep target alive");
}
return 0;
