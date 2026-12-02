using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Prints.Core.Anotacoes;
using Cor = Prints.Core.Anotacoes.Cor;

namespace Prints.Editor;

/// <summary>
/// Desenha as marcações vetoriais (tudo menos mosaico e tarja, que já estão nos pixels).
/// O mesmo código serve para a tela do editor e para a exportação, então o que se vê é o que sai.
/// Coordenadas em pixels da imagem.
/// </summary>
public static class RenderizadorAnotacoes
{
    private static readonly Typeface FontePassos = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    public static Color ParaWpf(Cor c) => Color.FromArgb(c.A, c.R, c.G, c.B);
    public static Cor DeWpf(Color c) => new(c.A, c.R, c.G, c.B);

    public static void Desenhar(DrawingContext dc, Anotacao anotacao)
    {
        var cor = ParaWpf(anotacao.Cor);
        switch (anotacao)
        {
            case Seta s: DesenharSeta(dc, s, cor); break;
            case Linha l:
                dc.DrawLine(Caneta(cor, l.Espessura, PenLineCap.Round, PenLineCap.Round), P(l.Inicio), P(l.Fim));
                break;
            case Moldura m:
                dc.DrawRectangle(m.Preenchido ? Pincel(cor, 0x40) : null, Caneta(cor, m.Espessura), R(m.Area));
                break;
            case Elipse e:
                var r = R(e.Area);
                dc.DrawEllipse(e.Preenchido ? Pincel(cor, 0x40) : null, Caneta(cor, e.Espessura),
                               new Point(r.X + r.Width / 2, r.Y + r.Height / 2), r.Width / 2, r.Height / 2);
                break;
            case Destaque d:
                dc.DrawRectangle(Pincel(cor, Destaque.Opacidade), null, R(d.Area));
                break;
            case Passo p: DesenharPasso(dc, p, cor); break;
            case Texto t: DesenharTexto(dc, t, cor); break;
        }
    }

    private static void DesenharSeta(DrawingContext dc, Seta seta, Color cor)
    {
        var g = seta.Geometria;
        // A haste termina na base da ponta (cabeça plana ali), então não atravessa o triângulo.
        dc.DrawLine(Caneta(cor, seta.Espessura, PenLineCap.Round, PenLineCap.Flat), P(g.HasteInicio), P(g.HasteFim));
        var ponta = new StreamGeometry();
        using (var ctx = ponta.Open())
        {
            ctx.BeginFigure(P(g.Ponta), isFilled: true, isClosed: true);
            ctx.LineTo(P(g.BaseEsquerda), isStroked: false, isSmoothJoin: false);
            ctx.LineTo(P(g.BaseDireita), isStroked: false, isSmoothJoin: false);
        }
        ponta.Freeze();
        dc.DrawGeometry(Pincel(cor), null, ponta);
    }

    private static void DesenharPasso(DrawingContext dc, Passo passo, Color cor)
    {
        var centro = P(passo.Centro);
        dc.DrawEllipse(Pincel(cor), new Pen(Brushes.White, Math.Max(1.5, passo.Raio * 0.12)), centro, passo.Raio, passo.Raio);
        var claro = (cor.R * 299 + cor.G * 587 + cor.B * 114) / 1000 > 160;
        var texto = new FormattedText(passo.Numero.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight, FontePassos, passo.Raio * 1.15, claro ? Brushes.Black : Brushes.White, 1.0);
        dc.DrawText(texto, new Point(centro.X - texto.Width / 2, centro.Y - texto.Height / 2));
    }

    private static void DesenharTexto(DrawingContext dc, Texto texto, Color cor)
    {
        var ft = Formatar(texto, cor);
        var origem = P(texto.Posicao);
        if (texto.ComFundo)
        {
            var margem = texto.TamanhoFonte * 0.3;
            dc.DrawRoundedRectangle(Pincel(ParaWpf(texto.CorFundo)), null,
                new Rect(origem.X - margem, origem.Y - margem, ft.Width + margem * 2, ft.Height + margem * 2), margem, margem);
        }
        dc.DrawText(ft, origem);
    }

    public static FormattedText Formatar(Texto texto, Color? cor = null) =>
        new(texto.Conteudo.Length == 0 ? " " : texto.Conteudo, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily(texto.Fonte), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            texto.TamanhoFonte, Pincel(cor ?? ParaWpf(texto.Cor)), 1.0);

    /// <summary>Texto com largura e altura medidas, para a seleção ficar do tamanho certo.</summary>
    public static Texto Medir(Texto texto)
    {
        var ft = Formatar(texto);
        return texto with { LarguraMedida = ft.WidthIncludingTrailingWhitespace, AlturaMedida = ft.Height };
    }

    private static Point P(Ponto p) => new(p.X, p.Y);
    private static Rect R(Caixa c) => new(c.X, c.Y, c.Largura, c.Altura);

    private static Brush Pincel(Color cor, byte? alfa = null)
    {
        var b = new SolidColorBrush(alfa is { } a ? Color.FromArgb(a, cor.R, cor.G, cor.B) : cor);
        b.Freeze();
        return b;
    }

    private static Pen Caneta(Color cor, double espessura, PenLineCap inicio = PenLineCap.Square, PenLineCap fim = PenLineCap.Square)
    {
        var p = new Pen(Pincel(cor), espessura) { StartLineCap = inicio, EndLineCap = fim, LineJoin = PenLineJoin.Miter };
        p.Freeze();
        return p;
    }
}
