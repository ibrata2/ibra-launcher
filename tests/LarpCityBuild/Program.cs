// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

var temp = Directory.CreateTempSubdirectory("launcher-platform-");
try
{
    var folder = temp.FullName;
    var file = Path.Combine(folder, "BUILD.txt");
    var bin = temp.CreateSubdirectory("bin");
    void Check(bool valid, string label)
    {
        if (!valid) throw new Exception(label);
    }
    Check(LarpCityBuild.InstalledPlatform(folder) == null, "Absent metadata");
    foreach (var (label, expected) in new (string, string?)[]
    {
        ("LarpCity v1.3.1 - Windows AMD (UPDATE) - official builds: github.com/larpcity/larp/releases", "Windows-AMD"),
        ("LARP v1.2.3 (FULL - Windows NVIDIA (main))", "Windows-Nvidia"),
        ("Windows Intel Arc (FULL)", "Windows-Arc"),
        ("Linux AMD (FULL)", "Linux"),
        ("Windows AMD NVIDIA", null),
        ("Windows archive", null),
        ("unknown\nWindows AMD", null),
        ("", null)
    })
    {
        File.WriteAllText(file, label);
        Check(LarpCityBuild.InstalledPlatform(folder) == expected, label);
        Check(!LarpCityBuild.CanUpdate(folder, "Windows-Nvidia"), "Incomplete NVIDIA install");
    }
    File.WriteAllText(file, "LarpCity v1.3.1 - Windows AMD (UPDATE)");
    Check(!LarpCityBuild.CanUpdate(folder, "Windows-AMD"), "Missing executable");
    File.WriteAllText(Path.Combine(bin.FullName, "larp.exe"), "inert");
    Check(LarpCityBuild.CanUpdate(folder, "Windows-AMD"), "Matching AMD update");
    foreach (var part in new[] { "dlss", "fsr", "D3D12" })
        File.WriteAllText(Path.Combine(bin.CreateSubdirectory(part).FullName, "file.dll"), "inert");
    Check(!LarpCityBuild.CanUpdate(folder, "Windows-Nvidia"), "AMD folder with leftover NVIDIA libraries");
    File.WriteAllText(file, "LarpCity v1.3.1 - Windows NVIDIA (FULL)");
    Check(!LarpCityBuild.CanUpdate(folder, "Windows-AMD") && LarpCityBuild.CanUpdate(folder, "Windows-Nvidia"),
        "Matching NVIDIA package only");
    File.WriteAllText(file, "Windows NVIDIA" + new string(' ', 65536));
    Check(LarpCityBuild.InstalledPlatform(folder) == null, "Oversized file");
    Console.WriteLine("LarpCity build identity and update compatibility passed.");
}
finally
{
    temp.Delete(recursive: true);
}
