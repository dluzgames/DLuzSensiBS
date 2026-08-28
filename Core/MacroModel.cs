using System;
using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace DLuzSensiBS.Core;

public enum MacroActionType
{
    PressionarESoltar,   // Tap Key (Down + Up)
    PressionarTecla,     // Key Down
    SoltarTecla,         // Key Up
    AguardarDelay,       // Delay em ms
    CliqueMouseEsquerdo, // Left Click (Down + Up)
    CliqueMouseDireito   // Right Click (Down + Up)
}

public class MacroAction : ObservableObject
{
    private MacroActionType _tipo = MacroActionType.PressionarESoltar;
    private string _tecla = "C";
    private int _delayMs = 30;

    public MacroActionType Tipo
    {
        get => _tipo;
        set
        {
            if (SetProperty(ref _tipo, value))
            {
                OnPropertyChanged(nameof(DescricaoFormatada));
                OnPropertyChanged(nameof(Icone));
                OnPropertyChanged(nameof(EhTecla));
                OnPropertyChanged(nameof(EhDelay));
                OnPropertyChanged(nameof(EhClique));
            }
        }
    }

    public string Tecla
    {
        get => _tecla;
        set
        {
            if (SetProperty(ref _tecla, value?.ToUpperInvariant() ?? ""))
            {
                OnPropertyChanged(nameof(DescricaoFormatada));
            }
        }
    }

    public int DelayMs
    {
        get => _delayMs;
        set
        {
            if (SetProperty(ref _delayMs, value))
            {
                OnPropertyChanged(nameof(DescricaoFormatada));
            }
        }
    }

    [JsonIgnore]
    public bool EhTecla => Tipo is MacroActionType.PressionarESoltar or MacroActionType.PressionarTecla or MacroActionType.SoltarTecla;

    [JsonIgnore]
    public bool EhDelay => Tipo == MacroActionType.AguardarDelay;

    [JsonIgnore]
    public bool EhClique => Tipo is MacroActionType.CliqueMouseEsquerdo or MacroActionType.CliqueMouseDireito;

    [JsonIgnore]
    public string DescricaoFormatada => Tipo switch
    {
        MacroActionType.PressionarESoltar => $"Tocar Tecla [{Tecla}]",
        MacroActionType.PressionarTecla => $"Pressionar Tecla [{Tecla}]",
        MacroActionType.SoltarTecla => $"Soltar Tecla [{Tecla}]",
        MacroActionType.AguardarDelay => $"Aguardar {DelayMs} ms",
        MacroActionType.CliqueMouseEsquerdo => "Clique Esquerdo (Tiro M1)",
        MacroActionType.CliqueMouseDireito => "Clique Direito (Mira M2)",
        _ => "Ação"
    };

    [JsonIgnore]
    public string Icone => Tipo switch
    {
        MacroActionType.AguardarDelay => "⏳",
        MacroActionType.CliqueMouseEsquerdo => "🖱️",
        MacroActionType.CliqueMouseDireito => "🎯",
        _ => "⌨️"
    };

    public MacroAction Clone()
    {
        return new MacroAction
        {
            Tipo = this.Tipo,
            Tecla = this.Tecla,
            DelayMs = this.DelayMs
        };
    }
}

public class MacroItem : ObservableObject
{
    private string _id = Guid.NewGuid().ToString();
    private string _nome = "Novo Macro";
    private string _descricao = "Sequência de teclas e cliques";
    private bool _ativo = false;
    private string _teclaGatilho = "X";
    private ObservableCollection<MacroAction> _acoes = new ObservableCollection<MacroAction>();

    public string Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    public string Nome
    {
        get => _nome;
        set => SetProperty(ref _nome, value);
    }

    public string Descricao
    {
        get => _descricao;
        set => SetProperty(ref _descricao, value);
    }

    public bool Ativo
    {
        get => _ativo;
        set => SetProperty(ref _ativo, value);
    }

    public string TeclaGatilho
    {
        get => _teclaGatilho;
        set => SetProperty(ref _teclaGatilho, value?.ToUpperInvariant() ?? "");
    }

    public ObservableCollection<MacroAction> Acoes
    {
        get => _acoes;
        set => SetProperty(ref _acoes, value);
    }

    public MacroItem Clone()
    {
        var clone = new MacroItem
        {
            Id = Guid.NewGuid().ToString(),
            Nome = this.Nome + " (Cópia)",
            Descricao = this.Descricao,
            Ativo = this.Ativo,
            TeclaGatilho = this.TeclaGatilho,
            Acoes = new ObservableCollection<MacroAction>()
        };
        foreach (var acao in this.Acoes)
        {
            clone.Acoes.Add(acao.Clone());
        }
        return clone;
    }
}
