using System;
using System.Diagnostics;
using System.Media;
using System.Threading;
using System.Threading.Tasks;

namespace DLuzSensiBS.Core;

public class AutoCapaPullUpEngine : IDisposable
{
    private CancellationTokenSource? _cts;
    private Task? _workerTask;

    public bool Ativo { get; set; } = false;
    public string TeclaToggleSubida { get; set; } = "F1"; // Hotkey configurável para ligar/desligar
    public double ForcaSubida { get; set; } = 3.0;        // Pixels por pulso (1.0 a 15.0)
    public int IntervaloMs { get; set; } = 10;            // Tempo entre cada micro-subida (5ms a 30ms)
    public int DuracaoMs { get; set; } = 220;             // Duração total do impulso (50ms a 1000ms)
    public int DelayInicialMs { get; set; } = 15;         // Delay antes do primeiro pulso
    public bool ModoContinuo { get; set; } = false;       // false = Impulso Inicial (Capa), true = Contínuo (Recoil Control)
    public bool ApenasNoEmulador { get; set; } = true;

    public event Action<bool>? EstadoSubidaMudou;

    public void Iniciar()
    {
        if (_workerTask != null) return;

        _cts = new CancellationTokenSource();
        _workerTask = Task.Run(() => WorkerLoop(_cts.Token));
    }

    public void Parar()
    {
        _cts?.Cancel();
        _workerTask = null;
    }

    private async Task WorkerLoop(CancellationToken token)
    {
        bool wasMouseDown = false;
        bool wasHotkeyDown = false;
        var stopwatch = new Stopwatch();

        while (!token.IsCancellationRequested)
        {
            try
            {
                // 1. Checa Tecla de Atalho (Hotkey) para Alternar Ativo/Desativo
                byte vkHotkey = InputSimulator.StringToVk(TeclaToggleSubida);
                if (vkHotkey != 0 && LicenseManager.IsProActivated)
                {
                    short hotkeyState = InputSimulator.GetAsyncKeyState(vkHotkey);
                    bool isHotkeyDown = (hotkeyState & 0x8000) != 0;

                    if (isHotkeyDown && !wasHotkeyDown)
                    {
                        wasHotkeyDown = true;
                        Ativo = !Ativo;
                        EstadoSubidaMudou?.Invoke(Ativo);
                    }
                    else if (!isHotkeyDown && wasHotkeyDown)
                    {
                        wasHotkeyDown = false;
                    }
                }

                // 2. Checa estado do Botão Esquerdo do Mouse (VK_LBUTTON = 0x01)
                short mouseState = InputSimulator.GetAsyncKeyState(0x01);
                bool isMouseDown = (mouseState & 0x8000) != 0;

                if (isMouseDown && !wasMouseDown)
                {
                    // Transição: Acabou de clicar no botão esquerdo (Início do Tiro)
                    wasMouseDown = true;

                    if (LicenseManager.IsProActivated && Ativo && (!ApenasNoEmulador || InputSimulator.IsEmulatorForeground()))
                    {
                        if (DelayInicialMs > 0)
                        {
                            await Task.Delay(DelayInicialMs, token);
                        }

                        stopwatch.Restart();

                        while (!token.IsCancellationRequested)
                        {
                            // Verifica se o botão ainda está sendo segurado
                            short currentState = InputSimulator.GetAsyncKeyState(0x01);
                            if ((currentState & 0x8000) == 0)
                            {
                                break; // Soltou o mouse
                            }

                            // Verifica duração se estiver no modo Impulso Inicial
                            if (!ModoContinuo && stopwatch.ElapsedMilliseconds > DuracaoMs)
                            {
                                break; // Concluiu o impulso de capa
                            }

                            // Aplica subida relativa (dy negativo sobe o cursor no Windows)
                            int dy = -(int)Math.Max(1, Math.Round(ForcaSubida));
                            InputSimulator.SendMouseMoveRelative(0, dy);

                            await Task.Delay(Math.Max(5, IntervaloMs), token);
                        }
                    }
                }
                else if (!isMouseDown && wasMouseDown)
                {
                    wasMouseDown = false;
                }

                await Task.Delay(4, token); // Taxa de amostragem ultra rápida de 250Hz para detecção instantânea
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(50, token);
            }
        }
    }

    public void Dispose()
    {
        Parar();
    }
}
