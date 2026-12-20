using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Fh6Hud;

/// <summary>
/// Thin Win32 wrapper for UI-13: classifies the foreground window's process
/// and tells whether the game seen in front is still running. The decision
/// itself lives in <see cref="GameFocusGate"/>.
/// <para>
/// The game process is remembered when it is first seen in front, so the
/// "is it running" check is one cheap handle query instead of a process scan.
/// Until the game has been in front once, it counts as not running and the
/// HUD stays visible.
/// </para>
/// </summary>
internal sealed class ForegroundWatcher : IDisposable
{
    private readonly uint _ownPid = (uint)Environment.ProcessId;
    private uint _lastPid;
    private ForegroundOwner _lastPidOwner;
    private Process? _game;

    /// <summary>True while the game process last seen in front has not exited.</summary>
    public bool GameRunning
    {
        get
        {
            if (_game is null)
            {
                return false;
            }

            try
            {
                if (!_game.HasExited)
                {
                    return true;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
            }

            ForgetGame();
            return false;
        }
    }

    /// <summary>Who owns the foreground window right now.</summary>
    public ForegroundOwner Sample(IEnumerable<string> gameProcessNames)
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero || GetWindowThreadProcessId(hwnd, out uint pid) == 0 || pid == 0)
        {
            return ForegroundOwner.Unknown;
        }

        if (pid == _ownPid)
        {
            return ForegroundOwner.Hud;
        }

        // The foreground process rarely changes; look its name up only when it does.
        if (pid == _lastPid)
        {
            return _lastPidOwner;
        }

        ForegroundOwner owner = ForegroundOwner.Other;
        try
        {
            var process = Process.GetProcessById((int)pid);
            if (GameFocusGate.IsGameProcess(process.ProcessName, gameProcessNames))
            {
                owner = ForegroundOwner.Game;
                ForgetGame();
                _game = process;
            }
            else
            {
                process.Dispose();
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // The process exited between the two calls; treat it as another app.
        }

        _lastPid = pid;
        _lastPidOwner = owner;
        return owner;
    }

    public void Dispose() => ForgetGame();

    private void ForgetGame()
    {
        _game?.Dispose();
        _game = null;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
}
