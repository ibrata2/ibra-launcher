// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;
using System.Net;
using System.Reflection.PortableExecutable;

static void Require(bool test, string message)
{
    if (!test) throw new Exception(message);
}

var temp = Directory.CreateTempSubdirectory("launcher-executable-");
try
{
    // An inert PE fixture with the test host's header and zeroed sections. Nothing is launched.
    var image = File.ReadAllBytes(Environment.ProcessPath!);
    using (var reader = new PEReader(new MemoryStream(image)))
    {
        var header = reader.PEHeaders.PEHeader!.SizeOfHeaders;
        Array.Clear(image, header, image.Length - header);
    }
    var target = Path.Combine(temp.FullName, "test.exe");
    var unrelated = target + ".part";
    File.WriteAllText(target, "previous");
    File.WriteAllText(unrelated, "unrelated");
    var response = new Response();
    using var client = new HttpClient(response);
    var saved = false;
    Task Install(byte[] bytes, long? length = null, Func<bool>? current = null, Action? save = null,
        Action<long, long?>? progress = null, CancellationToken token = default)
    {
        response.Body = new ByteArrayContent(bytes);
        if (length != null) response.Body.Headers.ContentLength = length;
        return RunnerExecutable.InstallAsync(client, "https://example.invalid/runner", target, current ?? (() => true),
            save ?? (() => saved = true), progress, token);
    }

    async Task Reject(Func<Task> attempt, string? expected = "previous")
    {
        try { await attempt(); throw new Exception("Should have rejected update"); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or OperationCanceledException) { }
        Require(!saved && (expected == null ? !File.Exists(target) : File.ReadAllText(target) == expected), "Changed installation");
        Require(File.ReadAllText(unrelated) == "unrelated" &&
            Directory.GetFiles(temp.FullName).All(file => file == target || file == unrelated), "Unexpected temporary file change");
    }

    await Reject(() => Install([]));
    await Reject(() => Install("<html>error</html>"u8.ToArray()));
    await Reject(() => Install(image[..1024]));
    await Reject(() => Install(image, image.Length + 1));
    await Reject(() => Install(image, image.Length - 1));
    await Reject(() => Install(image, current: () => false));
    var active = true;
    await Reject(() => Install(image, current: () => active, progress: (_, _) => active = false));
    using (var stop = new CancellationTokenSource())
        await Reject(() => Install(image, progress: (_, _) => stop.Cancel(), token: stop.Token));
    if (OperatingSystem.IsWindows())
    {
        using var locked = File.Open(target, FileMode.Open, FileAccess.Read, FileShare.Read);
        await Reject(() => Install(image));
    }
    await Reject(() => Install(image, save: () => throw new IOException("Settings are locked")));
    await Reject(() => Install(image, progress: (_, _) => File.WriteAllText(target, "changed during download")), "changed during download");
    File.Delete(target);
    await Reject(() => Install(image, save: () => throw new IOException("Settings are locked")), null);
    await Install(image);
    Require(saved && File.ReadAllBytes(target).SequenceEqual(image), "First install failed");
    saved = false;
    File.WriteAllText(target, "previous");
    await Install(image);
    Require(saved && File.ReadAllBytes(target).SequenceEqual(image) && File.ReadAllText(unrelated) == "unrelated" &&
        Directory.GetFiles(temp.FullName).Length == 2, "Retry failed or left temporary files");
    Console.WriteLine("Executable download, selection, cancellation, rollback, retry and unrelated files passed.");
}
finally { temp.Delete(recursive: true); }

sealed class Response : HttpMessageHandler
{
    public HttpContent Body { get; set; } = null!;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = Body });
}
