// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

// As in Vodka-RDNA's get-runtimes.ps1 (#1015): the names stand in a list, in a table and in the text.
const string script = """
    [ValidateSet('Shaders', 'D3D12', 'DLSS', 'SDL3')]
    [string[]]$Components = @('D3D12', 'DLSS', 'SDL3'),
    # DLSSLATEWARP is not here yet.
    $runtimes = @{
        D3D12 = @{
            Label = 'Agility SDK'
        }
        DLSS = @{
            Folder = 'dlss'
        }
        SDL3=@{ Label = 'SDL3' }
    }
    """;

Equal(RuntimeScript.Unknown(script, ["D3D12", "DLSS", "SDL3"]), "", "every component is there");
Equal(RuntimeScript.Unknown(script, ["D3D12", "DLSSLATEWARP", "DLSS", "XeSS"]), "DLSSLATEWARP,XeSS", "the missing ones, in the order asked for");
Equal(RuntimeScript.Unknown(script, ["DLSSRR"]), "DLSSRR", "a longer name is not the shorter one");
Equal(RuntimeScript.Unknown(script, ["Label"]), "Label", "a setting is not a component");
Equal(RuntimeScript.Unknown(script.Replace("\n", "\r\n"), ["D3D12", "XeSS"]), "XeSS", "Windows line ends");
Equal(RuntimeScript.Unknown("", ["D3D12"]), "D3D12", "an empty script");
Console.WriteLine("Runtime script checks passed.");

static void Equal(string[] actual, string expected, string what)
{
    if (string.Join(",", actual) != expected) throw new Exception($"FAILED: {what}: \"{string.Join(",", actual)}\" instead of \"{expected}\"");
}
