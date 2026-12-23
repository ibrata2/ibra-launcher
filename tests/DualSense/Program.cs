using AmericasLauncher.Services;
using Nav = AmericasLauncher.Services.GamepadService.Nav;

int checks = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    checks++;
}

Check(DualSenseReport.Supports(0x054c, 0x0ce6), "DualSense");
Check(DualSenseReport.Supports(0x054c, 0x0df2), "DualSense Edge");
Check(!DualSenseReport.Supports(0x054c, 0x09cc), "Ignore DualShock 4");
Check(!DualSenseReport.Supports(0x045e, 0x0ce6), "Ignore other vendors");

foreach (byte[] invalid in new byte[][] { [], [1], new byte[78], [0x31, 0, 0], new byte[64] })
    Check(!DualSenseReport.TryDecode(invalid, out _, out _, out _), "Invalid report");

foreach (var (id, length, stick, face) in new[] { (1, 64, 1, 8), (1, 10, 1, 5), (1, 78, 1, 5), (0x31, 78, 2, 9) })
{
    var report = new byte[length];
    report[0] = (byte)id;
    report[stick] = report[stick + 1] = 128;
    int[] directions = [1, 9, 8, 10, 2, 6, 4, 5, 0];
    for (byte d = 0; d < directions.Length; d++)
    {
        report[face] = d;
        Check(DualSenseReport.TryDecode(report, out var buttons, out var x, out var y)
            && buttons == directions[d] && Math.Abs(x) < 7849 && Math.Abs(y) < 7849, $"D-pad {d}");
    }

    foreach (var (first, second, expected) in new[] {
        (0x28, 0, 0x1000), (0x48, 0, 0x2000), (8, 1, 0x100), (8, 2, 0x200),
        (8, 0x20, 0x10), (0x98, 0xdc, 0), (0x62, 0x23, 0x3318) })
    {
        report[face] = (byte)first;
        report[face + 1] = (byte)second;
        Check(DualSenseReport.TryDecode(report, out var buttons, out _, out _) && buttons == expected,
            $"Buttons {first:X}/{second:X} in report {id:X}/{length}");
    }

    // Replay a press entirely between polls, then a long press, through the real action dispatcher.
    var input = new DualSenseReport();
    var controller = new GamepadService();
    int confirms = 0;
    controller.Confirm += () => confirms++;
    report[face + 1] = 0;
    report[face] = 0x28;
    input.Update(report);
    report[face] = 8;
    input.Update(report);
    controller.ProcessInput(input.Pad, 0, input.TakePresses());
    controller.ProcessInput(input.Pad, 16, input.TakePresses());
    Check(confirms == 1, "Short Cross tap between polls");

    report[face] = 0x28;
    for (int i = 0; i < 80; i++)
    {
        input.Update(report);
        controller.ProcessInput(input.Pad, 32 + 16 * i, input.TakePresses());
    }
    Check(confirms == 2, "Holding Cross must not repeat");
    controller.ResetInput(input.Pad.Buttons);
    controller.ProcessInput(input.Pad, 1500, input.TakePresses());
    Check(confirms == 2, "Held Cross must not fire when resuming");

    report[stick] = report[stick + 1] = 0;
    Check(DualSenseReport.TryDecode(report, out _, out var left, out var up)
        && left == short.MinValue && up == short.MaxValue, "Up left");
    report[stick] = report[stick + 1] = 255;
    Check(DualSenseReport.TryDecode(report, out _, out var right, out var down)
        && right == short.MaxValue && down == short.MinValue, "Down right");
}
var gamepad = new GamepadService();
var moves = new List<Nav>();
gamepad.Navigate += moves.Add;
void Poll(long ms, ushort buttons = 0, short x = 0, short y = 0) =>
    gamepad.ProcessInput(new() { Buttons = buttons, ThumbLX = x, ThumbLY = y }, ms);

Poll(0, 9); // Up + Right
Poll(16, 1);
Poll(399, 9);
Check(moves.SequenceEqual([Nav.Up]), "Diagonal D-pad moves only one step");
Poll(400, 1);
Poll(549, 1);
Poll(550, 1);
Check(moves.SequenceEqual([Nav.Up, Nav.Up, Nav.Up]), "Initial delay and repeat rate");
Poll(560, 8);
Poll(580, 9, short.MinValue, 0);
Check(moves.Count == 4 && moves.Last() == Nav.Right, "D-pad keeps its axis and overrides the stick");
Poll(600);
moves.Clear();

Poll(620, x: 12000);
Check(moves.Count == 0, "Resting stick drift");
Poll(640, x: 22000, y: 20000);
Poll(660, x: 21000, y: 22500);
Poll(680, x: 12000);
Poll(700, x: 22000, y: 21000);
Check(moves.SequenceEqual([Nav.Right]), "Noise near the diagonal or release threshold");
Poll(720, x: 10000, y: 25000);
Poll(740);
Poll(760, y: short.MinValue);
Check(moves.SequenceEqual([Nav.Right, Nav.Up, Nav.Down]), "Deliberate direction changes");
gamepad.ResetInput();
Poll(780, y: short.MinValue);
Check(moves.Count == 4, "Reconnect resets repeat delay");

int xboxConfirms = 0;
gamepad.Confirm += () => xboxConfirms++;
Poll(800, 0x1000);
Poll(816, 0x1000);
Poll(832);
Poll(848, 0x1000);
Check(xboxConfirms == 2, "XInput A still fires once per press");

moves.Clear();
gamepad.ProcessInput(default, 900, 2);
Check(moves.SequenceEqual([Nav.Down]), "Short D-pad tap between polls");
Poll(1300, 0x1002);
Check(xboxConfirms == 3 && moves.Count == 1, "Confirm wins over a simultaneous repeat");
Console.WriteLine($"{checks} controller checks passed.");
