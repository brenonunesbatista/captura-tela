using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using Prints.App.Servicos;
using Prints.Armazenamento;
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

    public JanelaPrincipal(RegistroModulos modulos, ISettingsService configuracoes, ControladorApp controlador,
                           ServicoTema tema, IMensagens mensagens)
    {
        _modulos = modulos;
        _configuracoes = configuracoes;
        _controlador = controlador;
        _mensagens = mensagens;
        InitializeComponent();
        SourceInitialized += (_, _) => tema.AplicarNaJanela(this);

        Atualizar();
        _configuracoes.Alterado += AoMudarConfiguracoes;
        Closed += (_, _) => _configuracoes.Alterado -= AoMudarConfiguracoes;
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
    }

    private string PastaAtual()
    {
        var c = _configuracoes.Atual;
        if (c.LembrarUltimaPasta && !string.IsNullOrWhiteSpace(c.UltimaPasta)) return c.UltimaPasta;
        return string.IsNullOrWhiteSpace(c.PastaPadrao) ? CaminhosApp.PastaPadraoDosPrints() : c.PastaPadrao;
    }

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
