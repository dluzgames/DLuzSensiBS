using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DLuzSensiBS.Core;

public sealed class SensiPreset
{
    public string Nome { get; set; } = "";
    public string Descricao { get; set; } = "";
    public bool SensibilidadeAtiva { get; set; } = true;
    public bool SensXAtiva { get; set; } = true;
    public double SensibilidadeX { get; set; } = 1.00;
    public bool SensYAtiva { get; set; } = true;
    public double SensibilidadeY { get; set; } = 1.00;
    public bool PuxadaCapaAtiva { get; set; } = false;
    public double PuxadaCapa { get; set; } = 1.00;
    public bool FireYBoostAtivo { get; set; } = false;
    public double FireYBoost { get; set; } = 1.00;
    public bool AntiFriction { get; set; } = false;
    public double AntiFrictionIntensity { get; set; } = 1.00;
    public bool ScopeYBoostAtivo { get; set; } = false;
    public double ScopeYBoost { get; set; } = 1.00;
    public bool SuavizacaoAtiva { get; set; } = false;
    public double Suavizacao { get; set; } = 0.0;
    public bool AntiSpikeAtivo { get; set; } = false;
    public string TeclaToggle { get; set; } = "F1";
    public string TeclaLiberar { get; set; } = "";
    public int VelocidadeCursorAndroid { get; set; } = 0;
}

public static class ProfileManager
{
    public static readonly List<SensiPreset> PresetsPadrao = new List<SensiPreset>
    {
        new SensiPreset
        {
            Nome = "⚡ Sensibilidade Padrão 1.00 (Neutra / Original)",
            Descricao = "Sensibilidade 1:1 original do mouse e do BlueStacks sem alterações forçadas.",
            SensibilidadeX = 1.00,
            SensibilidadeY = 1.00,
            PuxadaCapa = 1.00,
            FireYBoost = 1.00,
            AntiFriction = false,
            AntiFrictionIntensity = 1.00,
            ScopeYBoost = 1.00,
            Suavizacao = 0.0,
            AntiSpikeAtivo = false
        },
        new SensiPreset
        {
            Nome = "🎯 Capa Equilibrado (Leve Boost)",
            Descricao = "Giro 1.00 natural e leve impulso de 1.25x na puxada para facilitar o capa.",
            SensibilidadeX = 1.00,
            SensibilidadeY = 1.20,
            PuxadaCapa = 1.25,
            FireYBoost = 1.20,
            AntiFriction = true,
            AntiFrictionIntensity = 1.20,
            ScopeYBoost = 1.25,
            Suavizacao = 0.0,
            AntiSpikeAtivo = false
        },
        new SensiPreset
        {
            Nome = "🔫 SMG / Rush Rápido (Y-Boost)",
            Descricao = "Giro 1.00 e subida rápida 1.40x para MP40, UMP e trocações de curta distância.",
            SensibilidadeX = 1.00,
            SensibilidadeY = 1.35,
            PuxadaCapa = 1.35,
            FireYBoost = 1.30,
            AntiFriction = true,
            AntiFrictionIntensity = 1.30,
            ScopeYBoost = 1.35,
            Suavizacao = 0.0,
            AntiSpikeAtivo = false
        },
        new SensiPreset
        {
            Nome = "💥 1-Tiro / Desert Eagle (Capa Seco)",
            Descricao = "Puxada vertical agressiva com quebra de atrito magnético nos primeiros 180ms.",
            SensibilidadeX = 1.00,
            SensibilidadeY = 1.50,
            PuxadaCapa = 1.50,
            FireYBoost = 1.40,
            AntiFriction = true,
            AntiFrictionIntensity = 1.40,
            ScopeYBoost = 1.40,
            Suavizacao = 0.0,
            AntiSpikeAtivo = false
        }
    };

    private static string AppDataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DLuzSensiBS");

    private static string ConfigFilePath => Path.Combine(AppDataFolder, "config_atual.json");

    public static void SalvarConfiguracaoAtual(SensiPreset preset)
    {
        try
        {
            if (!Directory.Exists(AppDataFolder))
            {
                Directory.CreateDirectory(AppDataFolder);
            }

            string json = JsonSerializer.Serialize(preset, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigFilePath, json);
        }
        catch { }
    }

    public static SensiPreset CarregarUltimaConfiguracao()
    {
        try
        {
            if (File.Exists(ConfigFilePath))
            {
                string json = File.ReadAllText(ConfigFilePath);
                var preset = JsonSerializer.Deserialize<SensiPreset>(json);
                if (preset != null) return preset;
            }
        }
        catch { }

        return PresetsPadrao[0];
    }
}
