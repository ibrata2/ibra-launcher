// SPDX-License-Identifier: GPL-2.0-only
using System.Net;
using System.Text.Json;
using System.Xml;
using AmericasLauncher.Services;

static void Check(bool ok, string description)
{
    if (!ok) throw new InvalidOperationException(description);
    Console.WriteLine("Passed " + description);
}

static string? Tag(string url) => GitHubReleasePages.TagFromReleaseUrl(new Uri(url));

// The address github.com/owner/repo/releases/latest redirects to.
Check(Tag("https://github.com/owner/repo/releases/tag/v0.7.0") == "v0.7.0", "tag from a release address");
Check(Tag("https://github.com/owner/repo/releases/tag/v0.7.0/") == "v0.7.0", "trailing slash is not part of the tag");
Check(Tag("https://github.com/owner/repo/releases/tag/engine/v1.2") == "engine/v1.2", "tag with a slash");
Check(Tag("https://github.com/owner/repo/releases/tag/v1.0%2Bbuild%201") == "v1.0+build 1", "escaped characters are decoded");
Check(Tag("https://github.com/owner/repo/releases") == null, "the release list (no release yet) is not a tag");
Check(Tag("https://github.com/owner/repo/releases/latest") == null, "the latest link itself is not a tag");
Check(Tag("https://github.com/owner/repo/releases/tag/") == null, "empty tag");
Check(GitHubReleasePages.TagFromReleaseUrl(null) == null, "no address");

// Which API requests the pages can answer.
static GitHubReleasePages.ApiRequest? Api(string url) => GitHubReleasePages.ParseApiRequest(new Uri(url));
Check(Api("https://api.github.com/repos/owner/repo/releases/latest") is { Repo: "owner/repo", Latest: true }, "newest release request");
Check(Api("https://api.github.com/repos/owner/re.po-1/releases?per_page=50") is { Repo: "owner/re.po-1", Latest: false, PerPage: 50 }, "release list request");
Check(Api("https://api.github.com/repos/owner/repo/releases") is { Latest: false, PerPage: 30 }, "release list without a page size");
Check(Api("https://api.github.com/repos/owner/repo/releases?per_page=30&page=2") == null, "a later page is not answered");
Check(Api("https://api.github.com/repos/owner/repo/releases/tags/v1") == null, "another releases address is not answered");
Check(Api("https://api.github.com/repos/owner/repo/contents/file") == null, "another API is not answered");
Check(Api("https://example.com/repos/owner/repo/releases/latest") == null, "another host is not answered");

// The release feed.
const string feed = """
    <?xml version="1.0" encoding="UTF-8"?>
    <feed xmlns="http://www.w3.org/2005/Atom" xmlns:media="http://search.yahoo.com/mrss/" xml:lang="en-US">
      <id>tag:github.com,2008:https://github.com/owner/repo/releases</id>
      <link type="text/html" rel="alternate" href="https://github.com/owner/repo/releases"/>
      <title>Release notes from repo</title>
      <updated>2026-12-12T20:19:28Z</updated>
      <entry>
        <id>tag:github.com,2008:Repository/1/v2.1-rc1</id>
        <updated>2026-12-12T20:19:28Z</updated>
        <link rel="alternate" type="text/html" href="https://github.com/owner/repo/releases/tag/v2.1-rc1"/>
        <title>v2.1 candidate &amp; notes</title>
      </entry>
      <entry>
        <id>tag:github.com,2008:Repository/1/v2.0</id>
        <updated>2026-12-01T10:00:00Z</updated>
        <link rel="alternate" type="text/html" href="https://github.com/owner/repo/releases/tag/v2.0"/>
        <title>v2.0</title>
      </entry>
      <entry>
        <id>tag:github.com,2008:Repository/1/v2.0</id>
        <link rel="alternate" type="text/html" href="https://github.com/owner/repo/releases/tag/v2.0"/>
        <title>listed twice</title>
      </entry>
      <entry>
        <id>no link</id>
        <title>an entry without a release address</title>
      </entry>
      <entry>
        <id>tag:github.com,2008:Repository/1/v1.9</id>
        <link rel="alternate" type="text/html" href="https://github.com/owner/repo/releases/tag/v1.9"/>
        <title>v1.9</title>
      </entry>
    </feed>
    """;
var entries = GitHubReleasePages.FeedEntries(feed);
Check(entries.Select(e => e.Tag).SequenceEqual(new[] { "v2.1-rc1", "v2.0", "v1.9" }), "feed tags, newest first, each once");
Check(entries[0] is { Title: "v2.1 candidate & notes", Updated: "2026-12-12T20:19:28Z" }, "feed title and date");
Check(GitHubReleasePages.FeedEntries("""<feed xmlns="http://www.w3.org/2005/Atom"/>""").Count == 0, "feed without releases");
try
{
    GitHubReleasePages.FeedEntries("<!DOCTYPE html><html><body>Sign in</body>");
    Check(false, "a page that is not a feed is refused");
}
catch (XmlException)
{
    Check(true, "a page that is not a feed is refused");
}

Check(GitHubReleasePages.IsPreRelease(entries, 0, "v2.0") && !GitHubReleasePages.IsPreRelease(entries, 1, "v2.0")
      && !GitHubReleasePages.IsPreRelease(entries, 2, "v2.0"), "only releases newer than Latest are pre-releases");
Check(Enumerable.Range(0, 3).All(i => GitHubReleasePages.IsPreRelease(entries, i, null)), "without a Latest release all are pre-releases");
Check(Enumerable.Range(0, 3).All(i => GitHubReleasePages.IsPreRelease(entries, i, "v0.1")), "a Latest too old for the feed: all are pre-releases");

// The asset list of a release page, as github.com serves it.
const string sumA = "4a3d0b87762f7e39db59097ab98cec8a656927a0d21a6d503f5110ce3c3193a8";
const string sumB = "CE0ABF26E39E8F995DEBCE429FE40A3AEBD2C2413CF762B18199D9A428B743D4";
static string Row(string href, string? sum) => $"""
    <li data-view-component="true" class="Box-row d-flex flex-column flex-md-row">
      <a href="{href}" rel="nofollow" data-turbo="false" class="wb-break-all"><span class="text-bold">file</span></a>
      {(sum == null ? "" : $"<span class=\"Truncate-text\">sha256:{sum}</span><clipboard-copy id=\"clipboard-button-sha256:{sum}\" value=\"sha256:{sum}\"></clipboard-copy>")}
      <span style="white-space: nowrap;">12.9 MB</span>
    </li>
    """;
static string AssetPage(string tag) => "<div class=\"Box Box--condensed\"><ul>"
    + Row($"/owner/repo/releases/download/{tag}/SHA256SUMS.txt", sumA)
    + Row($"/owner/repo/releases/download/{tag}/My%20Mod-win64.zip", sumB)
    + Row($"/owner/repo/releases/download/{tag}/plain.dll", null)
    + Row($"/owner/repo/releases/download/{tag}/plain.dll", null)
    + Row($"/other/repo/releases/download/{tag}/foreign.zip", sumA)
    + Row($"/owner/repo/archive/refs/tags/{tag}.zip", null)
    + "</ul></div>";
var assets = GitHubReleasePages.Assets(AssetPage("v2.0"), "owner/repo");
Check(assets.Select(a => a.Name).SequenceEqual(new[] { "SHA256SUMS.txt", "My Mod-win64.zip", "plain.dll" }),
    "uploaded files only: each once, no source archive, no other repository");
Check(assets[0].Url == "https://github.com/owner/repo/releases/download/v2.0/SHA256SUMS.txt", "download address");
Check(assets[0].Digest == "sha256:" + sumA && assets[1].Digest == "sha256:" + sumB.ToLowerInvariant() && assets[2].Digest == null,
    "SHA-256 of each file, when the page shows one");

// The whole way: the API refuses, the handler answers from the pages.
var reset = DateTimeOffset.UtcNow.AddMinutes(20).ToUnixTimeSeconds();
var asked = new List<string>();
HttpResponseMessage Limited()
{
    var resp = new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("{\"message\":\"API rate limit exceeded\"}") };
    resp.Headers.Add("X-RateLimit-Remaining", "0");
    resp.Headers.Add("X-RateLimit-Reset", reset.ToString());
    return resp;
}
HttpResponseMessage Redirect(string to)
{
    var resp = new HttpResponseMessage(HttpStatusCode.Found);
    resp.Headers.Location = new Uri(to, UriKind.RelativeOrAbsolute);
    return resp;
}
HttpResponseMessage Text(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };
HttpResponseMessage Sized(long size)
{
    var resp = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) };
    resp.Content.Headers.ContentLength = size;
    return resp;
}
HttpResponseMessage Respond(HttpRequestMessage request)
{
    var url = request.RequestUri!;
    asked.Add($"{request.Method} {url.Host}{url.AbsolutePath}");
    if (url.Host == "api.github.com")
        return url.AbsolutePath.StartsWith("/repos/owner/private") ? new HttpResponseMessage(HttpStatusCode.Forbidden) : Limited();
    if (url.Host == "release-assets.githubusercontent.com" && request.Method == HttpMethod.Head) return Sized(166);
    if (url.Host != "github.com") return new HttpResponseMessage(HttpStatusCode.NotFound);
    var head = request.Method == HttpMethod.Head;
    return url.AbsolutePath switch
    {
        "/owner/repo/releases/latest" when head => Redirect("https://github.com/owner/repo/releases/tag/v2.0"),
        "/owner/renamed/releases/latest" when head => Redirect("/owner/repo/releases/latest"),
        "/owner/empty/releases/latest" when head => Redirect("https://github.com/owner/empty/releases"),
        "/owner/nofeed/releases/latest" when head => Redirect("https://github.com/owner/nofeed/releases/tag/v1"),
        "/owner/repo/releases.atom" => Text(feed),
        "/owner/nofeed/releases.atom" => Text("<html>Too many requests</html>"),
        var p when p.StartsWith("/owner/repo/releases/expanded_assets/") => Text(AssetPage(Uri.UnescapeDataString(p[(p.LastIndexOf('/') + 1)..]))),
        var p when p.StartsWith("/owner/repo/releases/download/") && head => p.EndsWith("plain.dll")
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : Redirect("https://release-assets.githubusercontent.com/asset/1?sig=x"),
        _ => new HttpResponseMessage(HttpStatusCode.NotFound),
    };
}
using var http = new HttpClient(new GitHubRateLimitHandler(new FakeHandler(Respond)));

using (var doc = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/owner/repo/releases/latest")))
{
    var root = doc.RootElement;
    Check(root.GetProperty("tag_name").GetString() == "v2.0", "newest release: the tag the release page redirects to");
    Check(!root.GetProperty("draft").GetBoolean() && !root.GetProperty("prerelease").GetBoolean(), "newest release is neither draft nor pre-release");
    var files = root.GetProperty("assets").EnumerateArray().ToList();
    Check(files.Select(f => f.GetProperty("name").GetString()).SequenceEqual(new[] { "SHA256SUMS.txt", "My Mod-win64.zip", "plain.dll" }), "newest release: its files");
    Check(files[1].GetProperty("browser_download_url").GetString() == "https://github.com/owner/repo/releases/download/v2.0/My%20Mod-win64.zip", "file download address");
    Check(files[0].GetProperty("digest").GetString() == "sha256:" + sumA && files[0].GetProperty("state").GetString() == "uploaded", "file SHA-256 and state");
    Check(files[0].GetProperty("size").GetInt64() == 166, "file size, from the download itself");
    Check(!files[2].TryGetProperty("size", out _) && !files[2].TryGetProperty("digest", out _), "no size or SHA-256 is made up");
}
Check(asked.Count(a => a.StartsWith("GET api.github.com")) == 1, "the API is asked once, not again after it refused");

using (var doc = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/owner/repo/releases?per_page=30")))
{
    var list = doc.RootElement.EnumerateArray().ToList();
    Check(list.Select(r => r.GetProperty("tag_name").GetString()).SequenceEqual(new[] { "v2.1-rc1", "v2.0", "v1.9" }), "release list from the feed");
    Check(list.Select(r => r.GetProperty("prerelease").GetBoolean()).SequenceEqual(new[] { true, false, false }), "release list: pre-release before Latest");
    Check(list[0].GetProperty("name").GetString() == "v2.1 candidate & notes", "release title");
    Check(list.All(r => r.GetProperty("assets").GetArrayLength() == 3), "release list: files of every release");
    Check(list[2].GetProperty("assets")[0].GetProperty("browser_download_url").GetString() == "https://github.com/owner/repo/releases/download/v1.9/SHA256SUMS.txt",
        "release list: each release has its own files");
}
using (var doc = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/owner/repo/releases?per_page=2")))
    Check(doc.RootElement.GetArrayLength() == 2, "release list keeps to the page size asked for");
using (var resp = await http.GetAsync("https://api.github.com/repos/owner/empty/releases/latest"))
    Check(resp.StatusCode == HttpStatusCode.NotFound, "no release yet: 404, as the API answers");

async Task<string> LimitMessage(string url)
{
    try { await http.GetStringAsync(url); return ""; }
    catch (GitHubRateLimitException ex) { return ex.Message; }
}
var expected = $"GitHub's request limit for this network was reached (resets at {DateTimeOffset.FromUnixTimeSeconds(reset).ToLocalTime():HH:mm}). Please try again later.";
Check(await LimitMessage("https://api.github.com/repos/owner/gone/releases/latest") == expected, "pages give no answer: the limit and its reset time are reported");
Check(await LimitMessage("https://api.github.com/repos/owner/renamed/releases/latest") == expected, "a renamed repository is not answered under its old name");
Check(await LimitMessage("https://api.github.com/repos/owner/nofeed/releases?per_page=30") == expected, "feed cannot be read: the limit is reported");
Check(await LimitMessage("https://api.github.com/repos/owner/repo/contents/file") == expected, "another API request: the limit is reported");
using (var resp = await http.GetAsync("https://api.github.com/repos/owner/private/releases/latest"))
    Check(resp.StatusCode == HttpStatusCode.Forbidden, "a 403 that is not the request limit is passed on");

// A sender that follows redirects itself (the default HttpClientHandler) reports where it ended up.
var followed = await GitHubReleasePages.LatestTagAsync((request, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
{
    RequestMessage = new HttpRequestMessage(HttpMethod.Head, "https://github.com/owner/repo/releases/tag/v3.0"),
}), "owner/repo", default);
Check(followed is (true, "v3.0"), "tag from a redirect the sender followed");

// Asks github.com. Not part of the default run: `dotnet run --project tests/GitHubReleases -- --live owner/repo`.
if (args is ["--live", var repo])
{
    using var web = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
    foreach (var api in new[] { $"https://api.github.com/repos/{repo}/releases/latest", $"https://api.github.com/repos/{repo}/releases?per_page=4" })
    {
        var (json, none) = await GitHubReleasePages.ApiAnswerAsync(web.SendAsync, GitHubReleasePages.ParseApiRequest(new Uri(api))!, default);
        Console.WriteLine(none ? "(no release)" : json ?? "(no answer)");
    }
}

sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var resp = respond(request);
        resp.RequestMessage ??= request;
        return Task.FromResult(resp);
    }
}
