using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Prints.Core.Captura;
using Prints.Core.Imagem;

namespace Prints.Captura;

/// <summary>
/// Desenha por cima da tela congelada de um monitor: escurecimento, área em destaque, dimensões,
/// linhas-guia e lupa de pixels. Converte pixels físicos globais para as unidades da janela.
/// </summary>
internal sealed class CamadaSelecao : FrameworkElement
{
    private const int PixelsNaLupa = 15;      // ímpar: o pixel do cursor fica no centro
    private const double TamanhoLupa = 135;   // em unidades da janela
    private const string Dica = "Arraste para selecionar  ·  clique numa janela para capturá-la inteira  ·  Shift: quadrado  ·  setas: 1 px  ·  Esc: cancelar";

    private static readonly Brush Escurecer = Congelar(new SolidColorBrush(Color.FromArgb(0x78, 0, 0, 0)));
    private static readonly Brush Azul = Congelar(new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD4)));
    private static readonly Brush FundoRotulo = Congelar(new SolidColorBrush(Color.FromArgb(0xE6, 0x20, 0x20, 0x20)));
    private static readonly Pen Guia = Congelar(new Pen(Congelar(new SolidColorBrush(Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF))), 1) { DashStyle = DashStyles.Dash });
    private static readonly Typeface Fonte = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private readonly SessaoSelecao _sessao;
    private readonly Retangulo _monitor;
    private readonly ImageBrush _lupa;

    public CamadaSelecao(SessaoSelecao sessao, Retangulo monitor, BitmapSource fatia)
    {
        _sessao = sessao;
        _monitor = monitor;
        _lupa = new ImageBrush(fatia) { ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        IsHitTestVisible = false;
    }

    /// <summary>Unidades da janela por pixel físico.</summary>
    private double Escala => ActualWidth > 0 ? ActualWidth / _monitor.Largura : 1;

    private Rect ParaLocal(Retangulo r) => new(
        (r.X - _monitor.X) * Escala, (r.Y - _monitor.Y) * Escala, r.Largura * Escala, r.Altura * Escala);

    protected override void OnRender(DrawingContext dc)
    {
        var tudo = new Rect(0, 0, ActualWidth, ActualHeight);
        var destaque = _sessao.Destaque;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // 1. Escurece tudo, menos a área em destaque.
        Geometry sombra = new RectangleGeometry(tudo);
        if (destaque is { Vazio: false } d)
            sombra = new CombinedGeometry(GeometryCombineMode.Exclude, sombra, new RectangleGeometry(ParaLocal(d)));
        dc.DrawGeometry(Escurecer, null, sombra);

        var cursorAqui = _monitor.Contem(_sessao.CursorX, _sessao.CursorY);
        var cx = (_sessao.CursorX - _monitor.X + 0.5) * Escala;
        var cy = (_sessao.CursorY - _monitor.Y + 0.5) * Escala;

        // 2. Borda e dimensões da área.
        if (destaque is { Vazio: false } area)
        {
            var local = ParaLocal(area);
            dc.DrawRectangle(null, new Pen(Azul, 2), local);
            var texto = Texto(SelecaoArea.Dimensoes(area) + (!_sessao.Arrastando && _sessao.JanelaSobOMouse is { } j && j.Titulo.Length > 0 ? $"  ·  {Cortar(j.Titulo)}" : ""), 13, dpi);
            var y = local.Top - texto.Height - 10 >= 0 ? local.Top - texto.Height - 10 : local.Top + 6;
            var x = Math.Clamp(local.Left, 4, Math.Max(4, ActualWidth - texto.Width - 16));
            Rotulo(dc, texto, new Point(x, y));
        }
        else if (cursorAqui)
        {
            // Linhas-guia antes de começar a arrastar.
            dc.DrawLine(Guia, new Point(0, cy), new Point(ActualWidth, cy));
            dc.DrawLine(Guia, new Point(cx, 0), new Point(cx, ActualHeight));
        }

        // 3. Dica no topo do monitor onde está o mouse, até começar a arrastar.
        if (cursorAqui && !_sessao.Arrastando)
        {
            var dica = Texto(Dica, 13, dpi);
            Rotulo(dc, dica, new Point((ActualWidth - dica.Width) / 2, 16));
        }

        // 4. Lupa de pixels perto do cursor.
        if (cursorAqui) DesenharLupa(dc, cx, cy, dpi);
    }

    private void DesenharLupa(DrawingContext dc, double cx, double cy, double dpi)
    {
        var meio = PixelsNaLupa / 2;
        _lupa.Viewbox = new Rect(_sessao.CursorX - _monitor.X - meio, _sessao.CursorY - _monitor.Y - meio, PixelsNaLupa, PixelsNaLupa);

        var info = Texto($"{_sessao.CursorX - _sessao.TelaVirtual.X}, {_sessao.CursorY - _sessao.TelaVirtual.Y}", 12, dpi);
        var altura = TamanhoLupa + info.Height + 12;
        var x = cx + 24;
        var y = cy + 24;
        if (x + TamanhoLupa > ActualWidth) x = cx - 24 - TamanhoLupa;
        if (y + altura > ActualHeight) y = cy - 24 - altura;

        var caixa = new Rect(x, y, TamanhoLupa, TamanhoLupa);
        dc.DrawRectangle(Brushes.Black, null, caixa);
        dc.DrawRectangle(_lupa, new Pen(Brushes.White, 2), caixa);
        var celula = TamanhoLupa / PixelsNaLupa;
        dc.DrawRectangle(null, new Pen(Azul, 2), new Rect(x + meio * celula, y + meio * celula, celula, celula));
        Rotulo(dc, info, new Point(x, y + TamanhoLupa + 4));
    }

    private static void Rotulo(DrawingContext dc, FormattedText texto, Point onde)
    {
        dc.DrawRoundedRectangle(FundoRotulo, null, new Rect(onde.X, onde.Y, texto.Width + 12, texto.Height + 6), 4, 4);
        dc.DrawText(texto, new Point(onde.X + 6, onde.Y + 3));
    }

    private static FormattedText Texto(string texto, double tamanho, double dpi) =>
        new(texto, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Fonte, tamanho, Brushes.White, dpi);

    private static string Cortar(string titulo) => titulo.Length > 60 ? titulo[..57] + "..." : titulo;

    private static T Congelar<T>(T objeto) where T : Freezable
    {
        objeto.Freeze();
        return objeto;
    }
}
