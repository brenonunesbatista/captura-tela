using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Prints.Core.Anotacoes;
using Prints.Core.Imagem;

namespace Prints.Editor;

/// <summary>
/// Gera a imagem final: (1) pixels com mosaicos e tarjas aplicados e recorte, feito no Core;
/// (2) marcações vetoriais desenhadas por cima, na ordem de camadas. É esta imagem, e só ela,
/// que vai para o arquivo, a área de transferência e o histórico.
/// </summary>
public static class ExportadorImagem
{
    public static ImagemBgra Exportar(DocumentoAnotacoes documento)
    {
        var pixels = documento.RenderizarPixels();
        var vetoriais = documento.AnotacoesVetoriais();
        if (vetoriais.Count == 0) return pixels;

        var area = documento.AreaFinal;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(ConversorImagem.ParaBitmap(pixels), new Rect(0, 0, pixels.Largura, pixels.Altura));
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, pixels.Largura, pixels.Altura)));
            dc.PushTransform(new TranslateTransform(-area.X, -area.Y));
            foreach (var a in vetoriais) RenderizadorAnotacoes.Desenhar(dc, a);
            dc.Pop();
            dc.Pop();
        }
        RenderOptions.SetEdgeMode(visual, EdgeMode.Unspecified);
        TextOptions.SetTextFormattingMode(visual, TextFormattingMode.Ideal);

        var alvo = new RenderTargetBitmap(pixels.Largura, pixels.Altura, 96, 96, PixelFormats.Pbgra32);
        alvo.Render(visual);
        var final = new ImagemBgra(pixels.Largura, pixels.Altura);
        alvo.CopyPixels(final.Pixels, final.Stride, 0);
        // O fundo é opaco, então Pbgra32 = Bgra32; garante alfa 255.
        for (var i = 3; i < final.Pixels.Length; i += 4) final.Pixels[i] = 255;
        return final;
    }
}
