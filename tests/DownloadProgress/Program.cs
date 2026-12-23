// SPDX-License-Identifier: GPL-2.0-only
using System.Net;
using AmericasLauncher.Services;

const long MB = 1024 * 1024;

// The text.
Equal(DownloadProgress.Describe(360 * MB, 800 * MB, 12 * MB), "45% (360 MB / 800 MB, 12 MB/s)", "size and speed");
Equal(DownloadProgress.Describe(0, 800 * MB, 0), "0% (0 B / 800 MB)", "no speed yet");
Equal(DownloadProgress.Describe(5 * MB, null, 2 * MB), "(5 MB, 2 MB/s)", "the server does not say the size");
Equal(DownloadProgress.Describe(5 * MB, 0, 0), "(5 MB)", "a size of 0 is no size");
Equal(DownloadProgress.Describe(900 * MB, 800 * MB, 0), "100% (900 MB / 800 MB)", "never more than 100%");

Equal(DownloadProgress.KeepLeftToRight("5% (1.5 MB)"), "\u200E5\u200E%\u200E\u200E \u200E\u200E(\u200E1.5\u200E \u200EMB\u200E)\u200E",
    "marks around spaces and signs, not inside numbers");

// At most one text each half second, with the speed of the time between them.
var now = TimeSpan.Zero;
var shown = new List<string>();
var progress = new DownloadProgress(shown.Add, () => now);
progress.Report(0, 100 * MB);
now = TimeSpan.FromMilliseconds(100);
progress.Report(1 * MB, 100 * MB);
Equal(shown.Count.ToString(), "1", "nothing is shown again too soon");
now = TimeSpan.FromSeconds(1);
progress.Report(10 * MB, 100 * MB);
Equal(shown[^1], "10% (10 MB / 100 MB, 10 MB/s)", "the first speed");
now = TimeSpan.FromSeconds(2);
progress.Report(30 * MB, 100 * MB);
Equal(shown[^1], "30% (30 MB / 100 MB, 13 MB/s)", "the speed is smoothed");

// With the real download: the file is complete, the progress reaches the end and no .part file is left.
var temp = Directory.CreateTempSubdirectory("al-progress-").FullName;
try
{
    var data = new byte[3 * MB + 7];
    new Random(1).NextBytes(data);
    var file = Path.Combine(temp, "larp.zip");
    long last = 0;
    long? size = null;
    using var http = new HttpClient(new Answer(HttpStatusCode.OK, data));
    await ReleaseDownload.DownloadAsync(http, "http://test.invalid/larp.zip", file, (read, total) => { last = read; size = total; });
    if (!File.ReadAllBytes(file).AsSpan().SequenceEqual(data)) throw new Exception("FAILED: the file differs");
    Equal($"{last} of {size}", $"{data.Length} of {data.Length}", "the last progress is the whole file");

    File.Delete(file);
    using var missing = new HttpClient(new Answer(HttpStatusCode.NotFound, []));
    try
    {
        await ReleaseDownload.DownloadAsync(missing, "http://test.invalid/larp.zip", file, (_, _) => { });
        throw new Exception("FAILED: expected the missing file to stop the download");
    }
    catch (HttpRequestException) { }
    Equal(Directory.GetFileSystemEntries(temp).Length.ToString(), "0", "a failed download leaves no file");
}
finally { Directory.Delete(temp, recursive: true); }
Console.WriteLine("Download progress checks passed.");

static void Equal(string actual, string expected, string what)
{
    if (actual != expected) throw new Exception($"FAILED: {what}: \"{actual}\" instead of \"{expected}\"");
}

sealed class Answer(HttpStatusCode status, byte[] data) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
        Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(data) });
}
