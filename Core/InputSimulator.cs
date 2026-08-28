using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace DLuzSensiBS.Core;

public static class InputSimulator
{
    public const uint EXTRA_INFO_SIGNATURE = 0x53454E53; // 'SENS' para evitar loop de eco

    private const uint MOUSEEVENTF_MOVE = 0x0001;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;

    private const uint KEYEVENTF_KEYDOWN = 0x0000;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    /// <summary>
    /// Envia movimento relativo do mouse em pixels com assinatura de segurança para evitar eco.
    /// Para subir mira, passe dy negativo (ex: dy = -3).
    /// </summary>
    public static void SendMouseMoveRelative(int dx, int dy, uint extraInfo = EXTRA_INFO_SIGNATURE)
    {
        mouse_event(MOUSEEVENTF_MOVE, dx, dy, 0, (UIntPtr)extraInfo);
    }

    public static void SendLeftDown()
    {
        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, (UIntPtr)EXTRA_INFO_SIGNATURE);
    }

    public static void SendLeftUp()
    {
        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, (UIntPtr)EXTRA_INFO_SIGNATURE);
    }

    public static async Task SendLeftClickAsync(int holdMs = 20)
    {
        SendLeftDown();
        await Task.Delay(Math.Max(5, holdMs));
        SendLeftUp();
    }

    public static void SendRightDown()
    {
        mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, (UIntPtr)EXTRA_INFO_SIGNATURE);
    }

    public static void SendRightUp()
    {
        mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, (UIntPtr)EXTRA_INFO_SIGNATURE);
    }

    public static async Task SendRightClickAsync(int holdMs = 20)
    {
        SendRightDown();
        await Task.Delay(Math.Max(5, holdMs));
        SendRightUp();
    }

    public static void SendKeyDown(byte vk)
    {
        keybd_event(vk, 0, KEYEVENTF_KEYDOWN, (UIntPtr)EXTRA_INFO_SIGNATURE);
    }

    public static void SendKeyUp(byte vk)
    {
        keybd_event(vk, 0, KEYEVENTF_KEYUP, (UIntPtr)EXTRA_INFO_SIGNATURE);
    }

    public static async Task SendKeyTapAsync(byte vk, int holdMs = 20)
    {
        SendKeyDown(vk);
        await Task.Delay(Math.Max(5, holdMs));
        SendKeyUp(vk);
    }

    /// <summary>
    /// Verifica se a janela em foco atual é um emulador (BlueStacks, LDPlayer, MuMu, etc.)
    /// </summary>
    public static bool IsEmulatorForeground()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return false;

        GetWindowThreadProcessId(hwnd, out uint pid);
        try
        {
            var proc = Process.GetProcessById((int)pid);
            string name = proc.ProcessName.ToLowerInvariant();
            if (name.Contains("hd-player") || name.Contains("bluestacks") ||
                name.Contains("dnplayer") || name.Contains("mumu") ||
                name.Contains("nox") || name.Contains("memu"))
            {
                return true;
            }
        }
        catch { }

        return false;
    }

    /// <summary>
    /// Converte o nome amigável da tecla em Virtual Key Code (VK) do Windows.
    /// </summary>
    public static byte StringToVk(string keyName)
    {
        if (string.IsNullOrWhiteSpace(keyName)) return 0;
        string k = keyName.Trim().ToUpperInvariant();

        if (k.Length == 1 && k[0] >= 'A' && k[0] <= 'Z')
        {
            return (byte)k[0];
        }
        if (k.Length == 1 && k[0] >= '0' && k[0] <= '9')
        {
            return (byte)k[0];
        }

        return k switch
        {
            "ESPACO" or "ESPAÇO" or "SPACE" => 0x20,
            "TAB" => 0x09,
            "ENTER" or "RETURN" => 0x0D,
            "SHIFT" or "LSHIFT" => 0xA0,
            "RSHIFT" => 0xA1,
            "CTRL" or "CONTROL" or "LCTRL" => 0xA2,
            "RCTRL" => 0xA3,
            "ALT" or "LALT" => 0x12,
            "CAPSLOCK" or "CAPS" => 0x14,
            "ESC" or "ESCAPE" => 0x1B,
            "F1" => 0x70,
            "F2" => 0x71,
            "F3" => 0x72,
            "F4" => 0x73,
            "F5" => 0x74,
            "F6" => 0x75,
            "F7" => 0x76,
            "F8" => 0x77,
            "F9" => 0x78,
            "F10" => 0x79,
            "F11" => 0x7A,
            "F12" => 0x7B,
            "NUMPAD0" => 0x60,
            "NUMPAD1" => 0x61,
            "NUMPAD2" => 0x62,
            "NUMPAD3" => 0x63,
            "NUMPAD4" => 0x64,
            "NUMPAD5" => 0x65,
            "NUMPAD6" => 0x66,
            "NUMPAD7" => 0x67,
            "NUMPAD8" => 0x68,
            "NUMPAD9" => 0x69,
            "UP" or "CIMA" => 0x26,
            "DOWN" or "BAIXO" => 0x28,
            "LEFT" or "ESQUERDA" => 0x25,
            "RIGHT" or "DIREITA" => 0x27,
            _ => 0
        };
    }
}
