using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DLuz.Helpers;
using DLuzSensiBS.Core;

namespace DLuzSensiBS;

public sealed class DLuzSensiViewModel : ObservableObject
{
    private readonly string _adbPath;
    private readonly EmulatorManager _emuMgr;
    private readonly MacroEngine _macroEngine;
    private readonly AutoCapaPullUpEngine _pullUpEngine;
    private SensiEngine? _engine;
    private Window? _miniWidget;

    public DLuzSensiViewModel()
    {
        _adbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin", "adb", "adb.exe");
        if (!File.Exists(_adbPath))
        {
            _adbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "RuntimeAssets", "bin", "adb", "adb.exe");
        }
        _emuMgr = new EmulatorManager(_adbPath);

        // Inicializa motores de Macro, Auto-Capa Pull-Up e Sensi Engine Puro
        _macroEngine = new MacroEngine();
        _macroEngine.Iniciar();

        _pullUpEngine = new AutoCapaPullUpEngine();
        _pullUpEngine.EstadoSubidaMudou += (ativo) =>
        {
            Application.Current?.Dispatcher?.Invoke(() =>
            {
                OnPropertyChanged(nameof(AutoSubidaAtiva));
                StatusTexto = ativo
                    ? $"✓ Auto Subida de Mira ATIVADA [{TeclaToggleSubida}]"
                    : $"Auto Subida de Mira DESATIVADA [{TeclaToggleSubida}]";
            });
        };
        _pullUpEngine.Iniciar();

        _engine = new SensiEngine();
        _engine.Ativo = true;
        _mapeamentoAtivo = true;

        DispositivosDisponiveis = new ObservableCollection<string>();
        PresetsDisponiveis = new ObservableCollection<SensiPreset>(ProfileManager.PresetsPadrao);

        // Carrega última configuração salva
        var salva = ProfileManager.CarregarUltimaConfiguracao();
        CarregarDePreset(salva);
        NotificarEngine();

        // Inicializa comandos
        AlternarMotorCommand = new AsyncRelayCommand(AlternarMotorAsync);
        EscanearEmuladoresCommand = new AsyncRelayCommand(EscanearEmuladoresAsync);
        ConectarManualCommand = new AsyncRelayCommand(ConectarManualAsync);
        OtimizarToque1000HzCommand = new AsyncRelayCommand(OtimizarToque1000HzAsync);
        RestaurarToquePadraoCommand = new AsyncRelayCommand(RestaurarToquePadraoAsync);
        AplicarPointerSpeedCommand = new AsyncRelayCommand(AplicarPointerSpeedAsync);
        RestaurarPointerSpeedCommand = new AsyncRelayCommand(RestaurarPointerSpeedAsync);
        GirarTela90Command = new AsyncRelayCommand(GirarTela90Async);
        DesvirarTela180Command = new AsyncRelayCommand(DesvirarTela180Async);
        SalvarPerfilCommand = new RelayCommand(SalvarPerfilPersonalizado);
        ImportarPerfilCommand = new RelayCommand(ImportarPerfilPersonalizado);
        AbrirMiniWidgetCommand = new RelayCommand(AbrirMiniWidget);

        // Comandos de Licença PRO
        AbrirAtivacaoCommand = new RelayCommand(AbrirAtivacao);
        ComprarProCommand = new RelayCommand(ComprarPro);
        VerificarAtualizacoesCommand = new AsyncRelayCommand(VerificarAtualizacoesAsync);
        BaixarAtualizacaoCommand = new RelayCommand(BaixarAtualizacao);

        // Comandos de Macro e Auto-Capa
        SelecionarMacroCommand = new RelayCommand<MacroItem>(m => { if (m != null) MacroSelecionado = m; });
        AdicionarNovoMacroCommand = new RelayCommand(AdicionarNovoMacro);
        RemoverMacroCommand = new RelayCommand<MacroItem>(RemoverMacro);
        AdicionarPassoTeclaCommand = new RelayCommand(AdicionarPassoTecla);
        AdicionarPassoDelayCommand = new RelayCommand(AdicionarPassoDelay);
        AdicionarPassoCliqueCommand = new RelayCommand<string>(AdicionarPassoClique);
        RemoverPassoCommand = new RelayCommand<MacroAction>(RemoverPasso);
        SalvarMacrosCommand = new RelayCommand(SalvarMacros);
        RestaurarMacrosPadraoCommand = new RelayCommand(RestaurarMacrosPadrao);
        TestarMacroCommand = new AsyncRelayCommand<MacroItem>(TestarMacroAsync);

        if (Macros.Count > 0)
        {
            MacroSelecionado = Macros[0];
        }

        StatusTexto = "Pronto para iniciar. Selecione seu emulador e ative a Sensi 1000Hz.";
        
        _ = InicializarAsync();
    }

    private async Task InicializarAsync()
    {
        await EscanearEmuladoresAsync();
    }

    #region Propriedades Observáveis

    private string _statusTexto = "";
    public string StatusTexto
    {
        get => _statusTexto;
        set => SetProperty(ref _statusTexto, value);
    }

    private string _pointerEstadoTexto = "";
    public string PointerEstadoTexto
    {
        get => _pointerEstadoTexto;
        set => SetProperty(ref _pointerEstadoTexto, value);
    }

    private string _statusOtimizacaoAdb = "";
    public string StatusOtimizacaoAdb
    {
        get => _statusOtimizacaoAdb;
        set => SetProperty(ref _statusOtimizacaoAdb, value);
    }

    private bool _mapeamentoAtivo = false;
    public bool MapeamentoAtivo
    {
        get => _mapeamentoAtivo;
        set => SetProperty(ref _mapeamentoAtivo, value);
    }

    private bool _capturandoCursor = false;
    public bool CapturandoCursor
    {
        get => _capturandoCursor;
        set => SetProperty(ref _capturandoCursor, value);
    }

    private bool _isBusy = false;
    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    private string _emuladorSelecionado = "127.0.0.1:5555";
    public string EmuladorSelecionado
    {
        get => _emuladorSelecionado;
        set => SetProperty(ref _emuladorSelecionado, value);
    }

    private string _ipPortaManual = "127.0.0.1:5555";
    public string IpPortaManual
    {
        get => _ipPortaManual;
        set => SetProperty(ref _ipPortaManual, value);
    }

    public ObservableCollection<string> DispositivosDisponiveis { get; }
    public ObservableCollection<SensiPreset> PresetsDisponiveis { get; }

    private SensiPreset? _presetSelecionado;
    public SensiPreset? PresetSelecionado
    {
        get => _presetSelecionado;
        set
        {
            if (SetProperty(ref _presetSelecionado, value) && value != null)
            {
                CarregarDePreset(value);
                NotificarEngine();
                SalvarConfiguracao();
            }
        }
    }

    // === SENSIBILIDADE PRINCIPAL ===
    private bool _sensibilidadeAtiva = true;
    public bool SensibilidadeAtiva
    {
        get => _sensibilidadeAtiva;
        set { if (SetProperty(ref _sensibilidadeAtiva, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private bool _sensXAtiva = true;
    public bool SensXAtiva
    {
        get => _sensXAtiva;
        set { if (SetProperty(ref _sensXAtiva, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private double _sensibilidadeX = 1.00;
    public double SensibilidadeX
    {
        get => _sensibilidadeX;
        set { if (SetProperty(ref _sensibilidadeX, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private bool _sensYAtiva = true;
    public bool SensYAtiva
    {
        get => _sensYAtiva;
        set { if (SetProperty(ref _sensYAtiva, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private double _sensibilidadeY = 1.00;
    public double SensibilidadeY
    {
        get => _sensibilidadeY;
        set { if (SetProperty(ref _sensibilidadeY, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    // === RECURSOS AVANÇADOS DE CAPA FREE FIRE (PADRÃO 100% NEUTRO) ===
    private bool _puxadaCapaAtiva = false;
    public bool PuxadaCapaAtiva
    {
        get => _puxadaCapaAtiva;
        set { if (SetProperty(ref _puxadaCapaAtiva, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private double _puxadaCapa = 1.00;
    public double PuxadaCapa
    {
        get => _puxadaCapa;
        set { if (SetProperty(ref _puxadaCapa, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private bool _fireYBoostAtivo = false;
    public bool FireYBoostAtivo
    {
        get => _fireYBoostAtivo;
        set { if (SetProperty(ref _fireYBoostAtivo, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private double _fireYBoost = 1.00;
    public double FireYBoost
    {
        get => _fireYBoost;
        set { if (SetProperty(ref _fireYBoost, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private bool _antiFriction = false;
    public bool AntiFriction
    {
        get => _antiFriction;
        set { if (SetProperty(ref _antiFriction, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private double _antiFrictionIntensity = 1.00;
    public double AntiFrictionIntensity
    {
        get => _antiFrictionIntensity;
        set { if (SetProperty(ref _antiFrictionIntensity, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private bool _scopeYBoostAtivo = false;
    public bool ScopeYBoostAtivo
    {
        get => _scopeYBoostAtivo;
        set { if (SetProperty(ref _scopeYBoostAtivo, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private double _scopeYBoost = 1.00;
    public double ScopeYBoost
    {
        get => _scopeYBoost;
        set { if (SetProperty(ref _scopeYBoost, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private bool _suavizacaoAtiva = false;
    public bool SuavizacaoAtiva
    {
        get => _suavizacaoAtiva;
        set
        {
            if (value && !IsProActivated)
            {
                StatusTexto = "👑 A Suavização (Anti-Tremer) é um recurso exclusivo da Versão PRO!";
                AbrirAtivacao();
                OnPropertyChanged();
                return;
            }
            if (SetProperty(ref _suavizacaoAtiva, value))
            {
                NotificarEngine();
                SalvarConfiguracao();
            }
        }
    }

    private double _suavizacao = 0.00;
    public double Suavizacao
    {
        get => _suavizacao;
        set { if (SetProperty(ref _suavizacao, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    private bool _antiSpikeAtivo = false;
    public bool AntiSpikeAtivo
    {
        get => _antiSpikeAtivo;
        set { if (SetProperty(ref _antiSpikeAtivo, value)) { NotificarEngine(); SalvarConfiguracao(); } }
    }

    // === ATALHOS & ANDROID ===
    private string _teclaToggle = "F1";
    public string TeclaToggle
    {
        get => _teclaToggle;
        set
        {
            if (SetProperty(ref _teclaToggle, value))
            {
                SalvarConfiguracao();
            }
        }
    }

    private string _teclaLiberar = "";
    public string TeclaLiberar
    {
        get => _teclaLiberar;
        set
        {
            if (SetProperty(ref _teclaLiberar, value))
            {
                SalvarConfiguracao();
            }
        }
    }

    private int _velocidadeCursorAndroid = 0;
    public int VelocidadeCursorAndroid
    {
        get => _velocidadeCursorAndroid;
        set
        {
            if (SetProperty(ref _velocidadeCursorAndroid, value))
            {
                SalvarConfiguracao();
            }
        }
    }

    #endregion

    #region Comandos

    public IAsyncRelayCommand AlternarMotorCommand { get; }
    public IAsyncRelayCommand EscanearEmuladoresCommand { get; }
    public IAsyncRelayCommand ConectarManualCommand { get; }
    public IAsyncRelayCommand OtimizarToque1000HzCommand { get; }
    public IAsyncRelayCommand RestaurarToquePadraoCommand { get; }
    public IAsyncRelayCommand AplicarPointerSpeedCommand { get; }
    public IAsyncRelayCommand RestaurarPointerSpeedCommand { get; }
    public IAsyncRelayCommand GirarTela90Command { get; }
    public IAsyncRelayCommand DesvirarTela180Command { get; }
    public IRelayCommand SalvarPerfilCommand { get; }
    public IRelayCommand ImportarPerfilCommand { get; }
    public IRelayCommand AbrirMiniWidgetCommand { get; }

    #endregion

    #region Métodos de Ação

    public void CarregarDePreset(SensiPreset p)
    {
        SensibilidadeAtiva = p.SensibilidadeAtiva;
        SensXAtiva = p.SensXAtiva;
        SensibilidadeX = p.SensibilidadeX;
        SensYAtiva = p.SensYAtiva;
        SensibilidadeY = p.SensibilidadeY;
        PuxadaCapaAtiva = p.PuxadaCapaAtiva;
        PuxadaCapa = p.PuxadaCapa;
        FireYBoostAtivo = p.FireYBoostAtivo;
        FireYBoost = p.FireYBoost;
        AntiFriction = p.AntiFriction;
        AntiFrictionIntensity = p.AntiFrictionIntensity;
        ScopeYBoostAtivo = p.ScopeYBoostAtivo;
        ScopeYBoost = p.ScopeYBoost;
        SuavizacaoAtiva = p.SuavizacaoAtiva;
        Suavizacao = p.Suavizacao;
        AntiSpikeAtivo = p.AntiSpikeAtivo;
        if (!string.IsNullOrEmpty(p.TeclaToggle)) TeclaToggle = p.TeclaToggle;
        TeclaLiberar = p.TeclaLiberar;
        VelocidadeCursorAndroid = p.VelocidadeCursorAndroid;
    }

    public SensiPreset ExportarParaPreset(string nome = "Personalizado", string descricao = "Configuração do Usuário")
    {
        return new SensiPreset
        {
            Nome = nome,
            Descricao = descricao,
            SensibilidadeAtiva = SensibilidadeAtiva,
            SensXAtiva = SensXAtiva,
            SensibilidadeX = SensibilidadeX,
            SensYAtiva = SensYAtiva,
            SensibilidadeY = SensibilidadeY,
            PuxadaCapaAtiva = PuxadaCapaAtiva,
            PuxadaCapa = PuxadaCapa,
            FireYBoostAtivo = FireYBoostAtivo,
            FireYBoost = FireYBoost,
            AntiFriction = AntiFriction,
            AntiFrictionIntensity = AntiFrictionIntensity,
            ScopeYBoostAtivo = ScopeYBoostAtivo,
            ScopeYBoost = ScopeYBoost,
            SuavizacaoAtiva = SuavizacaoAtiva,
            Suavizacao = Suavizacao,
            AntiSpikeAtivo = AntiSpikeAtivo,
            TeclaToggle = TeclaToggle,
            TeclaLiberar = TeclaLiberar,
            VelocidadeCursorAndroid = VelocidadeCursorAndroid
        };
    }

    public void SalvarConfiguracao()
    {
        ProfileManager.SalvarConfiguracaoAtual(ExportarParaPreset("Atual", "Última configuração ativa"));
    }

    private void NotificarEngine()
    {
        if (_engine != null)
        {
            _engine.ActualizarConfiguracaoCompleta(
                SensibilidadeAtiva,
                SensXAtiva, SensibilidadeX,
                SensYAtiva, SensibilidadeY,
                PuxadaCapaAtiva, PuxadaCapa,
                FireYBoostAtivo, FireYBoost,
                AntiFriction, AntiFrictionIntensity,
                ScopeYBoostAtivo, ScopeYBoost,
                SuavizacaoAtiva, Suavizacao,
                AntiSpikeAtivo);
        }
    }

    public Task AlternarMotorAsync()
    {
        MapeamentoAtivo = !MapeamentoAtivo;
        if (_engine != null)
        {
            _engine.Ativo = MapeamentoAtivo;
            NotificarEngine();
        }

        if (MapeamentoAtivo)
        {
            StatusTexto = "✓ Motor 1000Hz ATIVO! Sensibilidade e Capa aplicados no mouse diretamente. Use o F1 nativo do BlueStacks.";
        }
        else
        {
            StatusTexto = "Motor de Sensibilidade Desativado.";
        }

        return Task.CompletedTask;
    }

    public async Task EscanearEmuladoresAsync()
    {
        StatusTexto = "Escaneando emuladores abertos...";
        IsBusy = true;
        try
        {
            var lista = await _emuMgr.EscanearTodasPortasAsync();
            DispositivosDisponiveis.Clear();
            foreach (var d in lista)
            {
                DispositivosDisponiveis.Add(d);
            }

            if (lista.Count > 0)
            {
                EmuladorSelecionado = lista[0];
                IpPortaManual = lista[0];
                StatusTexto = $"✓ {lista.Count} emulador(es) detectado(s): {string.Join(", ", lista)}";
            }
            else
            {
                StatusTexto = "Nenhum emulador online encontrado. Verifique se o BlueStacks está aberto.";
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ConectarEmuladorRapidoAsync(string hostPort)
    {
        if (string.IsNullOrWhiteSpace(hostPort)) return;
        StatusTexto = "Conectando a " + hostPort + "...";
        var (ok, msg) = await _emuMgr.ConectarEmuladorAsync(hostPort);
        if (ok)
        {
            StatusTexto = "✓ " + msg;
            var online = await _emuMgr.ListarDispositivosOnlineAsync();
            DispositivosDisponiveis.Clear();
            foreach (var d in online) DispositivosDisponiveis.Add(d);
            if (online.Contains(hostPort)) EmuladorSelecionado = hostPort;
        }
        else
        {
            StatusTexto = "❌ " + msg;
        }
    }

    public async Task ConectarManualAsync()
    {
        if (string.IsNullOrWhiteSpace(IpPortaManual)) return;
        await ConectarEmuladorRapidoAsync(IpPortaManual.Trim());
    }

    public async Task OtimizarToque1000HzAsync()
    {
        StatusOtimizacaoAdb = "Aplicando calibração 1000Hz no Android...";
        await _emuMgr.OtimizarToque1000HzAsync(EmuladorSelecionado);
        StatusOtimizacaoAdb = "✓ Android Otimizado para 1000Hz!";
        StatusTexto = "✓ Resposta de toque do Android acelerada para 1000Hz com menor latência!";
    }

    public async Task RestaurarToquePadraoAsync()
    {
        StatusOtimizacaoAdb = "Restaurando configurações do Android...";
        await _emuMgr.RestaurarToquePadraoAsync(EmuladorSelecionado);
        StatusOtimizacaoAdb = "Padrão Android restaurado.";
        StatusTexto = "✓ Configurações padrão de toque restauradas no Android.";
    }

    public async Task AplicarPointerSpeedAsync()
    {
        await _emuMgr.AjustarPointerSpeedAsync(EmuladorSelecionado, VelocidadeCursorAndroid);
        PointerEstadoTexto = $"✓ Velocidade {VelocidadeCursorAndroid} aplicada!";
    }

    public async Task RestaurarPointerSpeedAsync()
    {
        VelocidadeCursorAndroid = 0;
        await _emuMgr.AjustarPointerSpeedAsync(EmuladorSelecionado, 0);
        PointerEstadoTexto = "✓ Velocidade restaurada para o padrão (0).";
    }

    public async Task GirarTela90Async()
    {
        await _emuMgr.GirarTelaAsync(EmuladorSelecionado, 90);
        StatusTexto = "Tela girada em 90°.";
    }

    public async Task DesvirarTela180Async()
    {
        await _emuMgr.GirarTelaAsync(EmuladorSelecionado, 180);
        StatusTexto = "Tela desvirada em 180°.";
    }

    public void SalvarPerfilPersonalizado()
    {
        var sfd = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Perfil de Sensibilidade (*.json)|*.json",
            Title = "Salvar Perfil DLuz Sensi BS",
            FileName = "MinhaSensi_DLuz.json"
        };
        if (sfd.ShowDialog() == true)
        {
            try
            {
                var p = ExportarParaPreset(Path.GetFileNameWithoutExtension(sfd.FileName), "Perfil customizado");
                var json = System.Text.Json.JsonSerializer.Serialize(p, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(sfd.FileName, json);
                MessageBox.Show("Perfil salvo com sucesso!", "DLuz Sensi BS", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao salvar: " + ex.Message, "DLuz Sensi BS", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public void ImportarPerfilPersonalizado()
    {
        var ofd = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Perfil de Sensibilidade (*.json)|*.json",
            Title = "Importar Perfil DLuz Sensi BS"
        };
        if (ofd.ShowDialog() == true)
        {
            try
            {
                var json = File.ReadAllText(ofd.FileName);
                var p = System.Text.Json.JsonSerializer.Deserialize<SensiPreset>(json);
                if (p != null)
                {
                    CarregarDePreset(p);
                    NotificarEngine();
                    SalvarConfiguracao();
                    MessageBox.Show($"Perfil '{p.Nome}' carregado com sucesso!", "DLuz Sensi BS", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao importar: " + ex.Message, "DLuz Sensi BS", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public void AbrirMiniWidget()
    {
        if (_miniWidget == null || !_miniWidget.IsLoaded)
        {
            _miniWidget = new CompactWidgetWindow(this);
            _miniWidget.Closed += (s, e) => _miniWidget = null;
            _miniWidget.Show();
        }
        else
        {
            _miniWidget.Activate();
        }
    }

    #endregion

    #region Sistema de Macros & Auto-Capa Pull-Up

    public ObservableCollection<MacroItem> Macros => _macroEngine.Macros;

    private MacroItem? _macroSelecionado;
    public MacroItem? MacroSelecionado
    {
        get => _macroSelecionado;
        set
        {
            if (SetProperty(ref _macroSelecionado, value))
            {
                OnPropertyChanged(nameof(TemMacroSelecionado));
            }
        }
    }

    public bool TemMacroSelecionado => MacroSelecionado != null;

    public bool MacrosAtivosGeral
    {
        get => _macroEngine.AtivoGeral;
        set
        {
            _macroEngine.AtivoGeral = value;
            OnPropertyChanged();
        }
    }

    public bool MacrosApenasNoEmulador
    {
        get => _macroEngine.ApenasNoEmulador;
        set
        {
            _macroEngine.ApenasNoEmulador = value;
            OnPropertyChanged();
        }
    }

    // Auto Subida de Mira no Tiro (M1)
    public bool AutoSubidaAtiva
    {
        get => _pullUpEngine.Ativo;
        set
        {
            _pullUpEngine.Ativo = value;
            OnPropertyChanged();
        }
    }

    public double AutoSubidaForca
    {
        get => _pullUpEngine.ForcaSubida;
        set
        {
            _pullUpEngine.ForcaSubida = value;
            OnPropertyChanged();
        }
    }

    public int AutoSubidaDuracaoMs
    {
        get => _pullUpEngine.DuracaoMs;
        set
        {
            _pullUpEngine.DuracaoMs = value;
            OnPropertyChanged();
        }
    }

    public int AutoSubidaIntervaloMs
    {
        get => _pullUpEngine.IntervaloMs;
        set
        {
            _pullUpEngine.IntervaloMs = value;
            OnPropertyChanged();
        }
    }

    public int AutoSubidaDelayInicialMs
    {
        get => _pullUpEngine.DelayInicialMs;
        set
        {
            _pullUpEngine.DelayInicialMs = value;
            OnPropertyChanged();
        }
    }

    public bool AutoSubidaModoContinuo
    {
        get => _pullUpEngine.ModoContinuo;
        set
        {
            _pullUpEngine.ModoContinuo = value;
            OnPropertyChanged();
        }
    }

    public bool AutoSubidaApenasNoEmulador
    {
        get => _pullUpEngine.ApenasNoEmulador;
        set
        {
            _pullUpEngine.ApenasNoEmulador = value;
            OnPropertyChanged();
        }
    }

    public string TeclaToggleSubida
    {
        get => _pullUpEngine.TeclaToggleSubida;
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                _pullUpEngine.TeclaToggleSubida = value.Trim().ToUpperInvariant();
                OnPropertyChanged();
                SalvarConfiguracao();
            }
        }
    }

    // Comandos
    public IRelayCommand<MacroItem> SelecionarMacroCommand { get; }
    public IRelayCommand AdicionarNovoMacroCommand { get; }
    public IRelayCommand<MacroItem> RemoverMacroCommand { get; }
    public IRelayCommand AdicionarPassoTeclaCommand { get; }
    public IRelayCommand AdicionarPassoDelayCommand { get; }
    public IRelayCommand<string> AdicionarPassoCliqueCommand { get; }
    public IRelayCommand<MacroAction> RemoverPassoCommand { get; }
    public IRelayCommand SalvarMacrosCommand { get; }
    public IRelayCommand RestaurarMacrosPadraoCommand { get; }
    public IAsyncRelayCommand<MacroItem> TestarMacroCommand { get; }

    public void AdicionarNovoMacro()
    {
        var novo = new MacroItem
        {
            Nome = $"Novo Macro {Macros.Count + 1}",
            Descricao = "Pressione a tecla configurada para executar a sequência",
            TeclaGatilho = "X",
            Ativo = true
        };
        novo.Acoes.Add(new MacroAction { Tipo = MacroActionType.PressionarESoltar, Tecla = "C", DelayMs = 20 });
        novo.Acoes.Add(new MacroAction { Tipo = MacroActionType.AguardarDelay, DelayMs = 30 });
        novo.Acoes.Add(new MacroAction { Tipo = MacroActionType.CliqueMouseEsquerdo, DelayMs = 20 });

        Macros.Add(novo);
        MacroSelecionado = novo;
        _macroEngine.SalvarMacros();
        StatusTexto = $"✓ Macro '{novo.Nome}' criado!";
    }

    public void RemoverMacro(MacroItem? macro)
    {
        var m = macro ?? MacroSelecionado;
        if (m != null)
        {
            Macros.Remove(m);
            MacroSelecionado = Macros.Count > 0 ? Macros[0] : null;
            _macroEngine.SalvarMacros();
            StatusTexto = $"Macro '{m.Nome}' removido.";
        }
    }

    public void AdicionarPassoTecla()
    {
        if (MacroSelecionado != null)
        {
            MacroSelecionado.Acoes.Add(new MacroAction
            {
                Tipo = MacroActionType.PressionarESoltar,
                Tecla = "C",
                DelayMs = 20
            });
            _macroEngine.SalvarMacros();
        }
    }

    public void AdicionarPassoDelay()
    {
        if (MacroSelecionado != null)
        {
            MacroSelecionado.Acoes.Add(new MacroAction
            {
                Tipo = MacroActionType.AguardarDelay,
                DelayMs = 30
            });
            _macroEngine.SalvarMacros();
        }
    }

    public void AdicionarPassoClique(string? tipo)
    {
        if (MacroSelecionado != null)
        {
            var actionType = (tipo?.ToLowerInvariant() == "direito") 
                ? MacroActionType.CliqueMouseDireito 
                : MacroActionType.CliqueMouseEsquerdo;

            MacroSelecionado.Acoes.Add(new MacroAction
            {
                Tipo = actionType,
                DelayMs = 20
            });
            _macroEngine.SalvarMacros();
        }
    }

    public void RemoverPasso(MacroAction? passo)
    {
        if (MacroSelecionado != null && passo != null)
        {
            MacroSelecionado.Acoes.Remove(passo);
            _macroEngine.SalvarMacros();
        }
    }

    public void SalvarMacros()
    {
        _macroEngine.SalvarMacros();
        StatusTexto = "✓ Macros salvos com sucesso!";
    }

    public void RestaurarMacrosPadrao()
    {
        _macroEngine.SalvarMacros();
        StatusTexto = "✓ Presets de macros atualizados.";
    }

    public async Task TestarMacroAsync(MacroItem? macro)
    {
        var m = macro ?? MacroSelecionado;
        if (m != null)
        {
            if (!IsProActivated)
            {
                AbrirAtivacao();
                return;
            }

            StatusTexto = $"Executando teste do macro '{m.Nome}'...";
            await _macroEngine.ExecutarMacroAsync(m);
            StatusTexto = $"✓ Teste do macro '{m.Nome}' concluído!";
        }
    }

    #endregion

    #region Sistema de Licença PRO

    public bool IsProActivated => LicenseManager.IsProActivated;
    public string StatusLicencaTexto => IsProActivated ? "👑 DLUZ SENSI PRO ATIVADO" : "🔓 VERSÃO FREE";
    public string StatusLicencaCor => IsProActivated ? "#38EF7D" : "#FF9F43";

    public IRelayCommand AbrirAtivacaoCommand { get; }
    public IRelayCommand ComprarProCommand { get; }

    public void AbrirAtivacao()
    {
        var win = new ActivationWindow(this);
        win.Owner = Application.Current?.MainWindow;
        win.ShowDialog();
    }

    public void ComprarPro()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://loja.dluz.com.br/produto/dluz-sensi-bs-pro/",
                UseShellExecute = true
            });
        }
        catch { }
    }

    public void AtualizarStatusLicenca()
    {
        LicenseManager.ResetarCache();
        OnPropertyChanged(nameof(IsProActivated));
        OnPropertyChanged(nameof(StatusLicencaTexto));
        OnPropertyChanged(nameof(StatusLicencaCor));
    }

    #endregion

    #region Sistema de Atualizações Automáticas (GitHub Releases)

    private UpdateInfo _infoAtualizacao = new();
    public UpdateInfo InfoAtualizacao
    {
        get => _infoAtualizacao;
        set => SetProperty(ref _infoAtualizacao, value);
    }

    public IRelayCommand VerificarAtualizacoesCommand { get; }
    public IRelayCommand BaixarAtualizacaoCommand { get; }

    public async Task VerificarAtualizacoesAsync()
    {
        try
        {
            var info = await UpdateService.VerificarAtualizacaoAsync();
            InfoAtualizacao = info;
            if (info.TemAtualizacao)
            {
                StatusTexto = $"🚀 Nova versão v{info.NovaVersao} disponível no GitHub!";
            }
            else
            {
                StatusTexto = $"✓ DLuz Sensi BS v{UpdateService.VersaoAtual.ToString(3)} está atualizado!";
            }
        }
        catch { }
    }

    public void BaixarAtualizacao()
    {
        if (!string.IsNullOrEmpty(InfoAtualizacao.UrlDownload))
        {
            UpdateService.AbrirLinkDownload(InfoAtualizacao.UrlDownload);
        }
        else
        {
            UpdateService.AbrirLinkDownload("https://github.com/dluzgames/DLuzSensiBS/releases");
        }
    }

    #endregion
}
