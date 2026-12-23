// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AmericasLauncher.Services;

internal static partial class LogExport
{
    // Imported reports and runner output may contain other Windows profiles too.
    [GeneratedRegex(@"[a-z]:[\\/]+Users[\\/]+[^\\/\r\n""<>]+([\\/]+|$|[""<>])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline | RegexOptions.NonBacktracking)]
    private static partial Regex OtherProfiles();

    [GeneratedRegex(@"((?:https?|ssh|ftp)://)[^/?#\s""<>]+@", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex UrlUserInfo();

    [GeneratedRegex(@"((?:https?|ssh|ftp)://[^\s?#""<>]+)[?#][^\s""<>]*", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex UrlQuery();

    internal static string WithHeader(string log, string version, string runnerName)
    {
        if (string.IsNullOrWhiteSpace(log)) return "";
        return string.Join(Environment.NewLine,
            $"IBRA Launcher v{version}",
            $"Runner: {runnerName.ReplaceLineEndings(" ")}",
            "----------------------------------------",
            "", log);
    }

    internal static string Preview(string log, string gameFolder, string launcherFolder, string userFolder)
    {
        var paths = new[] { (gameFolder, "<game>"), (launcherFolder, "<launcher>"), (userFolder, "<user>") };
        foreach (var (path, label) in paths.Where(p => !string.IsNullOrWhiteSpace(p.Item1))
                     .OrderByDescending(p => p.Item1.Length))
        {
            var root = path.TrimEnd('\\', '/').Replace('/', '\\');
            if (root.Length < 3 || !Path.IsPathFullyQualified(root)) continue;
            log = log.Replace(root, label, StringComparison.OrdinalIgnoreCase)
                .Replace(root.Replace('\\', '/'), label, StringComparison.OrdinalIgnoreCase)
                .Replace(root.Replace("\\", "\\\\"), label, StringComparison.OrdinalIgnoreCase);
        }
        log = OtherProfiles().Replace(log, "<user>$1");
        log = UrlUserInfo().Replace(log, "$1");
        return UrlQuery().Replace(log, "$1");
    }

    internal static void Save(string path, string text)
    {
        if (!Path.GetExtension(path).Equals(".txt", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(output, new UTF8Encoding(false));
        writer.Write(text);
    }
}
