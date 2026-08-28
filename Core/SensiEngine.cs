using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace DLuzSensiBS.Core;

public sealed class SensiEngine : IDisposable
{
    private struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    private struct RAWINPUTHEADER
    {
        public uint dwType;
        public uint dwSize;
        public IntPtr hDevice;
        public IntPtr wParam;
    }

    private struct RAWMOUSE
    {
        public ushort usFlags;
        public ushort usFlagsPad;
        public uint ulButtons;
        public uint ulRawButtons;
        public int lLastX;
        public int lLastY;
        public uint ulExtraInformation;
    }

    private struct RAWINPUT
    {
        public RAWINPUTHEADER header;
        public RAWMOUSE mouse;
    }

    private const int WM_INPUT = 0x00FF;
    private const uint RID_INPUT = 0x10000003;
    private const uint RIM_TYPEMOUSE = 0;
    private const uint RIDEV_INPUTSINK = 0x00000100;
    private const uint RIDEV_REMOVE = 0x00000001;

    [DllImport("user32.dll")]
    private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(IntPtr hRawInput, uint uiCommand, IntPtr pData, ref uint pcbSize, uint cbSizeHeader);

    // Estado e Parâmetros de Sensibilidade
    public bool Ativo { get; set; } = false;
    public bool ApenasNoEmulador { get; set; } = true;

    public bool SensibilidadeAtiva { get; set; } = true;
    public bool SensXAtiva { get; set; } = true;
    public double SensibilidadeX { get; set; } = 1.0;

    public bool SensYAtiva { get; set; } = true;
    public double SensibilidadeY { get; set; } = 1.0;

    public bool PuxadaCapaAtiva { get; set; } = true;
    public double PuxadaCapa { get; set; } = 1.20;

    public bool FireYBoostAtivo { get; set; } = true;
    public double FireYBoost { get; set; } = 1.30;

    public bool AntiFriction { get; set; } = true;
    public double AntiFrictionIntensity { get; set; } = 1.30;

    public bool ScopeYBoostAtivo { get; set; } = true;
    public double ScopeYBoost { get; set; } = 1.30;

    public bool SuavizacaoAtiva { get; set; } = false;
    public double Suavizacao { get; set; } = 0.0;

    public bool AntiSpikeAtivo { get; set; } = false;

    // Filtros e Rastreamento
    private HwndSource? _hwndSource;
    private readonly Stopwatch _shootStopwatch = new();
    private bool _wasShooting = false;
    private double _smoothDx = 0;
    private double _smoothDy = 0;

    public SensiEngine()
    {
        IniciarRawInput();
    }

    public void ActualizarConfiguracaoCompleta(
        bool sensibilidadeAtiva,
        bool sensXAtiva, double sensX,
        bool sensYAtiva, double sensY,
        bool capaAtiva, double capa,
        bool fireBoostAtivo, double fireBoost,
        bool antiFrictionAtivo, double antiFrictionIntensity,
        bool scopeBoostAtivo, double scopeBoost,
        bool suavizacaoAtiva, double suavizacao,
        bool antiSpikeAtivo)
    {
        SensibilidadeAtiva = sensibilidadeAtiva;
        SensXAtiva = sensXAtiva;
        SensibilidadeX = Math.Max(0.01, sensX);
        SensYAtiva = sensYAtiva;
        SensibilidadeY = Math.Max(0.01, sensY);
        PuxadaCapaAtiva = capaAtiva;
        PuxadaCapa = Math.Max(1.0, capa);
        FireYBoostAtivo = fireBoostAtivo;
        FireYBoost = Math.Max(1.0, fireBoost);
        AntiFriction = antiFrictionAtivo;
        AntiFrictionIntensity = Math.Max(1.0, antiFrictionIntensity);
        ScopeYBoostAtivo = scopeBoostAtivo;
        ScopeYBoost = Math.Max(1.0, scopeBoost);
        SuavizacaoAtiva = suavizacaoAtiva;
        Suavizacao = Math.Clamp(suavizacao, 0.0, 1.0);
        AntiSpikeAtivo = antiSpikeAtivo;
    }

    private void IniciarRawInput()
    {
        try
        {
            var parameters = new HwndSourceParameters("DLuzSensiBS_RawInputSink")
            {
                WindowStyle = 0,
                Width = 0,
                Height = 0,
                PositionX = 0,
                PositionY = 0
            };
            _hwndSource = new HwndSource(parameters);
            _hwndSource.AddHook(WndProc);

            var rid = new RAWINPUTDEVICE[1];
            rid[0].usUsagePage = 1; // Generic Desktop Controls
            rid[0].usUsage = 2;     // Mouse
            rid[0].dwFlags = RIDEV_INPUTSINK;
            rid[0].hwndTarget = _hwndSource.Handle;

            RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
        }
        catch { }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_INPUT)
        {
            ProcessarRawInput(lParam);
        }
        return IntPtr.Zero;
    }

    private void ProcessarRawInput(IntPtr hRawInput)
    {
        uint size = 0;
        GetRawInputData(hRawInput, RID_INPUT, IntPtr.Zero, ref size, (uint)Marshal.SizeOf<RAWINPUTHEADER>());
        if (size == 0) return;

        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(hRawInput, RID_INPUT, buffer, ref size, (uint)Marshal.SizeOf<RAWINPUTHEADER>()) == size)
            {
                var raw = Marshal.PtrToStructure<RAWINPUT>(buffer);
                if (raw.header.dwType == RIM_TYPEMOUSE)
                {
                    // Ignora movimentos injetados por nós mesmos para evitar loop de eco
                    if (raw.mouse.ulExtraInformation == InputSimulator.EXTRA_INFO_SIGNATURE)
                    {
                        return;
                    }

                    int dx = raw.mouse.lLastX;
                    int dy = raw.mouse.lLastY;

                    if (dx != 0 || dy != 0)
                    {
                        AplicarMultiplicadorSensi(dx, dy);
                    }
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private void AplicarMultiplicadorSensi(int dx, int dy)
    {
        if (!Ativo || !SensibilidadeAtiva) return;

        // Se configurado para atuar apenas no emulador, verifica foco da janela
        if (ApenasNoEmulador && !InputSimulator.IsEmulatorForeground())
        {
            return;
        }

        // Filtro Anti-Spike: Ignora saltos repentinos anômalos do sensor (> 600px em 1ms)
        if (AntiSpikeAtivo && (Math.Abs(dx) > 600 || Math.Abs(dy) > 600))
        {
            return;
        }

        // Verifica estado dos botões do mouse (Tiro M1 e Mira ADS M2)
        bool isShooting = (InputSimulator.GetAsyncKeyState(0x01) & 0x8000) != 0;
        bool isAiming = (InputSimulator.GetAsyncKeyState(0x02) & 0x8000) != 0;

        if (isShooting && !_wasShooting)
        {
            _wasShooting = true;
            _shootStopwatch.Restart();
        }
        else if (!isShooting && _wasShooting)
        {
            _wasShooting = false;
        }

        // Multiplicadores de Sensibilidade
        double multX = SensXAtiva ? SensibilidadeX : 1.0;
        double multY = SensYAtiva ? SensibilidadeY : 1.0;

        // 1. Puxada de Capa Geral (dy < 0 significa movimento para cima no Windows)
        if (dy < 0 && PuxadaCapaAtiva && PuxadaCapa > 1.0)
        {
            multY *= PuxadaCapa;
        }

        // 2. Y-Boost no Disparo (M1)
        if (isShooting && FireYBoostAtivo && FireYBoost > 1.0)
        {
            multY *= FireYBoost;
        }

        // 3. Quebra de Atrito Magnético Inicial (primeiros 180ms do tiro)
        if (isShooting && AntiFriction && _shootStopwatch.ElapsedMilliseconds <= 180)
        {
            multY *= AntiFrictionIntensity;
        }

        // 4. Y-Boost na Mira Aberta (ADS / M2)
        if (isAiming && ScopeYBoostAtivo && ScopeYBoost > 1.0)
        {
            multY *= ScopeYBoost;
        }

        // 5. Suavização Anti-Tremer (EMA Filter)
        double targetDx = dx * multX;
        double targetDy = dy * multY;

        if (SuavizacaoAtiva && Suavizacao > 0.0 && LicenseManager.IsProActivated)
        {
            double alpha = 1.0 - Math.Clamp(Suavizacao, 0.05, 0.85);
            _smoothDx = (_smoothDx * (1.0 - alpha)) + (targetDx * alpha);
            _smoothDy = (_smoothDy * (1.0 - alpha)) + (targetDy * alpha);
            targetDx = _smoothDx;
            targetDy = _smoothDy;
        }

        // Calcula o delta extra a injetar no Windows
        int extraDx = (int)Math.Round(targetDx - dx);
        int extraDy = (int)Math.Round(targetDy - dy);

        if (extraDx != 0 || extraDy != 0)
        {
            InputSimulator.SendMouseMoveRelative(extraDx, extraDy, InputSimulator.EXTRA_INFO_SIGNATURE);
        }
    }

    public void Desinstalar()
    {
        Ativo = false;
        try
        {
            if (_hwndSource != null)
            {
                var rid = new RAWINPUTDEVICE[1];
                rid[0].usUsagePage = 1;
                rid[0].usUsage = 2;
                rid[0].dwFlags = RIDEV_REMOVE;
                rid[0].hwndTarget = IntPtr.Zero;
                RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());

                _hwndSource.RemoveHook(WndProc);
                _hwndSource.Dispose();
                _hwndSource = null;
            }
        }
        catch { }
    }

    public void Dispose()
    {
        Desinstalar();
    }
}
