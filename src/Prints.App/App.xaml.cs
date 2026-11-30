using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Prints.App.Janelas;
using Prints.App.Servicos;
using Prints.Armazenamento;
using Prints.Captura;
using Prints.Editor;
using Prints.Core.Modulos;
using Prints.Core.Servicos;

namespace Prints.App;

public partial class App : Application
{
    private InstanciaUnica? _instancia;
    private ServiceProvider? _servicos;

    /// <summary>Verdadeiro quando o app está saindo de fato (fechar a janela não deve só escondê-la).</summary>
    public static bool Encerrando { get; private set; }

    internal static void MarcarEncerrando() => Encerrando = true;

    /// <summary>
    /// Módulos do app. Para acrescentar uma funcionalidade nova (ex.: gravação de tela),
    /// crie o projeto do módulo, implemente <see cref="IModulo"/> e adicione uma linha aqui.
    /// </summary>
    private static IEnumerable<IModulo> CriarModulos() =>
    [
        new ModuloCaptura(),
    ];

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instancia = InstanciaUnica.Assumir(() => Dispatcher.BeginInvoke(MostrarJanelaPrincipal));
        if (_instancia is null)
        {
            // Já existe um Prints aberto; ele foi avisado para aparecer.
            Encerrando = true;
            Shutdown();
            return;
        }

        var caminhos = new CaminhosApp();
        var log = new LogArquivo(caminhos);
        log.Info($"Iniciando Prints {typeof(App).Assembly.GetName().Version}.");
        RegistrarTratamentoDeErros(log);

        var registro = new RegistroModulos();
        var colecao = new ServiceCollection()
            .AddSingleton(caminhos)
            .AddSingleton<ILog>(log)
            .AddSingleton<ISettingsService, ServicoConfiguracoes>()
            .AddSingleton<IMensagens, Mensagens>()
            .AddSingleton(registro)
            .AddSingleton<ServicoTema>()
            .AddSingleton<IAparencia>(s => s.GetRequiredService<ServicoTema>())
            .AddSingleton<IFolderService, ServicoPastas>()
            .AddSingleton<IFileNamingService, ServicoNomes>()
            .AddSingleton<ISaveService, ServicoSalvar>()
            .AddSingleton<IClipboardService, ServicoAreaTransferencia>()
            .AddSingleton<IEditorService, ServicoEditor>()
            .AddSingleton<IHistoryService, ServicoHistorico>()
            .AddSingleton<AcoesArquivo>()
            .AddSingleton<IAcoesArquivo>(s => s.GetRequiredService<AcoesArquivo>())
            .AddSingleton<INotificacaoService, ServicoNotificacao>()
            .AddSingleton<ServicoAtalhos>()
            .AddSingleton<IHotkeyService>(s => s.GetRequiredService<ServicoAtalhos>())
            .AddSingleton<ServicoInicioComWindows>()
            .AddSingleton<ControladorApp>()
            .AddSingleton<ServicoBandeja>()
            .AddSingleton<ITrayService>(s => s.GetRequiredService<ServicoBandeja>())
            .AddTransient<JanelaPrincipal>()
            .AddTransient<JanelaConfiguracoes>()
            .AddTransient<JanelaHistorico>();

        var modulos = CriarModulos().ToList();
        foreach (var modulo in modulos)
        {
            registro.Adicionar(modulo);
            modulo.RegistrarServicos(colecao);
        }

        _servicos = colecao.BuildServiceProvider();
        foreach (var modulo in modulos) modulo.Inicializar(_servicos);

        _servicos.GetRequiredService<ServicoTema>().Aplicar();
        var bandeja = _servicos.GetRequiredService<ServicoBandeja>();
        AvisarAtalhosEmConflito(_servicos.GetRequiredService<ServicoAtalhos>().RegistrarTodos(), registro, bandeja);

        RegistrarMedicoes(log);

        var configuracoes = _servicos.GetRequiredService<ISettingsService>().Atual;
        var pelaInicializacaoDoWindows = e.Args.Contains(ServicoInicioComWindows.ArgumentoBandeja, StringComparer.OrdinalIgnoreCase);
        if (!(pelaInicializacaoDoWindows && configuracoes.IniciarMinimizado))
            MostrarJanelaPrincipal();
    }

    private static void AvisarAtalhosEmConflito(IReadOnlyList<(string AcaoId, Prints.Core.Atalhos.Atalho Atalho)> falhas,
                                                RegistroModulos registro, ITrayService bandeja)
    {
        if (falhas.Count == 0) return;
        var nomes = registro.TodasAsAcoes().ToDictionary(a => a.Id, a => a.Texto, StringComparer.OrdinalIgnoreCase);
        var lista = string.Join(", ", falhas.Select(f => $"{f.Atalho.ParaExibicao()} ({nomes.GetValueOrDefault(f.AcaoId, f.AcaoId)})"));
        bandeja.Notificar("Atalho em uso por outro programa", $"{lista}. Troque em Configurações > Atalhos.");
    }

    /// <summary>Tempo de abertura e memória (sem dados pessoais), para o relatório de desempenho.</summary>
    public static TimeSpan TempoDeAbertura { get; private set; }

    private void RegistrarMedicoes(ILog log)
    {
        using var processo = System.Diagnostics.Process.GetCurrentProcess();
        TempoDeAbertura = DateTime.Now - processo.StartTime;
        log.Info($"Pronto em {TempoDeAbertura.TotalMilliseconds:0} ms.");
        // Memória em repouso: medida alguns segundos depois, com o app parado na bandeja.
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            log.Info($"Memória após 20 s: {Diagnostico.Resumo()}");
        };
        timer.Start();
    }

    private void MostrarJanelaPrincipal() => _servicos?.GetRequiredService<ControladorApp>().MostrarJanelaPrincipal();

    private void RegistrarTratamentoDeErros(ILog log)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            log.Erro("Erro não tratado na interface.", args.Exception);
            MessageBox.Show(
                "Aconteceu um erro inesperado. O Prints continua aberto.\n\n" +
                "Se o problema se repetir, envie o arquivo de log da pasta %LOCALAPPDATA%\\Prints\\logs para quem cuida do app.",
                "Prints", MessageBoxButton.OK, MessageBoxImage.Warning);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            log.Erro("Erro fatal.", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            log.Erro("Erro em tarefa em segundo plano.", args.Exception);
            args.SetObserved();
        };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Encerrando = true;
        _servicos?.Dispose();
        _instancia?.Dispose();
        base.OnExit(e);
    }
}
