// SPDX-License-Identifier: GPL-3.0-only
using AmericasLauncher.Services;

static void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
    Console.WriteLine("PASS " + message);
}

const string user = @"C:\Users\Alex Sample";
const string launcher = user + @"\AppData\Local\AmericasLauncher";
const string game = user + @"\games\test";
string Preview(string text) => LogExport.Preview(text, game, launcher, user);

var report = Preview(LogExport.WithHeader("[ok] Up to date.", "3.4.5", "VIctory - Bogdy"));
Check(report == string.Join(Environment.NewLine, "Americas Launcher v3.4.5", "Runner: VIctory - Bogdy",
    "----------------------------------------", "", "[ok] Up to date."), "version and runner precede the log");
Check(LogExport.WithHeader(" \r\n", "3.4.5", "Vodka") == "", "empty logs have no header");
var custom = Preview(LogExport.WithHeader("Started.", "3.4.5", "Custom\r\n" + game));
Check(custom.Contains("Runner: Custom <game>") && !custom.Contains(user), "custom names stay on one line and paths are hidden");

var log = Preview("""
    C:\Users\Alex Sample\games\test\game.exe failed 0x80000003
    c:/USERS/alex Sample/AppData/Local/AmericasLauncher/logs/game.log
    c:\\users\\ALEX SAMPLE\\other\\settings.ini
    D:\Users\Another Name\project\main.rs
    https://sample:example@host.invalid/release.zip?signature=demo&expires=now
    https://host.invalid/readme
    Пример: C:\Users\Alex Sample\Фото\settings.ini
    """);
Check(log.Contains(@"<game>\game.exe failed 0x80000003") && log.Contains("<launcher>/logs/game.log"),
    "specific roots take precedence, error preserved");
Check(!log.Contains("sample", StringComparison.OrdinalIgnoreCase) && !log.Contains("Another Name") &&
    log.Contains(@"<user>\project\main.rs") && log.Contains(@"<user>\Фото\settings.ini"), "mixed slashes and other profiles");
Check(!log.Contains("signature") && !log.Contains("example@") && log.Contains("https://host.invalid/release.zip")
    && log.Contains("https://host.invalid/readme"), "private URL components removed");
Check(LogExport.Preview("abc", "", "", "") == "abc" && Preview("") == "", "blank paths");
Check(Preview(log) == log, "second review leaves existing placeholders alone");
Check(Preview("https://a:p@ss@host.invalid/page#token=demo ssh://u@host.invalid/name") ==
    "https://host.invalid/page ssh://host.invalid/name", "fragments, SSH names and additional @ signs removed");
Check(Preview("D:/Users/Another Name/log.txt \"D:/Users/Other Name\"") == "<user>/log.txt \"<user>\"",
    "standalone quoted profiles and forward slashes");
var temp = Directory.CreateTempSubdirectory("LogExport-");
try
{
    string path = Path.Combine(temp.FullName, "log.txt");
    LogExport.Save(path, log);
    try { LogExport.Save(path, "replacement"); throw new Exception("Existing log replaced."); }
    catch (IOException) { }
    Check(File.ReadAllText(path) == log, "UTF-8 text saved once, original retained");
    var other = Path.Combine(temp.FullName, "log.cmd");
    try { LogExport.Save(other, log); throw new Exception("Non-text file created."); }
    catch (InvalidDataException) { }
    Check(!File.Exists(other), "only .txt allowed");
}
finally { temp.Delete(true); }
