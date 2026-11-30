using System.ComponentModel;
using System.Windows.Automation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Prints.Core.Captura;
using Prints.Core.Configuracao;
using Prints.Core.Imagem;
using Prints.Core.Nomes;
using Prints.Core.Servicos;

namespace Prints.Editor;

/// <summary>
/// Editor do print. Nesta fase: pré-visualização e barra de salvar (nome, pasta, formato, salvar, copiar).
/// As ferramentas de marcação entram na fase D.
/// </summary>
public partial class JanelaEditor : Window
{
    private const string EscolherOutra = "\u0000outra";

    private readonly ResultadoCaptura _captura;
    private readonly ISettingsService _configuracoes;
    private readonly IFolderService _pastas;
    private readonly IFileNamingService _nomes;
    private readonly ISaveService _salvar;
    private readonly IClipboardService _areaTransferencia;
    private readonly ITrayService _bandeja;
    private readonly IMensagens _mensagens;
    private readonly ILog _log;

    private readonly bool _padraoUsaRotulo;
    private string _nomeAutomatico = "";
    private bool _alterandoNome;
    private bool _nomeEditado;
    private bool _salvo;
    private bool _ocupado;
    private string _pastaEscolhida;

    public JanelaEditor(ResultadoCaptura captura, ISettingsService configuracoes, IFolderService pastas, IFileNamingService nomes,
                        ISaveService salvar, IClipboardService areaTransferencia, ITrayService bandeja, IMensagens mensagens,
                        ILog log, IAparencia aparencia)
    {
        _captura = captura;
        _configuracoes = configuracoes;
        _pastas = pastas;
        _nomes = nomes;
        _salvar = salvar;
        _areaTransferencia = areaTransferencia;
        _bandeja = bandeja;
        _mensagens = mensagens;
        _log = log;
        InitializeComponent();
        SourceInitialized += (_, _) => aparencia.AplicarNaJanela(this);

        var icone = Application.Current?.MainWindow?.Icon ?? Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.Icon is not null)?.Icon;
        if (icone is not null) Icon = icone;

        Title = $"Prints - {captura.Imagem.Largura} x {captura.Imagem.Altura}";
        Previa.Source = ConversorImagem.ParaBitmap(captura.Imagem);
        // Imagem em tamanho real (pixels físicos), reduzida só se não couber.
        Loaded += (_, _) =>
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            Previa.Width = captura.Imagem.Largura / dpi.DpiScaleX;
            Previa.Height = captura.Imagem.Altura / dpi.DpiScaleY;
        };
        DpiChanged += (_, e) =>
        {
            Previa.Width = captura.Imagem.Largura / e.NewDpi.DpiScaleX;
            Previa.Height = captura.Imagem.Altura / e.NewDpi.DpiScaleY;
        };

        var c = configuracoes.Atual;
        _padraoUsaRotulo = c.PadraoNome.Contains("{rotulo}", StringComparison.OrdinalIgnoreCase);
        SeletorFormato.SelectedIndex = c.Formato == FormatoImagem.Jpg ? 1 : 0;
        _pastaEscolhida = pastas.PastaInicial();
        PreencherPastas();
        AtualizarNomeAutomatico(preencherCampo: true);

        CampoNome.TextChanged += (_, _) =>
        {
            if (!_alterandoNome) _nomeEditado = true;
            AtualizarPrevia();
        };
        SeletorFormato.SelectionChanged += (_, _) => AtualizarPrevia();

        if (captura.ProvavelmenteBloqueada)
            MostrarAviso("A imagem saiu toda preta. Alguns aplicativos (como vídeos protegidos) bloqueiam a captura. Confira antes de salvar.", erro: false);

        PreviewKeyDown += AoTeclar;
        Loaded += (_, _) =>
        {
            CampoNome.Focus();
            CampoNome.SelectAll();
        };
    }

    private string Extensao => SeletorFormato.SelectedIndex == 1 ? ".jpg" : ".png";

    // ----- Nome -----

    private ContextoNome Contexto(string rotulo = "") => new()
    {
        Momento = _captura.Momento,
        App = _captura.App,
        Monitor = _captura.Monitor,
        Rotulo = rotulo,
    };

    private void AtualizarNomeAutomatico(bool preencherCampo)
    {
        var destino = _pastas.PastaDestino(_pastaEscolhida, _captura.Momento);
        _nomeAutomatico = _nomes.GerarNome(Contexto(), destino);
        if (preencherCampo && !_nomeEditado)
        {
            _alterandoNome = true;
            // Com {rotulo} no padrão, o campo recebe só o rótulo; senão, o nome inteiro já preenchido.
            CampoNome.Text = _padraoUsaRotulo ? "" : _nomeAutomatico;
            _alterandoNome = false;
        }
        AtualizarPrevia();
    }

    private string NomeFinal()
    {
        var digitado = CampoNome.Text.Trim();
        if (_padraoUsaRotulo)
        {
            return digitado.Length == 0
                ? _nomeAutomatico
                : _nomes.GerarNome(Contexto(digitado), _pastas.PastaDestino(_pastaEscolhida, _captura.Momento));
        }
        return digitado.Length == 0 ? _nomeAutomatico : NomesDeArquivo.Higienizar(digitado);
    }

    private void AtualizarPrevia()
    {
        if (TextoPrevia is null) return;
        var destino = _pastas.PastaDestino(_pastaEscolhida, _captura.Momento);
        TextoPrevia.Text = (_padraoUsaRotulo ? "Rótulo opcional. " : "") + $"Será salvo como: {Path.Combine(destino, NomeFinal() + Extensao)}";
    }

    // ----- Pastas -----

    private void PreencherPastas()
    {
        SeletorPasta.SelectionChanged -= AoTrocarPasta;
        SeletorPasta.Items.Clear();
        var opcoes = _pastas.Opcoes().ToList();
        if (!opcoes.Any(o => MesmaPasta(o.Caminho, _pastaEscolhida)))
            opcoes.Insert(0, new OpcaoPasta(TipoOpcaoPasta.Recente, _pastaEscolhida, NomeCurto(_pastaEscolhida)));

        foreach (var grupo in opcoes)
        {
            var texto = grupo.Tipo switch
            {
                TipoOpcaoPasta.Favorita when grupo.AtalhoNumerico is { } n => $"★ {grupo.Texto}   (Alt+{n})",
                TipoOpcaoPasta.Favorita => $"★ {grupo.Texto}",
                TipoOpcaoPasta.Recente => $"🕘 {grupo.Texto}",
                _ => grupo.Texto,
            };
            var item = new ComboBoxItem { Content = texto, Tag = grupo, ToolTip = grupo.Caminho };
            AutomationProperties.SetName(item, $"{grupo.Texto}, {grupo.Caminho}");
            SeletorPasta.Items.Add(item);
            if (MesmaPasta(grupo.Caminho, _pastaEscolhida) && SeletorPasta.SelectedItem is null) SeletorPasta.SelectedItem = item;
        }
        SeletorPasta.Items.Add(new Separator());
        SeletorPasta.Items.Add(new ComboBoxItem { Content = "Escolher outra pasta...", Tag = EscolherOutra });
        SeletorPasta.SelectionChanged += AoTrocarPasta;
    }

    private void AoTrocarPasta(object sender, SelectionChangedEventArgs e)
    {
        if (SeletorPasta.SelectedItem is not ComboBoxItem item) return;
        if (item.Tag is OpcaoPasta opcao)
        {
            _pastaEscolhida = opcao.Caminho;
            AtualizarNomeAutomatico(preencherCampo: true);
        }
        else if (Equals(item.Tag, EscolherOutra))
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (EscolherPasta() is { } pasta) _pastaEscolhida = pasta;
                PreencherPastas();
                AtualizarNomeAutomatico(preencherCampo: true);
            });
        }
    }

    private string? EscolherPasta()
    {
        var dialogo = new OpenFolderDialog { Title = "Escolha onde salvar o print", InitialDirectory = _pastaEscolhida };
        return dialogo.ShowDialog(this) == true ? dialogo.FolderName : null;
    }

    private void SelecionarFavorita(int numero)
    {
        foreach (var item in SeletorPasta.Items.OfType<ComboBoxItem>())
        {
            if (item.Tag is OpcaoPasta { AtalhoNumerico: var n } && n == numero)
            {
                SeletorPasta.SelectedItem = item;
                return;
            }
        }
    }

    private static bool MesmaPasta(string a, string b) =>
        string.Equals(a.Trim().TrimEnd('\\', '/'), b.Trim().TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    private static string NomeCurto(string caminho)
    {
        var nome = Path.GetFileName(caminho.TrimEnd('\\', '/'));
        return string.IsNullOrEmpty(nome) ? caminho : nome;
    }

    // ----- Ações -----

    private async void AoSalvar(object sender, RoutedEventArgs e) => await SalvarAsync(copiar: false);
    private async void AoSalvarECopiar(object sender, RoutedEventArgs e) => await SalvarAsync(copiar: true);
    private void AoCopiar(object sender, RoutedEventArgs e) => Copiar();
    private void AoDescartar(object sender, RoutedEventArgs e) => Descartar();

    private void AoAbrirMais(object sender, RoutedEventArgs e)
    {
        BotaoMais.ContextMenu.PlacementTarget = BotaoMais;
        BotaoMais.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
        BotaoMais.ContextMenu.IsOpen = true;
    }

    private async void AoSalvarComo(object sender, RoutedEventArgs e)
    {
        var dialogo = new SaveFileDialog
        {
            Title = "Salvar print como",
            InitialDirectory = Directory.Exists(_pastaEscolhida) ? _pastaEscolhida : null,
            FileName = NomeFinal(),
            Filter = "Imagem PNG (*.png)|*.png|Imagem JPG (*.jpg)|*.jpg",
            FilterIndex = SeletorFormato.SelectedIndex + 1,
            OverwritePrompt = true,
        };
        if (dialogo.ShowDialog(this) != true) return;

        SeletorFormato.SelectedIndex = dialogo.FilterIndex == 2 ? 1 : 0;
        var pasta = Path.GetDirectoryName(dialogo.FileName)!;
        var nome = Path.GetFileNameWithoutExtension(dialogo.FileName);
        // O diálogo do Windows já confirmou a substituição, se for o caso.
        await GravarAsync(pasta, pasta, nome, copiar: false, substituirSemPerguntar: File.Exists(dialogo.FileName));
    }

    private async Task SalvarAsync(bool copiar)
    {
        var destino = _pastas.PastaDestino(_pastaEscolhida, _captura.Momento);
        await GravarAsync(_pastaEscolhida, destino, NomeFinal(), copiar, substituirSemPerguntar: false);
    }

    private async Task GravarAsync(string pastaEscolhida, string destino, string nome, bool copiar, bool substituirSemPerguntar)
    {
        if (_ocupado) return;
        _ocupado = true;
        BotaoSalvar.IsEnabled = false;
        Cursor = Cursors.Wait;
        try
        {
            var imagem = ImagemFinal();
            var jpg = Extensao == ".jpg";
            var qualidade = _configuracoes.Atual.QualidadeJpg;
            var bytes = await Task.Run(() => jpg ? ConversorImagem.CodificarJpg(imagem, qualidade) : ConversorImagem.CodificarPng(imagem));

            Func<string, DecisaoArquivoExistente> perguntar = substituirSemPerguntar
                ? _ => DecisaoArquivoExistente.Substituir
                : caminho => Dispatcher.Invoke(() => PerguntarSeExiste(caminho));
            var resultado = await _salvar.SalvarAsync(bytes, destino, nome, Extensao, perguntar);

            if (!resultado.Sucesso)
            {
                if (resultado.Erro != TipoErroSalvar.Cancelado) MostrarAviso(resultado.Mensagem, erro: true);
                return;
            }

            _salvo = true;
            _pastas.RegistrarUso(pastaEscolhida);
            if (copiar) Copiar(silencioso: true);
            _bandeja.Notificar(copiar ? "Print salvo e copiado" : "Print salvo", resultado.Caminho!);

            if (_configuracoes.Atual.EnterFechaEditor) Close();
            else MostrarAviso($"Salvo em {resultado.Caminho}", erro: false);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or NotSupportedException or OutOfMemoryException)
        {
            _log.Erro("Falha ao preparar a imagem para salvar.", ex);
            MostrarAviso("Não foi possível preparar a imagem para salvar. A imagem continua aberta; tente copiar para a área de transferência.", erro: true);
        }
        finally
        {
            _ocupado = false;
            BotaoSalvar.IsEnabled = true;
            Cursor = null;
        }
    }

    private DecisaoArquivoExistente PerguntarSeExiste(string caminho)
    {
        var resposta = MessageBox.Show(this,
            $"Já existe um arquivo com este nome:\n{caminho}\n\nSim: substituir o arquivo existente\nNão: salvar com outro número, sem apagar nada\nCancelar: voltar ao editor",
            "Arquivo já existe", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.No);
        return resposta switch
        {
            MessageBoxResult.Yes => DecisaoArquivoExistente.Substituir,
            MessageBoxResult.No => DecisaoArquivoExistente.Numerar,
            _ => DecisaoArquivoExistente.Cancelar,
        };
    }

    private void Copiar(bool silencioso = false)
    {
        try
        {
            _areaTransferencia.CopiarImagem(ImagemFinal());
            if (!silencioso)
            {
                _bandeja.Notificar("Print copiado", "Cole com Ctrl+V no app que quiser.");
                MostrarAviso("Imagem copiada para a área de transferência.", erro: false);
            }
        }
        catch (InvalidOperationException ex)
        {
            MostrarAviso(ex.Message, erro: true);
        }
    }

    /// <summary>A imagem que sai do editor. Na fase D, com marcações e borrões aplicados.</summary>
    private ImagemBgra ImagemFinal() => _captura.Imagem;

    private void Descartar()
    {
        if (!_salvo && !_mensagens.Confirmar("Descartar print", "Fechar sem salvar? O print será perdido.")) return;
        _salvo = true; // já confirmado
        Close();
    }

    private void MostrarAviso(string texto, bool erro)
    {
        TextoAviso.Text = texto;
        Aviso.Background = new SolidColorBrush(erro ? Color.FromRgb(0xFD, 0xE7, 0xE9) : Color.FromRgb(0xFF, 0xF4, 0xCE));
        Aviso.BorderBrush = new SolidColorBrush(erro ? Color.FromRgb(0xC4, 0x2B, 0x1C) : Color.FromRgb(0xE0, 0xC0, 0x60));
        AcoesAviso.Visibility = erro ? Visibility.Visible : Visibility.Collapsed;
        Aviso.Visibility = Visibility.Visible;
        AutomationProperties.SetLiveSetting(TextoAviso, AutomationLiveSetting.Assertive);
    }

    // ----- Teclado -----

    private async void AoTeclar(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;

        if (tecla == Key.Enter && mods == ModifierKeys.None && !SeletorPasta.IsDropDownOpen && !SeletorFormato.IsDropDownOpen
            && Keyboard.FocusedElement is not Button)
        {
            e.Handled = true;
            await SalvarAsync(copiar: false);
        }
        else if (tecla == Key.S && mods == ModifierKeys.Control)
        {
            e.Handled = true;
            await SalvarAsync(copiar: false);
        }
        else if (tecla == Key.S && mods == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            e.Handled = true;
            await SalvarAsync(copiar: true);
        }
        else if (tecla == Key.C && mods == ModifierKeys.Control)
        {
            // Ctrl+C copia a imagem, mesmo com o foco no campo de nome.
            e.Handled = true;
            Copiar();
        }
        else if (mods == ModifierKeys.Alt && tecla is >= Key.D1 and <= Key.D9)
        {
            e.Handled = true;
            SelecionarFavorita(tecla - Key.D0);
        }
        else if (mods == ModifierKeys.Alt && tecla is >= Key.NumPad1 and <= Key.NumPad9)
        {
            e.Handled = true;
            SelecionarFavorita(tecla - Key.NumPad0);
        }
        else if (tecla == Key.Escape && mods == ModifierKeys.None && !SeletorPasta.IsDropDownOpen && !SeletorFormato.IsDropDownOpen)
        {
            e.Handled = true;
            Descartar();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_salvo && !_mensagens.Confirmar("Descartar print", "Fechar sem salvar? O print será perdido."))
            e.Cancel = true;
    }
}
