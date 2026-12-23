using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace AmericasLauncher.Services;

/// <summary>
/// Prefer XInput (including virtual pads), falling back to native DualSense reports.
/// Events are raised on the UI thread.
/// </summary>
public sealed partial class GamepadService : IDisposable
{
    private const uint ErrorSuccess = 0;
    private readonly DispatcherTimer _timer;
    private readonly Func<bool> _canListen;
    private DualSenseInput? _dualSense;
    private long _nextScan;
    private int _activeIndex = -1;
    private bool _disposed;

    /// <param name="canListen">Checked every tick. False pauses input (no window focus, a game running, or the setting is off).</param>
    public GamepadService(Func<bool> canListen)
    {
        _canListen = canListen;
        // Controller polling is optional background work. Keep it below real mouse/keyboard input in the dispatcher queue.
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = ActiveRate };
        _timer.Tick += OnTick;
    }

    public void Start(System.Windows.Interop.HwndSource source)
    {
        _dualSense = new DualSenseInput(source, () => PollEvery(ActiveRate));
        _timer.Start();
    }

    // 60 polls a second only while a pad can steer the launcher. Without a pad, or with a game in front, it looks
    // rarely: XInput is slow to answer for an empty slot, and the game needs the processor.
    private static readonly TimeSpan ActiveRate = TimeSpan.FromMilliseconds(16);
    private static readonly TimeSpan PausedRate = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan NoPadRate = TimeSpan.FromSeconds(2);

    private void PollEvery(TimeSpan rate)
    {
        if (_timer.Interval != rate) _timer.Interval = rate;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _dualSense?.Dispose();
        _timer.Tick -= OnTick;
    }

    private void OnTick(object? sender, EventArgs e)
    {
        try
        {
            // Always drain the native buffer, even while a virtual XInput pad takes priority.
            ushort taps = _dualSense?.TakePresses() ?? 0;
            if (!TryReadPad(out var pad))
            {
                PollEvery(NoPadRate);
                ResetInput();
                return;
            }

            if (!_canListen())
            {
                // A button held while paused must not fire on resume.
                ResetInput(pad.Buttons);
                PollEvery(PausedRate);
                return;
            }
            PollEvery(ActiveRate);
            ProcessInput(pad, Environment.TickCount64, _activeIndex < 0 ? taps : (ushort)0);
        }
        catch (Exception ex)
        {
            // A failed poll must never take the launcher down.
            Debug.WriteLine($"Controller input: {ex.Message}");
        }
    }

    /// <summary>Reads the connected pad. Looks for a controller only when none is known yet.</summary>
    private bool TryReadPad(out XInputGamepad pad)
    {
        pad = default;
        if (_activeIndex >= 0)
        {
            if (XInputGetState((uint)_activeIndex, out var state) == ErrorSuccess)
            {
                pad = state.Gamepad;
                return true;
            }
            _activeIndex = -1;   // unplugged
        }

        // Avoid probing four empty XInput slots every frame while using a DualSense.
        if (Environment.TickCount64 < _nextScan)
            return _dualSense != null && _dualSense.TryRead(out pad);

        for (var i = 0; i < 4; i++)
        {
            if (XInputGetState((uint)i, out var state) == ErrorSuccess)
            {
                _activeIndex = i;
                pad = state.Gamepad;
                return true;
            }
        }
        _nextScan = Environment.TickCount64 + (long)NoPadRate.TotalMilliseconds;
        return _dualSense != null && _dualSense.TryRead(out pad);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint PacketNumber;
        public XInputGamepad Gamepad;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern uint XInputGetState(uint dwUserIndex, out XInputState pState);
}
