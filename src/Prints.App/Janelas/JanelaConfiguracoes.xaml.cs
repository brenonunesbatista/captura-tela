using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Prints.Core.Atalhos;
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
    private readonly RegistroModulos _modulos;
    private readonly ServicoAtalhos _atalhos;
    /// <summary>Atalho editado por ação; texto vazio = desligado.</summary>
    private readonly List<PastaFavorita> _favoritas = [];
    private readonly Dictionary<string, string> _atalhosEditados = new(StringComparer.OrdinalIgnoreCase);

    public JanelaConfiguracoes(ISettingsService configuracoes, ServicoInicioComWindows inicio, RegistroModulos modulos,
                               ServicoTema tema, ServicoAtalhos atalhos, IMensagens mensagens, ILog log)
    {
        _modulos = modulos;
        _atalhos = atalhos;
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
        MontarAtalhos(configuracoes.Atual);
        Closed += (_, _) => _atalhos.Suspenso = false;
    }

    // ----- Atalhos -----

    private void MontarAtalhos(Configuracoes c)
    {
        var efetivos = _modulos.ResolverAtalhos(c.Atalhos);
        var linha = 0;
        foreach (var acao in _modulos.TodasAsAcoes())
        {
            _atalhosEditados[acao.Id] = efetivos.TryGetValue(acao.Id, out var a) ? a.ToString() : "";
            GradeAtalhos.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var rotulo = new TextBlock { Text = acao.Texto, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 8, 4) };
            var campo = new TextBox
            {
                IsReadOnly = true,
                IsReadOnlyCaretVisible = false,
                MinHeight = 30,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 4),
                Tag = acao.Id,
                Text = Exibir(_atalhosEditados[acao.Id]),
            };
            AutomationProperties.SetName(campo, $"Atalho de {acao.Texto}");
            campo.GotKeyboardFocus += (_, _) => _atalhos.Suspenso = true;
            campo.LostKeyboardFocus += (_, _) => _atalhos.Suspenso = false;
            campo.PreviewKeyDown += AoGravarAtalho;
            campo.PreviewKeyUp += AoGravarAtalhoPrintScreen;

            var padrao = new Button { Content = "Padrão", Margin = new Thickness(6, 4, 0, 4), Tag = acao };
            AutomationProperties.SetName(padrao, $"Restaurar o atalho padrão de {acao.Texto}");
            padrao.Click += (_, _) =>
            {
                _atalhosEditados[acao.Id] = acao.AtalhoPadrao?.ToString() ?? "";
                campo.Text = Exibir(_atalhosEditados[acao.Id]);
            };

            Grid.SetRow(rotulo, linha); Grid.SetRow(campo, linha); Grid.SetRow(padrao, linha);
            Grid.SetColumn(campo, 1); Grid.SetColumn(padrao, 2);
            GradeAtalhos.Children.Add(rotulo);
            GradeAtalhos.Children.Add(campo);
            GradeAtalhos.Children.Add(padrao);
            linha++;
        }
    }

    private static string Exibir(string atalho) =>
        Atalho.TentarLer(atalho, out var a) ? a.ParaExibicao() : "(desligado)";

    private void AoGravarAtalho(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox { Tag: string acaoId } campo) return;
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;

        // Tab continua navegando entre os campos.
        if (tecla == Key.Tab && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift) return;
        e.Handled = true;

        if (tecla is Key.Back or Key.Delete && Keyboard.Modifiers == ModifierKeys.None)
        {
            _atalhosEditados[acaoId] = "";
            campo.Text = Exibir("");
            return;
        }
        if (tecla is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin or Key.ImeProcessed or Key.DeadCharProcessed or Key.None) return;

        Registrar(campo, acaoId, tecla);
    }

    // O Windows só entrega a tecla PrtSc no KeyUp.
    private void AoGravarAtalhoPrintScreen(object sender, KeyEventArgs e)
    {
        if (sender is TextBox { Tag: string acaoId } campo && (e.Key == Key.Snapshot || e.SystemKey == Key.Snapshot))
        {
            e.Handled = true;
            Registrar(campo, acaoId, Key.Snapshot);
        }
    }

    private void Registrar(TextBox campo, string acaoId, Key tecla)
    {
        var mods = Modificadores.Nenhum;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods |= Modificadores.Ctrl;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= Modificadores.Alt;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= Modificadores.Shift;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) mods |= Modificadores.Win;

        var atalho = new Atalho(mods, tecla == Key.Snapshot ? "PrintScreen" : tecla.ToString());
        if (!atalho.EhValido)
        {
            campo.Text = "Use Ctrl, Alt, Shift ou Win junto";
            return;
        }
        _atalhosEditados[acaoId] = atalho.ToString();
        campo.Text = atalho.ParaExibicao();
    }

    private Dictionary<string, string>? AtalhosParaSalvar()
    {
        var efetivos = new Dictionary<string, Atalho>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, texto) in _atalhosEditados)
            if (Atalho.TentarLer(texto, out var a)) efetivos[id] = a;

        var conflitos = RegistroModulos.Conflitos(efetivos);
        if (conflitos.Count > 0)
        {
            var nomes = _modulos.TodasAsAcoes().ToDictionary(a => a.Id, a => a.Texto, StringComparer.OrdinalIgnoreCase);
            var (a1, a2, at) = conflitos[0];
            _mensagens.Erro("Atalhos", $"\"{nomes[a1]}\" e \"{nomes[a2]}\" estão com o mesmo atalho ({at.ParaExibicao()}). Troque um deles.");
            return null;
        }

        // Só guarda o que difere do padrão; assim, padrões novos de versões futuras continuam valendo.
        var resultado = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var acao in _modulos.TodasAsAcoes())
        {
            var editado = _atalhosEditados.GetValueOrDefault(acao.Id, "");
            var padrao = acao.AtalhoPadrao?.ToString() ?? "";
            if (!string.Equals(editado, padrao, StringComparison.OrdinalIgnoreCase)) resultado[acao.Id] = editado;
        }
        return resultado;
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

        _favoritas.Clear();
        _favoritas.AddRange(c.Favoritas.Select(f => new PastaFavorita { Apelido = f.Apelido, Caminho = f.Caminho }));
        MostrarFavoritas();

        Atraso.SelectedItem = Atraso.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == c.AtrasoSegundos.ToString())
                              ?? Atraso.Items[0];
        IncluirCursor.IsChecked = c.IncluirCursor;
    }

    // ----- Favoritas -----

    private void MostrarFavoritas(int selecionar = -1)
    {
        ListaFavoritas.Items.Clear();
        for (var i = 0; i < _favoritas.Count; i++)
        {
            var f = _favoritas[i];
            var atalho = i < 9 ? $"Alt+{i + 1}   " : "";
            ListaFavoritas.Items.Add(new ListBoxItem { Content = $"{atalho}{f.Apelido}  —  {f.Caminho}", ToolTip = f.Caminho });
        }
        if (selecionar >= 0 && selecionar < _favoritas.Count) ListaFavoritas.SelectedIndex = selecionar;
    }

    private void AoAdicionarFavorita(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFolderDialog { Title = "Escolha a pasta favorita" };
        if (dialogo.ShowDialog(this) != true) return;
        var pasta = dialogo.FolderName;
        if (_favoritas.Any(f => string.Equals(f.Caminho, pasta, StringComparison.OrdinalIgnoreCase))) return;
        var apelido = new JanelaRenomear("Pasta favorita", "_Apelido (ex.: Chamados, Cliente X)", Path.GetFileName(pasta.TrimEnd('\\')) ?? pasta) { Owner = this };
        if (apelido.ShowDialog() != true) return;
        _favoritas.Add(new PastaFavorita { Caminho = pasta, Apelido = apelido.Valor.Length > 0 ? apelido.Valor : pasta });
        MostrarFavoritas(_favoritas.Count - 1);
    }

    private void AoApelidoFavorita(object sender, RoutedEventArgs e)
    {
        var i = ListaFavoritas.SelectedIndex;
        if (i < 0) return;
        var dialogo = new JanelaRenomear("Pasta favorita", "_Apelido", _favoritas[i].Apelido) { Owner = this };
        if (dialogo.ShowDialog() != true || dialogo.Valor.Length == 0) return;
        _favoritas[i].Apelido = dialogo.Valor;
        MostrarFavoritas(i);
    }

    private void AoRemoverFavorita(object sender, RoutedEventArgs e)
    {
        var i = ListaFavoritas.SelectedIndex;
        if (i < 0) return;
        _favoritas.RemoveAt(i);
        MostrarFavoritas(Math.Min(i, _favoritas.Count - 1));
    }

    private void AoSubirFavorita(object sender, RoutedEventArgs e) => MoverFavorita(-1);
    private void AoDescerFavorita(object sender, RoutedEventArgs e) => MoverFavorita(1);

    private void MoverFavorita(int delta)
    {
        var i = ListaFavoritas.SelectedIndex;
        var destino = i + delta;
        if (i < 0 || destino < 0 || destino >= _favoritas.Count) return;
        (_favoritas[i], _favoritas[destino]) = (_favoritas[destino], _favoritas[i]);
        MostrarFavoritas(destino);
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
        c.Favoritas = _favoritas.Select(f => new PastaFavorita { Apelido = f.Apelido, Caminho = f.Caminho }).ToList();

        if (AtalhosParaSalvar() is not { } atalhos) return;
        c.Atalhos = atalhos;

        try
        {
            if (c.IniciarComWindows != anterior.IniciarComWindows) _inicio.Aplicar(c.IniciarComWindows);
            _configuracoes.Substituir(c);
            _atalhos.Suspenso = false;
            var falhas = _atalhos.RegistrarTodos();
            if (falhas.Count > 0)
            {
                var nomes = _modulos.TodasAsAcoes().ToDictionary(a => a.Id, a => a.Texto, StringComparer.OrdinalIgnoreCase);
                var lista = string.Join("\n", falhas.Select(f => $"• {f.Atalho.ParaExibicao()} ({nomes.GetValueOrDefault(f.AcaoId, f.AcaoId)})"));
                _mensagens.Erro("Atalhos", $"Estes atalhos já estão em uso por outro programa e não foram ativados:\n{lista}\n\nEscolha outra combinação.");
            }
            Close();
        }
        catch (Exception ex) when (ex is ErroDeArmazenamento or InvalidOperationException)
        {
            _log.Erro("Falha ao salvar as configurações.", ex);
            _mensagens.Erro("Configurações", ex.Message);
        }
    }
}
