using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using Prints.App.Servicos;
using Prints.Core.Modulos;
using Prints.Core.Servicos;

namespace Prints.App.Janelas;

public partial class JanelaPrincipal : Window
{
    public sealed record ItemAcao(AcaoModulo Acao, string Atalho)
    {
        public string Glifo => Acao.Glifo;
        public string Texto => Acao.Texto;
        public string Descricao => string.IsNullOrEmpty(Acao.Descricao) ? Acao.Texto : Acao.Descricao;
        public string NomeAcessivel => string.IsNullOrEmpty(Atalho) ? Acao.Texto : $"{Acao.Texto}, atalho {Atalho}";
    }

    private readonly RegistroModulos _modulos;
    private readonly ISettingsService _configuracoes;
    private readonly ControladorApp _controlador;
    private readonly IMensagens _mensagens;
    private readonly IFolderService _pastas;
    private readonly IHistoryService _historico;
    private readonly AcoesArquivo _acoes;

    public JanelaPrincipal(RegistroModulos modulos, ISettingsService configuracoes, ControladorApp controlador,
                           ServicoTema tema, IMensagens mensagens, IFolderService pastas, IHistoryService historico, AcoesArquivo acoes)
    {
        _pastas = pastas;
        _historico = historico;
        _acoes = acoes;
        _modulos = modulos;
        _configuracoes = configuracoes;
        _controlador = controlador;
        _mensagens = mensagens;
        InitializeComponent();
        SourceInitialized += (_, _) => tema.AplicarNaJanela(this);

        Atualizar();
        _configuracoes.Alterado += AoMudarConfiguracoes;
        _historico.Mudou += AoMudarConfiguracoes;
        Closed += (_, _) =>
        {
            _configuracoes.Alterado -= AoMudarConfiguracoes;
            _historico.Mudou -= AoMudarConfiguracoes;
        };
        DragOver += (_, e) =>
        {
            e.Effects = AcoesArquivo.AceitaArrasto(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (_, e) =>
        {
            if (AcoesArquivo.AceitaArrasto(e.Data)) _acoes.ReceberArrasto(e.Data);
        };
    }

    private void AoMudarConfiguracoes(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Atualizar);

    private void Atualizar()
    {
        var atalhos = _modulos.ResolverAtalhos(_configuracoes.Atual.Atalhos);
        ListaAcoes.ItemsSource = _modulos.TodasAsAcoes()
            .Where(a => a.MostrarNaJanela)
            .Select(a => new ItemAcao(a, atalhos.TryGetValue(a.Id, out var at) ? at.ParaExibicao() : ""))
            .ToList();
        TextoPasta.Text = PastaAtual();
        TextoPasta.ToolTip = TextoPasta.Text;

        // Só carrega miniaturas com a janela visível (economiza memória parado na bandeja).
        var ultimos = _historico.Itens.Where(_historico.ArquivoExiste).Take(4)
            .Select(i => new ItemUltimo(i.Caminho, $"Reabrir {i.Nome}", CarregarMiniatura(_historico.CaminhoMiniatura(i))))
            .ToList();
        ListaUltimos.ItemsSource = ultimos;
        TextoUltimos.Visibility = ultimos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private string PastaAtual() => _pastas.PastaInicial();

    public sealed record ItemUltimo(string Caminho, string NomeAcessivel, System.Windows.Media.Imaging.BitmapSource? Miniatura);

    private static System.Windows.Media.Imaging.BitmapSource? CarregarMiniatura(string caminho)
    {
        if (caminho.Length == 0 || !File.Exists(caminho)) return null;
        try
        {
            var b = new System.Windows.Media.Imaging.BitmapImage();
            b.BeginInit();
            b.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            b.UriSource = new Uri(caminho);
            b.DecodePixelHeight = 120;
            b.EndInit();
            b.Freeze();
            return b;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException)
        {
            return null;
        }
    }

    private void AoReabrirUltimo(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string caminho }) _acoes.AbrirNoEditor(caminho);
    }

    private void AoAbrirHistorico(object sender, RoutedEventArgs e) => _controlador.AbrirHistorico();

    private async void AoClicarAcao(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ItemAcao item }) await _controlador.ExecutarAsync(item.Acao);
    }

    private void AoAbrirPasta(object sender, RoutedEventArgs e)
    {
        var pasta = PastaAtual();
        try
        {
            Directory.CreateDirectory(pasta);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{pasta}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            _mensagens.Erro("Abrir pasta", $"Não foi possível abrir a pasta:\n{pasta}\n\nVerifique se ela existe e se você tem permissão de acesso.");
        }
    }

    private void AoTrocarPasta(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFolderDialog { Title = "Escolha a pasta padrão dos prints", InitialDirectory = PastaAtual() };
        if (dialogo.ShowDialog(this) == true)
            _configuracoes.Atualizar(c => { c.PastaPadrao = dialogo.FolderName; c.UltimaPasta = dialogo.FolderName; });
    }

    private void AoAbrirConfiguracoes(object sender, RoutedEventArgs e) => _controlador.AbrirConfiguracoes();

    private void AoSair(object sender, RoutedEventArgs e) => _controlador.Sair();

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (App.Encerrando) return;
        if (_configuracoes.Atual.FecharMinimizaParaBandeja)
        {
            e.Cancel = true;
            Hide();
        }
        else
        {
            _controlador.Sair();
        }
    }
}
