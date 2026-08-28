using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DLuzSensiBS.Core;

public static class WindowSnapHelper
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int nIndex);

    public static bool TryFindEmulatorRect(out RECT rect)
    {
        rect = default;
        string[] processNames = new[] { "HD-Player", "dnplayer", "MuMuNxPlayer", "NemuPlayer", "Nox", "MEmu", "LdVBoxHeadless", "BlueStacks" };
        
        foreach (var pName in processNames)
        {
            var procs = Process.GetProcessesByName(pName);
            foreach (var proc in procs)
            {
                if (proc.MainWindowHandle != IntPtr.Zero && GetWindowRect(proc.MainWindowHandle, out var r))
                {
                    if (r.Width > 300 && r.Height > 300)
                    {
                        rect = r;
                        return true;
                    }
                }
            }
        }
        return false;
    }

    public static bool TryFindEmulatorGameViewportRect(out RECT rect)
    {
        rect = default;
        if (!TryFindEmulatorRect(out var wRect)) return false;

        int screenW = GetSystemMetrics(0);
        int screenH = GetSystemMetrics(1);
        bool isFullscreen = (wRect.Width >= screenW - 15 && wRect.Height >= screenH - 15 && wRect.Left <= 10 && wRect.Top <= 10);

        if (isFullscreen)
        {
            rect = wRect;
            return true;
        }

        // Em modo janela, desconta a barra de ferramentas superior e lateral do BlueStacks/LDPlayer
        rect = new RECT
        {
            Left = wRect.Left + 2,
            Top = wRect.Top + 34,
            Right = wRect.Right - 38,
            Bottom = wRect.Bottom - 4
        };

        if (rect.Width < 200 || rect.Height < 200)
        {
            rect = wRect;
        }

        return true;
    }
}
