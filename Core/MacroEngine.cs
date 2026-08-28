using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DLuzSensiBS.Core;

public class MacroEngine : IDisposable
{
    private CancellationTokenSource? _cts;
    private Task? _listenerTask;
    private readonly HashSet<string> _executingMacros = new();

    public ObservableCollection<MacroItem> Macros { get; set; } = new ObservableCollection<MacroItem>();
    public bool AtivoGeral { get; set; } = false; // Padrão: Desativado na primeira instalação
    public bool ApenasNoEmulador { get; set; } = true;

    private static string AppDataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DLuzSensiBS");

    private static string MacrosFilePath => Path.Combine(AppDataFolder, "macros.json");

    public MacroEngine()
    {
        CarregarMacros();
        if (Macros.Count == 0)
        {
            CarregarPresetsPadrao();
            SalvarMacros();
        }
    }

    public void Iniciar()
    {
        if (_listenerTask != null) return;

        _cts = new CancellationTokenSource();
        _listenerTask = Task.Run(() => ListenerLoop(_cts.Token));
    }

    public void Parar()
    {
        _cts?.Cancel();
        _listenerTask = null;
    }

    private void CarregarPresetsPadrao()
    {
        Macros.Clear();

        // Preset 1: 🎯 Macro AWM / Sniper (Tiro -> Delay -> 1 Trocar Arma)
        var awm = new MacroItem
        {
            Nome = "🎯 Macro AWM (Tiro -> Delay -> 1)",
            Descricao = "Dispara a Sniper AWM e troca instantaneamente para a arma 1 para cortar o delay do tiro",
            TeclaGatilho = "Q",
            Ativo = false
        };
        awm.Acoes.Add(new MacroAction { Tipo = MacroActionType.CliqueMouseEsquerdo, DelayMs = 20 });
        awm.Acoes.Add(new MacroAction { Tipo = MacroActionType.AguardarDelay, DelayMs = 30 });
        awm.Acoes.Add(new MacroAction { Tipo = MacroActionType.PressionarESoltar, Tecla = "1", DelayMs = 20 });
        Macros.Add(awm);

        // Preset 2: ❄️ Gelo Rápido Agachado (Agacha -> Gelo -> Dropa -> Levanta)
        var gelo = new MacroItem
        {
            Nome = "❄️ Gelo Agachado Rápido",
            Descricao = "Agacha, seleciona o gelo, dropa no chão e levanta em ~100ms",
            TeclaGatilho = "V",
            Ativo = false
        };
        gelo.Acoes.Add(new MacroAction { Tipo = MacroActionType.PressionarESoltar, Tecla = "C", DelayMs = 15 });
        gelo.Acoes.Add(new MacroAction { Tipo = MacroActionType.AguardarDelay, DelayMs = 20 });
        gelo.Acoes.Add(new MacroAction { Tipo = MacroActionType.PressionarESoltar, Tecla = "4", DelayMs = 15 });
        gelo.Acoes.Add(new MacroAction { Tipo = MacroActionType.AguardarDelay, DelayMs = 20 });
        gelo.Acoes.Add(new MacroAction { Tipo = MacroActionType.CliqueMouseEsquerdo, DelayMs = 20 });
        gelo.Acoes.Add(new MacroAction { Tipo = MacroActionType.AguardarDelay, DelayMs = 25 });
        gelo.Acoes.Add(new MacroAction { Tipo = MacroActionType.PressionarESoltar, Tecla = "SPACE", DelayMs = 15 });
        Macros.Add(gelo);

        // Preset 3: ⚡ Pulo com Mira e Tiro
        var puloTiro = new MacroItem
        {
            Nome = "⚡ Pulo com Mira Aberta & Tiro",
            Descricao = "Pula, abre a mira (ADS) e dispara rapidamente",
            TeclaGatilho = "X",
            Ativo = false
        };
        puloTiro.Acoes.Add(new MacroAction { Tipo = MacroActionType.PressionarESoltar, Tecla = "SPACE", DelayMs = 20 });
        puloTiro.Acoes.Add(new MacroAction { Tipo = MacroActionType.AguardarDelay, DelayMs = 40 });
        puloTiro.Acoes.Add(new MacroAction { Tipo = MacroActionType.CliqueMouseDireito, DelayMs = 20 });
        puloTiro.Acoes.Add(new MacroAction { Tipo = MacroActionType.AguardarDelay, DelayMs = 30 });
        puloTiro.Acoes.Add(new MacroAction { Tipo = MacroActionType.CliqueMouseEsquerdo, DelayMs = 20 });
        Macros.Add(puloTiro);
    }

    private async Task ListenerLoop(CancellationToken token)
    {
        var keyStates = new Dictionary<string, bool>();

        while (!token.IsCancellationRequested)
        {
            try
            {
                if (!LicenseManager.IsProActivated || !AtivoGeral || (ApenasNoEmulador && !InputSimulator.IsEmulatorForeground()))
                {
                    await Task.Delay(100, token);
                    continue;
                }

                foreach (var macro in Macros)
                {
                    if (!macro.Ativo || string.IsNullOrWhiteSpace(macro.TeclaGatilho)) continue;

                    byte vk = InputSimulator.StringToVk(macro.TeclaGatilho);
                    if (vk == 0) continue;

                    short state = InputSimulator.GetAsyncKeyState(vk);
                    bool isKeyDown = (state & 0x8000) != 0;

                    keyStates.TryGetValue(macro.Id, out bool wasKeyDown);

                    if (isKeyDown && !wasKeyDown)
                    {
                        // Tecla foi pressionada agora!
                        keyStates[macro.Id] = true;

                        if (!_executingMacros.Contains(macro.Id))
                        {
                            _ = ExecutarMacroAsync(macro);
                        }
                    }
                    else if (!isKeyDown && wasKeyDown)
                    {
                        keyStates[macro.Id] = false;
                    }
                }

                await Task.Delay(8, token); // Loop de escuta a 125Hz
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(100, token);
            }
        }
    }

    public async Task ExecutarMacroAsync(MacroItem macro)
    {
        if (macro == null || macro.Acoes.Count == 0) return;

        lock (_executingMacros)
        {
            if (_executingMacros.Contains(macro.Id)) return;
            _executingMacros.Add(macro.Id);
        }

        try
        {
            foreach (var acao in macro.Acoes)
            {
                switch (acao.Tipo)
                {
                    case MacroActionType.PressionarESoltar:
                        byte vkTap = InputSimulator.StringToVk(acao.Tecla);
                        if (vkTap != 0) await InputSimulator.SendKeyTapAsync(vkTap, Math.Max(5, acao.DelayMs));
                        break;

                    case MacroActionType.PressionarTecla:
                        byte vkDown = InputSimulator.StringToVk(acao.Tecla);
                        if (vkDown != 0) InputSimulator.SendKeyDown(vkDown);
                        break;

                    case MacroActionType.SoltarTecla:
                        byte vkUp = InputSimulator.StringToVk(acao.Tecla);
                        if (vkUp != 0) InputSimulator.SendKeyUp(vkUp);
                        break;

                    case MacroActionType.AguardarDelay:
                        await Task.Delay(Math.Max(1, acao.DelayMs));
                        break;

                    case MacroActionType.CliqueMouseEsquerdo:
                        await InputSimulator.SendLeftClickAsync(Math.Max(5, acao.DelayMs));
                        break;

                    case MacroActionType.CliqueMouseDireito:
                        await InputSimulator.SendRightClickAsync(Math.Max(5, acao.DelayMs));
                        break;
                }
            }
        }
        catch { }
        finally
        {
            lock (_executingMacros)
            {
                _executingMacros.Remove(macro.Id);
            }
        }
    }

    public void SalvarMacros()
    {
        try
        {
            if (!Directory.Exists(AppDataFolder)) Directory.CreateDirectory(AppDataFolder);
            var json = JsonSerializer.Serialize(Macros, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(MacrosFilePath, json);
        }
        catch { }
    }

    public void CarregarMacros()
    {
        try
        {
            if (File.Exists(MacrosFilePath))
            {
                var json = File.ReadAllText(MacrosFilePath);
                var lista = JsonSerializer.Deserialize<ObservableCollection<MacroItem>>(json);
                if (lista != null && lista.Count > 0)
                {
                    Macros = lista;
                    return;
                }
            }
        }
        catch { }
    }

    public void Dispose()
    {
        Parar();
    }
}
