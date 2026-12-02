using System.ComponentModel;
using System.Windows.Automation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Prints.Core.Anotacoes;
using Prints.Core.Captura;
using Prints.Core.Configuracao;
using Prints.Core.Imagem;
using Prints.Core.Nomes;
using Prints.Core.Servicos;

namespace Prints.Editor;

/// <summary>
/// Editor do print: ferramentas de marcação (objetos editáveis até exportar), zoom, recorte,
/// desfazer/refazer e a barra de salvar. A imagem que sai é sempre a exportada (mosaicos e tarjas
/// aplicados nos pixels, marcações por cima).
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
    private readonly INotificacaoService _avisos;
    private readonly IHistoryService _historico;
    private readonly IMensagens _mensagens;
    private readonly ILog _log;

    private readonly bool _padraoUsaRotulo;
    private string _nomeAutomatico = "";
    private bool _alterandoNome;
    private bool _nomeEditado;
    private bool _salvo;
    private bool _ocupado;
    private string _pastaEscolhida;

    private readonly DocumentoAnotacoes _doc;
    private readonly TelaEdicao _tela;
    private TextBox? _editorTexto;
    private Texto? _textoEmEdicao;
    private double _zoom = 1; // pixels da imagem por pixel físico da tela
    private bool _avisoDadosAceito;
    private bool _espacoPressionado;
    private Point? _inicioPan;
    private Point _offsetPan;

    public JanelaEditor(ResultadoCaptura captura, ISettingsService configuracoes, IFolderService pastas, IFileNamingService nomes,
                        ISaveService salvar, IClipboardService areaTransferencia, INotificacaoService avisos, IHistoryService historico, IMensagens mensagens,
                        ILog log, IAparencia aparencia)
    {
        _captura = captura;
        _configuracoes = configuracoes;
        _pastas = pastas;
        _nomes = nomes;
        _salvar = salvar;
        _areaTransferencia = areaTransferencia;
        _avisos = avisos;
        _historico = historico;
        _mensagens = mensagens;
        _log = log;
        InitializeComponent();
        SourceInitialized += (_, _) => aparencia.AplicarNaJanela(this);

        var icone = Application.Current?.MainWindow?.Icon ?? Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.Icon is not null)?.Icon;
        if (icone is not null) Icon = icone;

        _doc = new DocumentoAnotacoes(captura.Imagem);
        _tela = new TelaEdicao(_doc) { Estilo = EstiloAtual };
        Folha.Children.Insert(0, _tela);
        _tela.EditarTexto += (_, t) => AbrirEditorDeTexto(t);
        _tela.FerramentaConcluida += (_, _) => FerrSelecionar.IsChecked = true;
        _tela.SelecaoMudou += (_, _) => RefletirSelecao();
        _doc.Mudou += (_, _) =>
        {
            _salvo = false;
            AtualizarTitulo();
        };
        AtualizarTitulo();
        PrepararFerramentas();
        Loaded += (_, _) => AjustarZoomInicial();
        DpiChanged += (_, _) => AplicarZoom();
        Rolagem.PreviewMouseWheel += AoRolar;
        Rolagem.PreviewMouseLeftButtonDown += AoIniciarPan;
        Rolagem.PreviewMouseMove += AoMoverPan;
        Rolagem.PreviewMouseLeftButtonUp += AoTerminarPan;
        PreviewKeyUp += (_, e) =>
        {
            if (e.Key == Key.Space && _espacoPressionado)
            {
                _espacoPressionado = false;
                Rolagem.Cursor = null;
                e.Handled = true;
            }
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
        if (!ConferirDadosPessoais()) return;
        _ocupado = true;
        BotaoSalvar.IsEnabled = false;
        Cursor = Cursors.Wait;
        try
        {
            var imagem = ImagemFinal();
            var miniatura = ConversorImagem.MiniaturaPng(imagem);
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
            if (copiar) Copiar(silencioso: true, imagem);
            var item = _historico.RegistrarSalvo(resultado.Caminho!, imagem.Largura, imagem.Altura, miniatura);
            _avisos.PrintSalvo(item, copiar);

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

    private void Copiar(bool silencioso = false, ImagemBgra? jaExportada = null)
    {
        if (!silencioso && !ConferirDadosPessoais()) return;
        try
        {
            var imagem = jaExportada ?? ImagemFinal();
            _areaTransferencia.CopiarImagem(imagem);
            if (!silencioso)
            {
                _avisos.Informar("Print copiado", "Cole com Ctrl+V no app que quiser.");
                MostrarAviso("Imagem copiada para a área de transferência.", erro: false);
                if (_configuracoes.Atual.HistoricoIncluiCopiados && !_salvo)
                    _historico.RegistrarCopiado(ConversorImagem.CodificarPng(imagem), imagem.Largura, imagem.Altura, ConversorImagem.MiniaturaPng(imagem));
            }
        }
        catch (InvalidOperationException ex)
        {
            MostrarAviso(ex.Message, erro: true);
        }
    }

    /// <summary>A imagem que sai do editor: mosaicos e tarjas nos pixels, marcações por cima, recorte aplicado.</summary>
    private ImagemBgra ImagemFinal()
    {
        ConfirmarTexto();
        return ExportadorImagem.Exportar(_doc);
    }

    /// <summary>
    /// "Revise se há dados pessoais": aviso antes de salvar ou copiar um print sem nenhum borrão
    /// nem tarja. Pode ser desligado. Devolve falso se a pessoa quiser voltar e borrar.
    /// </summary>
    private bool ConferirDadosPessoais()
    {
        ConfirmarTexto();
        if (_avisoDadosAceito || _doc.TemBorrao || !_configuracoes.Atual.AvisarSemBorrao) return true;
        var aviso = new JanelaAvisoDados { Owner = this };
        if (aviso.ShowDialog() != true)
        {
            FerrBorrar.IsChecked = true;
            _tela.Focus();
            return false;
        }
        _avisoDadosAceito = true;
        if (aviso.NaoMostrarMais) _configuracoes.Atualizar(c => c.AvisarSemBorrao = false);
        return true;
    }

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
        var foco = Keyboard.FocusedElement;

        // Na caixa de texto de uma marcação, só os atalhos de salvar e copiar valem; o resto é digitação.
        if (_editorTexto is not null && ReferenceEquals(foco, _editorTexto))
        {
            if (tecla == Key.S && mods.HasFlag(ModifierKeys.Control))
            {
                e.Handled = true;
                await SalvarAsync(copiar: mods.HasFlag(ModifierKeys.Shift));
            }
            return;
        }

        var digitando = foco is TextBox;
        var listaAberta = SeletorPasta.IsDropDownOpen || SeletorFormato.IsDropDownOpen || SeletorEspessura.IsDropDownOpen || SeletorFonte.IsDropDownOpen;

        if (tecla == Key.Enter && mods == ModifierKeys.None && !listaAberta && foco is not Button)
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
        else if (tecla == Key.Z && mods == ModifierKeys.Control)
        {
            e.Handled = true;
            _doc.Desfazer();
        }
        else if ((tecla == Key.Y && mods == ModifierKeys.Control) || (tecla == Key.Z && mods == (ModifierKeys.Control | ModifierKeys.Shift)))
        {
            e.Handled = true;
            _doc.Refazer();
        }
        else if (mods == ModifierKeys.Control && tecla is Key.D0 or Key.NumPad0)
        {
            e.Handled = true;
            AjustarZoom();
        }
        else if (mods == ModifierKeys.Control && tecla is Key.D1 or Key.NumPad1)
        {
            e.Handled = true;
            DefinirZoom(1);
        }
        else if (mods == ModifierKeys.Control && tecla is Key.OemPlus or Key.Add)
        {
            e.Handled = true;
            DefinirZoom(_zoom * 1.25);
        }
        else if (mods == ModifierKeys.Control && tecla is Key.OemMinus or Key.Subtract)
        {
            e.Handled = true;
            DefinirZoom(_zoom / 1.25);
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
        else if (tecla == Key.Escape && mods == ModifierKeys.None && !listaAberta)
        {
            e.Handled = true;
            if (_tela.Ferramenta == Ferramenta.Recorte) FerrSelecionar.IsChecked = true;
            else if (_tela.Selecionada is not null) _tela.Selecionar(null);
            else Descartar();
        }
        else if (!digitando && mods == ModifierKeys.None && tecla == Key.Space)
        {
            // Barra de espaço segurada: arrastar para rolar.
            e.Handled = true;
            _espacoPressionado = true;
            Rolagem.Cursor = Cursors.Hand;
        }
        else if (!digitando && mods == ModifierKeys.None && FerramentaDaTecla(tecla) is { } botao)
        {
            e.Handled = true;
            botao.IsChecked = true;
        }
    }

    private RadioButton? FerramentaDaTecla(Key tecla)
    {
        var nome = tecla switch
        {
            Key.V => nameof(Ferramenta.Selecionar),
            Key.S => nameof(Ferramenta.Seta),
            Key.C => nameof(Ferramenta.Caixa),
            Key.E => nameof(Ferramenta.Elipse),
            Key.L => nameof(Ferramenta.Linha),
            Key.T => nameof(Ferramenta.Texto),
            Key.N => nameof(Ferramenta.Passo),
            Key.H => nameof(Ferramenta.Destaque),
            Key.B => nameof(Ferramenta.Borrar),
            Key.X => nameof(Ferramenta.Tarja),
            Key.R => nameof(Ferramenta.Recorte),
            _ => null,
        };
        return nome is null ? null : BarraFerramentas.Children.OfType<RadioButton>().FirstOrDefault(r => (string)r.Tag == nome);
    }

    // ----- Ferramentas e estilo -----

    private static readonly double[] Espessuras = [2, 3, 4, 6, 8, 12, 16];
    private static readonly double[] TamanhosFonte = [14, 18, 24, 32, 40, 56, 72];

    private void PrepararFerramentas()
    {
        foreach (var botao in BarraFerramentas.Children.OfType<RadioButton>())
        {
            botao.Checked += (_, _) =>
            {
                ConfirmarTexto();
                _tela.Ferramenta = Enum.Parse<Ferramenta>((string)botao.Tag);
            };
        }
        FerrSeta.IsChecked = true;

        var c = _configuracoes.Atual;
        foreach (var e in Espessuras) SeletorEspessura.Items.Add(e);
        foreach (var t in TamanhosFonte) SeletorFonte.Items.Add(t);
        SeletorEspessura.SelectedItem = Espessuras.OrderBy(e => Math.Abs(e - c.Espessura)).First();
        SeletorFonte.SelectedItem = TamanhosFonte.OrderBy(t => Math.Abs(t - c.TamanhoFonte)).First();
        Cor.TentarLer(c.CorAtual, out _corAtual);
        MontarPaleta();

        SeletorEspessura.SelectionChanged += (_, _) => AoMudarEstilo();
        SeletorFonte.SelectionChanged += (_, _) => AoMudarEstilo();
        OpcaoPreencher.Click += (_, _) => AoMudarEstilo();
        OpcaoFundo.Click += (_, _) => AoMudarEstilo();
    }

    private Cor _corAtual = Cor.Vermelho;

    private EstiloAtual EstiloAtual() => new(
        _corAtual,
        SeletorEspessura.SelectedItem is double e ? e : 4,
        SeletorFonte.SelectedItem is double t ? t : 24,
        OpcaoPreencher.IsChecked == true,
        OpcaoFundo.IsChecked == true);

    private void MontarPaleta()
    {
        PainelCores.Children.Clear();
        var c = _configuracoes.Atual;
        var cores = c.CoresFavoritas.Concat(c.CoresRecentes).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var texto in cores)
        {
            if (!Cor.TentarLer(texto, out var cor)) continue;
            var wpf = RenderizadorAnotacoes.ParaWpf(cor);
            var selecionada = cor == _corAtual;
            var botao = new Button
            {
                Width = 24,
                Height = 24,
                Margin = new Thickness(1, 0, 1, 0),
                Padding = new Thickness(0),
                MinHeight = 0,
                Background = new SolidColorBrush(wpf),
                BorderBrush = selecionada ? (Brush)FindResource("Destaque") : (Brush)FindResource("Borda"),
                BorderThickness = new Thickness(selecionada ? 3 : 1),
                ToolTip = texto,
            };
            AutomationProperties.SetName(botao, $"Cor {texto}{(selecionada ? ", selecionada" : "")}");
            botao.Click += (_, _) => EscolherCor(cor);
            PainelCores.Children.Add(botao);
        }
    }

    private void EscolherCor(Cor cor)
    {
        _corAtual = cor;
        MontarPaleta();
        AoMudarEstilo();
    }

    private void AoMaisCores(object sender, RoutedEventArgs e)
    {
        using var dialogo = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            Color = System.Drawing.Color.FromArgb(_corAtual.R, _corAtual.G, _corAtual.B),
        };
        if (dialogo.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        var cor = new Cor(255, dialogo.Color.R, dialogo.Color.G, dialogo.Color.B);
        _configuracoes.Atualizar(c =>
        {
            c.CoresRecentes.RemoveAll(x => string.Equals(x, cor.ToString(), StringComparison.OrdinalIgnoreCase));
            if (!c.CoresFavoritas.Contains(cor.ToString(), StringComparer.OrdinalIgnoreCase)) c.CoresRecentes.Insert(0, cor.ToString());
        });
        EscolherCor(cor);
    }

    /// <summary>Mudou cor/espessura/fonte: vale para a próxima marcação e para a selecionada.</summary>
    private void AoMudarEstilo()
    {
        var est = EstiloAtual();
        _configuracoes.Atualizar(c =>
        {
            c.CorAtual = est.Cor.ToString();
            c.Espessura = est.Espessura;
            c.TamanhoFonte = est.TamanhoFonte;
        });

        if (_tela.Selecionada is not { } id || _doc.Buscar(id) is not { } sel) return;
        Anotacao nova = sel switch
        {
            Texto t => RenderizadorAnotacoes.Medir(t with { Cor = est.Cor, TamanhoFonte = est.TamanhoFonte, ComFundo = est.FundoTexto }),
            Moldura m => m with { Cor = est.Cor, Espessura = est.Espessura, Preenchido = est.Preencher },
            Elipse el => el with { Cor = est.Cor, Espessura = est.Espessura, Preenchido = est.Preencher },
            Mosaico => sel,
            Tarja => sel with { Cor = est.Cor },
            _ => sel with { Cor = est.Cor, Espessura = est.Espessura },
        };
        if (nova != sel) _doc.Substituir(nova);
    }

    /// <summary>Ao selecionar uma marcação, a barra mostra a cor e a espessura dela.</summary>
    private void RefletirSelecao()
    {
        if (_tela.Selecionada is not { } id || _doc.Buscar(id) is not { } sel || sel is Mosaico) return;
        _corAtual = sel.Cor;
        MontarPaleta();
    }

    private void AtualizarTitulo()
    {
        var area = _doc.AreaFinal;
        Title = $"Prints - {area.Largura} x {area.Altura}{(_doc.TemBorrao ? "  ·  com borrão" : "")}";
        BotaoDesfazer.IsEnabled = _doc.PodeDesfazer;
        BotaoRefazer.IsEnabled = _doc.PodeRefazer;
    }

    private void AoDesfazer(object sender, RoutedEventArgs e) => _doc.Desfazer();
    private void AoRefazer(object sender, RoutedEventArgs e) => _doc.Refazer();
    private void AoLimpar(object sender, RoutedEventArgs e) => _doc.Limpar();

    // ----- Texto -----

    private void AbrirEditorDeTexto(Texto texto)
    {
        ConfirmarTexto();
        _textoEmEdicao = texto;
        _tela.MarcarEmEdicao(texto.Id);
        var local = _tela.ParaTela(texto.Posicao);
        _editorTexto = new TextBox
        {
            Text = texto.Conteudo,
            FontSize = texto.TamanhoFonte,
            FontFamily = new FontFamily(texto.Fonte),
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(RenderizadorAnotacoes.ParaWpf(texto.Cor)),
            Background = texto.ComFundo ? new SolidColorBrush(RenderizadorAnotacoes.ParaWpf(texto.CorFundo)) : new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)),
            BorderBrush = (Brush)FindResource("Destaque"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(0),
            AcceptsReturn = false,
            MinWidth = texto.TamanhoFonte * 2,
        };
        AutomationProperties.SetName(_editorTexto, "Texto da marcação. Enter confirma, Shift+Enter quebra a linha, Esc cancela.");
        Canvas.SetLeft(_editorTexto, local.X);
        Canvas.SetTop(_editorTexto, local.Y);
        _editorTexto.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Shift)
            {
                var pos = _editorTexto.CaretIndex;
                _editorTexto.Text = _editorTexto.Text.Insert(pos, "\n");
                _editorTexto.CaretIndex = pos + 1;
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                e.Handled = true;
                ConfirmarTexto();
                _tela.Focus();
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                CancelarTexto();
                _tela.Focus();
            }
        };
        _editorTexto.LostKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(ConfirmarTexto);
        CamadaTexto.Children.Add(_editorTexto);
        _editorTexto.Focus();
        _editorTexto.SelectAll();
    }

    private void ConfirmarTexto()
    {
        if (_editorTexto is null || _textoEmEdicao is null) return;
        var conteudo = _editorTexto.Text.TrimEnd();
        var texto = _textoEmEdicao;
        FecharEditorDeTexto();

        var existe = _doc.Buscar(texto.Id) is not null;
        if (conteudo.Length == 0)
        {
            if (existe) _doc.Remover(texto.Id);
            return;
        }
        if (conteudo == texto.Conteudo && existe) return;
        var final = RenderizadorAnotacoes.Medir(texto with { Conteudo = conteudo });
        if (existe) _doc.Substituir(final);
        else _doc.Adicionar(final);
        _tela.Selecionar(final.Id);
    }

    private void CancelarTexto() => FecharEditorDeTexto();

    private void FecharEditorDeTexto()
    {
        if (_editorTexto is not null) CamadaTexto.Children.Remove(_editorTexto);
        _editorTexto = null;
        _textoEmEdicao = null;
        _tela.MarcarEmEdicao(null);
    }

    // ----- Zoom e rolagem -----

    private double EscalaDpi => VisualTreeHelper.GetDpi(this).DpiScaleX;

    private void AjustarZoomInicial()
    {
        var area = _doc.AreaFinal;
        var cabe = area.Largura / EscalaDpi <= Rolagem.ViewportWidth - 48 && area.Altura / EscalaDpi <= Rolagem.ViewportHeight - 48;
        if (cabe) DefinirZoom(1);
        else AjustarZoom();
    }

    private void AjustarZoom()
    {
        var area = _tela.Origem;
        if (area.Largura <= 0 || Rolagem.ViewportWidth <= 0) return;
        var largura = Math.Max(50, Rolagem.ViewportWidth - 48) * EscalaDpi;
        var altura = Math.Max(50, Rolagem.ViewportHeight - 48) * EscalaDpi;
        DefinirZoom(Math.Min(1, Math.Min(largura / area.Largura, altura / area.Altura)));
    }

    private void DefinirZoom(double zoom)
    {
        _zoom = Math.Clamp(zoom, 0.05, 16);
        AplicarZoom();
    }

    private void AplicarZoom()
    {
        var escala = _zoom / EscalaDpi;
        Zoom.ScaleX = escala;
        Zoom.ScaleY = escala;
        _tela.EscalaVisual = escala;
        _tela.InvalidateVisual();
        TextoZoom.Text = $"{Math.Round(_zoom * 100)}%";
    }

    private void AoDiminuirZoom(object sender, RoutedEventArgs e) => DefinirZoom(_zoom / 1.25);
    private void AoAumentarZoom(object sender, RoutedEventArgs e) => DefinirZoom(_zoom * 1.25);
    private void AoAjustarZoom(object sender, RoutedEventArgs e) => AjustarZoom();
    private void AoZoomReal(object sender, RoutedEventArgs e) => DefinirZoom(1);

    private void AoRolar(object sender, MouseWheelEventArgs e)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        e.Handled = true;
        // Mantém o ponto sob o mouse no lugar ao aproximar/afastar.
        var antes = e.GetPosition(Rolagem);
        var conteudoAntes = new Point(Rolagem.HorizontalOffset + antes.X, Rolagem.VerticalOffset + antes.Y);
        var fator = e.Delta > 0 ? 1.15 : 1 / 1.15;
        var zoomAntigo = _zoom;
        DefinirZoom(_zoom * fator);
        var k = _zoom / zoomAntigo;
        Rolagem.UpdateLayout();
        Rolagem.ScrollToHorizontalOffset(conteudoAntes.X * k - antes.X);
        Rolagem.ScrollToVerticalOffset(conteudoAntes.Y * k - antes.Y);
    }

    private void AoIniciarPan(object sender, MouseButtonEventArgs e)
    {
        if (!_espacoPressionado) return;
        _inicioPan = e.GetPosition(Rolagem);
        _offsetPan = new Point(Rolagem.HorizontalOffset, Rolagem.VerticalOffset);
        Rolagem.CaptureMouse();
        e.Handled = true;
    }

    private void AoMoverPan(object sender, MouseEventArgs e)
    {
        if (_inicioPan is not { } inicio) return;
        var p = e.GetPosition(Rolagem);
        Rolagem.ScrollToHorizontalOffset(_offsetPan.X - (p.X - inicio.X));
        Rolagem.ScrollToVerticalOffset(_offsetPan.Y - (p.Y - inicio.Y));
        e.Handled = true;
    }

    private void AoTerminarPan(object sender, MouseButtonEventArgs e)
    {
        if (_inicioPan is null) return;
        _inicioPan = null;
        Rolagem.ReleaseMouseCapture();
        e.Handled = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_salvo && !_mensagens.Confirmar("Descartar print", "Fechar sem salvar? O print será perdido."))
            e.Cancel = true;
    }
}
