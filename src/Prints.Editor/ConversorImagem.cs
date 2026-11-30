using System.Windows.Media;
using System.Windows.Media.Imaging;
using Prints.Core.Imagem;

namespace Prints.Editor;

/// <summary>Conversões entre <see cref="ImagemBgra"/> e as imagens do WPF, e codificação PNG/JPG.</summary>
public static class ConversorImagem
{
    /// <summary>96 DPI: o arquivo abre em outros apps com 1 pixel do print = 1 pixel da tela.</summary>
    private const double Dpi = 96;

    public static BitmapSource ParaBitmap(ImagemBgra imagem)
    {
        var bitmap = BitmapSource.Create(imagem.Largura, imagem.Altura, Dpi, Dpi, PixelFormats.Bgra32, null, imagem.Pixels, imagem.Stride);
        bitmap.Freeze();
        return bitmap;
    }

    public static ImagemBgra DeBitmap(BitmapSource origem)
    {
        BitmapSource fonte = origem.Format == PixelFormats.Bgra32 ? origem : new FormatConvertedBitmap(origem, PixelFormats.Bgra32, null, 0);
        var imagem = new ImagemBgra(fonte.PixelWidth, fonte.PixelHeight);
        fonte.CopyPixels(imagem.Pixels, imagem.Stride, 0);
        // Imagens com transparência ficam sobre branco: o print final é sempre opaco.
        var px = imagem.Pixels;
        for (var i = 0; i < px.Length; i += 4)
        {
            var a = px[i + 3];
            if (a == 255) continue;
            px[i] = (byte)((px[i] * a + 255 * (255 - a)) / 255);
            px[i + 1] = (byte)((px[i + 1] * a + 255 * (255 - a)) / 255);
            px[i + 2] = (byte)((px[i + 2] * a + 255 * (255 - a)) / 255);
            px[i + 3] = 255;
        }
        return imagem;
    }

    /// <summary>Miniatura em PNG (lado maior = <paramref name="ladoMaximo"/>), para o histórico.</summary>
    public static byte[] MiniaturaPng(ImagemBgra imagem, int ladoMaximo = 240)
    {
        var escala = Math.Min(1.0, (double)ladoMaximo / Math.Max(imagem.Largura, imagem.Altura));
        BitmapSource fonte = SemAlfa(imagem);
        if (escala < 1)
        {
            var reduzida = new TransformedBitmap(fonte, new ScaleTransform(escala, escala));
            reduzida.Freeze();
            fonte = reduzida;
        }
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(fonte));
        return Codificar(encoder);
    }

    /// <summary>Lê um arquivo de imagem (PNG, JPG, BMP, GIF, TIFF) sem deixar o arquivo travado.</summary>
    public static ImagemBgra LerArquivo(string caminho)
    {
        using var fluxo = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var decoder = BitmapDecoder.Create(fluxo, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        return DeBitmap(decoder.Frames[0]);
    }

    public static byte[] CodificarPng(ImagemBgra imagem)
    {
        // Bgr32 grava PNG sem canal alfa (o print é opaco): arquivo menor.
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(SemAlfa(imagem)));
        return Codificar(encoder);
    }

    public static byte[] CodificarJpg(ImagemBgra imagem, int qualidade)
    {
        var encoder = new JpegBitmapEncoder { QualityLevel = Math.Clamp(qualidade, 1, 100) };
        encoder.Frames.Add(BitmapFrame.Create(SemAlfa(imagem)));
        return Codificar(encoder);
    }

    /// <summary>Bitmap sem canal alfa (o print é opaco); é o que vai para a área de transferência.</summary>
    public static BitmapSource SemAlfa(ImagemBgra imagem)
    {
        var bitmap = BitmapSource.Create(imagem.Largura, imagem.Altura, Dpi, Dpi, PixelFormats.Bgr32, null, imagem.Pixels, imagem.Stride);
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] Codificar(BitmapEncoder encoder)
    {
        using var memoria = new MemoryStream();
        encoder.Save(memoria);
        return memoria.ToArray();
    }
}
