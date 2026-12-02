using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Prints.App.Servicos;
using Prints.Core.Servicos;

namespace Prints.App.Janelas;

public partial class JanelaHistorico : Window
{
    /// <summary>Item como aparece na lista.</summary>
    public sealed class ItemVisual(ItemHistorico item, BitmapSource? miniatura, bool existe)
    {
        public ItemHistorico Item { get; } = item;
        public BitmapSource? Miniatura { get; } = miniatura;
        public string Caminho => Item.Caminho;
        public string Nome => Item.SoCopiado ? "(só copiado)" : Item.Nome;
        public string Detalhe => $"{Item.Data:dd/MM/yyyy HH:mm}  ·  {Item.Largura} x {Item.Altura}";
        public Visibility VisibilidadeAusente => existe ? Visibility.Collapsed : Visibility.Visible;
        public string NomeAcessivel => $"{Nome}, {Item.Data:dd/MM/yyyy HH:mm}{(existe ? "" : ", arquivo não encontrado")}";
    }

    private const string TodasAsPastas = "Todas as pastas";

    private readonly IHistoryService _historico;
    private readonly AcoesArquivo _acoes;
    private readonly IClipboardService _areaTransferencia;
    private readonly IMensagens _mensagens;
    private readonly Dictionary<Guid, BitmapSource?> _miniaturas = [];
    private Point? _inicioArrasto;

    public JanelaHistorico(IHistoryService historico, AcoesArquivo acoes, IClipboardService areaTransferencia,
                           IMensagens mensagens, ServicoTema tema)
    {
        _historico = historico;
        _acoes = acoes;
        _areaTransferencia = areaTransferencia;
        _mensagens = mensagens;
        InitializeComponent();
        SourceInitialized += (_, _) => tema.AplicarNaJanela(this);

        _historico.Mudou += AoMudarHistorico;
        Closed += (_, _) => _historico.Mudou -= AoMudarHistorico;
        DragOver += (_, e) =>
        {
            if (e.Source is DependencyObject origem && IsAncestorOf(origem) && e.Data.GetDataPresent("PrintsInterno")) return;
            e.Effects = AcoesArquivo.AceitaArrasto(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (_, e) =>
        {
            if (e.Data.GetDataPresent("PrintsInterno")) return;
            if (AcoesArquivo.AceitaArrasto(e.Data)) _acoes.ReceberArrasto(e.Data);
        };

        Recarregar();
        Loaded += (_, _) =>
        {
            Lista.Focus();
            if (Lista.Items.Count > 0) Lista.SelectedIndex = 0;
        };
    }

    private void AoMudarHistorico(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Recarregar);

    private void Recarregar()
    {
        var selecionado = Selecionado()?.Id;
        var itens = _historico.Itens;

        var pastaEscolhida = FiltroPasta.SelectedItem as string ?? TodasAsPastas;
        var pastas = itens.Where(i => !i.SoCopiado).Select(i => i.Pasta).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p).ToList();
        FiltroPasta.SelectionChanged -= AoFiltrar;
        FiltroPasta.Items.Clear();
        FiltroPasta.Items.Add(TodasAsPastas);
        foreach (var p in pastas) FiltroPasta.Items.Add(p);
        FiltroPasta.SelectedItem = FiltroPasta.Items.Contains(pastaEscolhida) ? pastaEscolhida : TodasAsPastas;
        FiltroPasta.SelectionChanged += AoFiltrar;

        var busca = CampoBusca.Text.Trim();
        var filtro = FiltroPasta.SelectedItem as string;
        var visiveis = itens
            .Where(i => busca.Length == 0 || i.Nome.Contains(busca, StringComparison.CurrentCultureIgnoreCase))
            .Where(i => filtro is null or TodasAsPastas || string.Equals(i.Pasta, filtro, StringComparison.OrdinalIgnoreCase))
            .Select(i => new ItemVisual(i, Miniatura(i), _historico.ArquivoExiste(i)))
            .ToList();

        Lista.ItemsSource = visiveis;
        TextoVazio.Visibility = itens.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (selecionado is { } id && visiveis.FirstOrDefault(v => v.Item.Id == id) is { } manter) Lista.SelectedItem = manter;
    }

    private BitmapSource? Miniatura(ItemHistorico item)
    {
        if (_miniaturas.TryGetValue(item.Id, out var cache)) return cache;
        BitmapSource? bitmap = null;
        var caminho = _historico.CaminhoMiniatura(item);
        if (caminho.Length > 0 && File.Exists(caminho))
        {
            try
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                b.UriSource = new Uri(caminho);
                b.EndInit();
                b.Freeze();
                bitmap = b;
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException)
            {
                bitmap = null;
            }
        }
        _miniaturas[item.Id] = bitmap;
        return bitmap;
    }

    private void AoFiltrar(object sender, RoutedEventArgs e) => Recarregar();

    private ItemHistorico? Selecionado() => (Lista.SelectedItem as ItemVisual)?.Item;

    private ItemHistorico? SelecionadoExistente()
    {
        if (Selecionado() is not { } item) return null;
        if (_historico.ArquivoExiste(item)) return item;
        if (_mensagens.Confirmar("Arquivo não encontrado", "O arquivo deste print foi movido ou apagado fora do Prints. Tirar do histórico?"))
            _historico.RemoverDoIndice(item.Id);
        return null;
    }

    private void AoReabrir(object sender, RoutedEventArgs e)
    {
        if (SelecionadoExistente() is { } item) _acoes.AbrirNoEditor(item.Caminho);
    }

    private void AoCopiarImagem(object sender, RoutedEventArgs e)
    {
        if (SelecionadoExistente() is { } item) _acoes.CopiarArquivo(item.Caminho);
    }

    private void AoCopiarCaminho(object sender, RoutedEventArgs e)
    {
        if (Selecionado() is not { } item) return;
        try { _areaTransferencia.CopiarTexto(item.Caminho); }
        catch (InvalidOperationException ex) { _mensagens.Erro("Copiar", ex.Message); }
    }

    private void AoAbrirPasta(object sender, RoutedEventArgs e)
    {
        if (Selecionado() is { } item) _acoes.MostrarNoExplorer(item.Caminho);
    }

    private void AoRenomear(object sender, RoutedEventArgs e)
    {
        if (SelecionadoExistente() is { } item) _acoes.Renomear(item, this);
    }

    private void AoMover(object sender, RoutedEventArgs e)
    {
        if (SelecionadoExistente() is not { } item) return;
        var dialogo = new OpenFolderDialog { Title = "Mover o print para...", InitialDirectory = item.SoCopiado ? null : item.Pasta };
        if (dialogo.ShowDialog(this) != true) return;
        try
        {
            _historico.Mover(item.Id, dialogo.FolderName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _mensagens.Erro("Mover", ex is UnauthorizedAccessException ? "Você não tem permissão para gravar nessa pasta." : ex.Message);
        }
    }

    private void AoExcluir(object sender, RoutedEventArgs e)
    {
        if (Selecionado() is not { } item) return;
        if (item.SoCopiado || !_historico.ArquivoExiste(item))
        {
            _historico.RemoverDoIndice(item.Id);
            return;
        }
        if (!_mensagens.Confirmar("Excluir print", $"Mandar \"{item.Nome}\" para a Lixeira?\n\nDá para recuperar pela Lixeira do Windows.")) return;
        if (_acoes.ExcluirParaLixeira(item.Caminho)) _historico.RemoverDoIndice(item.Id);
    }

    private void AoTirarDoHistorico(object sender, RoutedEventArgs e)
    {
        if (Selecionado() is { } item) _historico.RemoverDoIndice(item.Id);
    }

    private void AoLimparHistorico(object sender, RoutedEventArgs e)
    {
        if (!_mensagens.Confirmar("Limpar histórico",
                "Apagar a lista do histórico e as miniaturas?\n\nSeus arquivos de print continuam nas pastas; nada é apagado delas.")) return;
        _historico.Limpar();
        _miniaturas.Clear();
    }

    private void AoTeclarNaLista(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.F2: AoRenomear(sender, e); break;
            case Key.Delete: AoExcluir(sender, e); break;
            case Key.Enter: AoReabrir(sender, e); break;
            case Key.C when Keyboard.Modifiers == ModifierKeys.Control: AoCopiarImagem(sender, e); break;
            default: return;
        }
        e.Handled = true;
    }

    // ----- Arrastar para fora como arquivo real -----

    private void AoPrepararArrasto(object sender, MouseButtonEventArgs e) => _inicioArrasto = e.GetPosition(Lista);

    private void AoArrastar(object sender, MouseEventArgs e)
    {
        if (_inicioArrasto is not { } inicio || e.LeftButton != MouseButtonState.Pressed) return;
        var delta = e.GetPosition(Lista) - inicio;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _inicioArrasto = null;

        var origem = (e.OriginalSource as DependencyObject)?.FindAncestor<ListBoxItem>();
        if (origem?.DataContext is not ItemVisual visual || !_historico.ArquivoExiste(visual.Item)) return;
        Lista.SelectedItem = visual;

        var dados = new DataObject();
        dados.SetFileDropList(new StringCollection { visual.Item.Caminho });
        dados.SetData("PrintsInterno", true);
        DragDrop.DoDragDrop(Lista, dados, DragDropEffects.Copy);
    }
}

internal static class ExtensoesVisuais
{
    public static T? FindAncestor<T>(this DependencyObject? atual) where T : DependencyObject
    {
        while (atual is not null and not T)
            atual = atual is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                ? System.Windows.Media.VisualTreeHelper.GetParent(atual)
                : LogicalTreeHelper.GetParent(atual);
        return atual as T;
    }
}
