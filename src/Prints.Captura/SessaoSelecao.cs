using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using Prints.Core.Captura;
using Prints.Core.Imagem;

namespace Prints.Captura;

/// <summary>Resultado da seleção: a área e, se foi um clique numa janela, qual janela.</summary>
public sealed record ResultadoSelecao(Retangulo Area, InfoJanela? Janela);

/// <summary>
/// Overlay de seleção de área sobre a tela congelada. Abre uma janela sem borda por monitor (evita
/// os problemas de uma janela WPF esticada sobre monitores com escalas diferentes) e mantém o estado
/// da seleção em pixels físicos globais, então a área pode atravessar monitores.
/// </summary>
public sealed class SessaoSelecao
{
    private readonly List<JanelaOverlay> _janelas = [];
    private readonly TaskCompletionSource<ResultadoSelecao?> _fim = new();

    public SessaoSelecao(ImagemBgra telaCongelada, Retangulo telaVirtual, IReadOnlyList<InfoMonitor> monitores, IReadOnlyList<InfoJanela> janelas)
    {
        TelaCongelada = telaCongelada;
        TelaVirtual = telaVirtual;
        Monitores = monitores;
        Janelas = janelas;
    }

    public ImagemBgra TelaCongelada { get; }
    public Retangulo TelaVirtual { get; }
    public IReadOnlyList<InfoMonitor> Monitores { get; }
    public IReadOnlyList<InfoJanela> Janelas { get; }

    // Estado (pixels físicos globais)
    public int CursorX { get; private set; }
    public int CursorY { get; private set; }
    public bool Arrastando { get; private set; }
    public bool Quadrado { get; private set; }
    private int _inicioX, _inicioY;

    /// <summary>Retângulo em destaque: a seleção durante o arrasto ou a janela sob o mouse.</summary>
    public Retangulo? Destaque => Arrastando
        ? SelecaoArea.DoArrasto(_inicioX, _inicioY, CursorX, CursorY, Quadrado, TelaVirtual)
        : JanelaSobOMouse?.Area;

    public InfoJanela? JanelaSobOMouse { get; private set; }

    public event EventHandler? Mudou;

    public Task<ResultadoSelecao?> Resultado => _fim.Task;

    public void Abrir()
    {
        NativoCaptura.GetCursorPos(out var p);
        CursorX = p.X;
        CursorY = p.Y;
        JanelaSobOMouse = SelecaoArea.JanelaSob(CursorX, CursorY, Janelas);

        foreach (var monitor in Monitores)
        {
            var area = monitor.Area.Intersecao(TelaVirtual);
            if (area.Vazio) continue;
            var fatia = TelaCongelada.Recortar(area.Deslocar(-TelaVirtual.X, -TelaVirtual.Y));
            var bitmap = BitmapSource.Create(fatia.Largura, fatia.Altura, 96, 96, PixelFormats.Bgra32, null, fatia.Pixels, fatia.Stride);
            bitmap.Freeze();
            var janela = new JanelaOverlay(this, area, bitmap);
            _janelas.Add(janela);
            janela.Mostrar();
        }

        // Foco de teclado (Esc, setas) na janela do monitor onde está o mouse.
        (_janelas.FirstOrDefault(j => j.Area.Contem(CursorX, CursorY)) ?? _janelas.FirstOrDefault())?.Ativar();
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void AtualizarCursor(bool quadrado)
    {
        NativoCaptura.GetCursorPos(out var p);
        if (p.X == CursorX && p.Y == CursorY && quadrado == Quadrado) return;
        CursorX = p.X;
        CursorY = p.Y;
        Quadrado = quadrado;
        if (!Arrastando) JanelaSobOMouse = SelecaoArea.JanelaSob(CursorX, CursorY, Janelas);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void ComecarArrasto(bool quadrado)
    {
        AtualizarCursor(quadrado);
        _inicioX = CursorX;
        _inicioY = CursorY;
        Arrastando = true;
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void SoltarArrasto(bool quadrado)
    {
        AtualizarCursor(quadrado);
        if (!Arrastando) return;
        Arrastando = false;
        if (SelecaoArea.EhClique(_inicioX, _inicioY, CursorX, CursorY))
        {
            SelecionarJanelaSobOMouse();
            return;
        }
        var area = SelecaoArea.DoArrasto(_inicioX, _inicioY, CursorX, CursorY, quadrado, TelaVirtual);
        Concluir(area.Vazio ? null : new ResultadoSelecao(area, null));
    }

    /// <summary>Clique simples ou Enter: a janela inteira sob o mouse (ou o monitor, se não houver janela).</summary>
    public void SelecionarJanelaSobOMouse()
    {
        var janela = SelecaoArea.JanelaSob(CursorX, CursorY, Janelas);
        if (janela is not null) Concluir(new ResultadoSelecao(janela.Area, janela));
        else if (Monitores.FirstOrDefault(m => m.Area.Contem(CursorX, CursorY)) is { } monitor) Concluir(new ResultadoSelecao(monitor.Area, null));
        else Concluir(null);
    }

    /// <summary>Setas: move o cursor 1 pixel para um ajuste fino do ponto de início ou de fim.</summary>
    public void Empurrar(int dx, int dy, bool quadrado)
    {
        NativoCaptura.GetCursorPos(out var p);
        NativoCaptura.SetCursorPos(p.X + dx, p.Y + dy);
        AtualizarCursor(quadrado);
    }

    public void Cancelar() => Concluir(null);

    private void Concluir(ResultadoSelecao? resultado)
    {
        if (_fim.Task.IsCompleted) return;
        foreach (var j in _janelas) j.Fechar();
        _janelas.Clear();
        _fim.TrySetResult(resultado);
    }
}
