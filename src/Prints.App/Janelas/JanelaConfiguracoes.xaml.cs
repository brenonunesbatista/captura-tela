using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Prints.App.Servicos;
using Prints.Armazenamento;
using Prints.Core.Configuracao;
using Prints.Core.Modulos;
using Prints.Core.Servicos;

namespace Prints.App.Janelas;

public partial class JanelaConfiguracoes : Window
{
    private readonly ISettingsService _configuracoes;
    private readonly ServicoInicioComWindows _inicio;
    private readonly IMensagens _mensagens;
    private readonly ILog _log;

    public JanelaConfiguracoes(ISettingsService configuracoes, ServicoInicioComWindows inicio, RegistroModulos modulos,
                               ServicoTema tema, IMensagens mensagens, ILog log)
    {
        _configuracoes = configuracoes;
        _inicio = inicio;
        _mensagens = mensagens;
        _log = log;
        InitializeComponent();
        SourceInitialized += (_, _) => tema.AplicarNaJanela(this);

        // Cada módulo pode trazer sua própria aba.
        foreach (var modulo in modulos.Modulos)
        {
            if (modulo.CriarPaginaConfiguracoes() is UIElement pagina)
                Abas.Items.Add(new TabItem { Header = modulo.Nome, Content = pagina });
        }

        Carregar(configuracoes.Atual);
    }

    private void Carregar(Configuracoes c)
    {
        FecharMinimiza.IsChecked = c.FecharMinimizaParaBandeja;
        IniciarComWindows.IsChecked = c.IniciarComWindows;
        IniciarMinimizado.IsChecked = c.IniciarMinimizado;
        Tema.SelectedIndex = (int)c.Tema;

        PastaPadrao.Text = string.IsNullOrWhiteSpace(c.PastaPadrao) ? CaminhosApp.PastaPadraoDosPrints() : c.PastaPadrao;
        LembrarUltimaPasta.IsChecked = c.LembrarUltimaPasta;
        SubpastaPorData.IsChecked = c.SubpastaPorData;
        PadraoNome.Text = c.PadraoNome;
        DigitosContador.SelectedIndex = c.DigitosContador - 1;
        QuandoExiste.SelectedIndex = (int)c.QuandoArquivoExiste;

        Formato.SelectedIndex = (int)c.Formato;
        QualidadeJpg.Value = c.QualidadeJpg;
        EnterFecha.IsChecked = c.EnterFechaEditor;
        AvisarSemBorrao.IsChecked = c.AvisarSemBorrao;
        HistoricoCopiados.IsChecked = c.HistoricoIncluiCopiados;

        Atraso.SelectedItem = Atraso.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == c.AtrasoSegundos.ToString())
                              ?? Atraso.Items[0];
        IncluirCursor.IsChecked = c.IncluirCursor;
    }

    private void AoEscolherPasta(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFolderDialog { Title = "Escolha a pasta padrão dos prints", InitialDirectory = PastaPadrao.Text };
        if (dialogo.ShowDialog(this) == true) PastaPadrao.Text = dialogo.FolderName;
    }

    private void AoSalvar(object sender, RoutedEventArgs e)
    {
        var anterior = _configuracoes.Atual;
        var c = ServicoConfiguracoes.Clonar(anterior);

        c.FecharMinimizaParaBandeja = FecharMinimiza.IsChecked == true;
        c.IniciarComWindows = IniciarComWindows.IsChecked == true;
        c.IniciarMinimizado = IniciarMinimizado.IsChecked == true;
        c.Tema = (TemaApp)Math.Max(0, Tema.SelectedIndex);

        var pasta = PastaPadrao.Text.Trim();
        c.PastaPadrao = string.Equals(pasta, CaminhosApp.PastaPadraoDosPrints(), StringComparison.OrdinalIgnoreCase) ? "" : pasta;
        c.LembrarUltimaPasta = LembrarUltimaPasta.IsChecked == true;
        c.SubpastaPorData = SubpastaPorData.IsChecked == true;
        c.PadraoNome = PadraoNome.Text.Trim();
        c.DigitosContador = DigitosContador.SelectedIndex + 1;
        c.QuandoArquivoExiste = (QuandoArquivoExiste)Math.Max(0, QuandoExiste.SelectedIndex);

        c.Formato = (FormatoImagem)Math.Max(0, Formato.SelectedIndex);
        c.QualidadeJpg = (int)QualidadeJpg.Value;
        c.EnterFechaEditor = EnterFecha.IsChecked == true;
        c.AvisarSemBorrao = AvisarSemBorrao.IsChecked == true;
        c.HistoricoIncluiCopiados = HistoricoCopiados.IsChecked == true;

        c.AtrasoSegundos = Atraso.SelectedItem is ComboBoxItem { Tag: string s } && int.TryParse(s, out var seg) ? seg : 3;
        c.IncluirCursor = IncluirCursor.IsChecked == true;

        try
        {
            if (c.IniciarComWindows != anterior.IniciarComWindows) _inicio.Aplicar(c.IniciarComWindows);
            _configuracoes.Substituir(c);
            Close();
        }
        catch (Exception ex) when (ex is ErroDeArmazenamento or InvalidOperationException)
        {
            _log.Erro("Falha ao salvar as configurações.", ex);
            _mensagens.Erro("Configurações", ex.Message);
        }
    }
}
