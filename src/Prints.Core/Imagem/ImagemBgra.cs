namespace Prints.Core.Imagem;

/// <summary>
/// Imagem em memória, 32 bits por pixel na ordem B, G, R, A, linhas de cima para baixo e sem
/// preenchimento (stride = largura * 4). É o formato que a captura produz e que o mosaico e a
/// tarja alteram diretamente.
/// </summary>
public sealed class ImagemBgra
{
    public ImagemBgra(int largura, int altura, byte[]? pixels = null)
    {
        if (largura <= 0 || altura <= 0) throw new ArgumentOutOfRangeException(nameof(largura), "A imagem precisa ter tamanho positivo.");
        Largura = largura;
        Altura = altura;
        Pixels = pixels ?? new byte[checked(largura * altura * 4)];
        if (Pixels.Length != largura * altura * 4) throw new ArgumentException("Tamanho do buffer não confere com as dimensões.", nameof(pixels));
    }

    public int Largura { get; }
    public int Altura { get; }
    public int Stride => Largura * 4;
    public byte[] Pixels { get; }

    public Retangulo Limites => new(0, 0, Largura, Altura);

    public (byte B, byte G, byte R, byte A) Pixel(int x, int y)
    {
        var i = (y * Largura + x) * 4;
        return (Pixels[i], Pixels[i + 1], Pixels[i + 2], Pixels[i + 3]);
    }

    public void DefinirPixel(int x, int y, byte b, byte g, byte r, byte a = 255)
    {
        var i = (y * Largura + x) * 4;
        Pixels[i] = b; Pixels[i + 1] = g; Pixels[i + 2] = r; Pixels[i + 3] = a;
    }

    /// <summary>Copia uma região (recortada aos limites da imagem) para uma imagem nova.</summary>
    public ImagemBgra Recortar(Retangulo regiao)
    {
        var r = regiao.Intersecao(Limites);
        if (r.Vazio) throw new ArgumentException("A região de recorte está fora da imagem.", nameof(regiao));
        var nova = new ImagemBgra(r.Largura, r.Altura);
        for (var y = 0; y < r.Altura; y++)
            Buffer.BlockCopy(Pixels, ((r.Y + y) * Largura + r.X) * 4, nova.Pixels, y * nova.Stride, nova.Stride);
        return nova;
    }

    public ImagemBgra Clonar() => new(Largura, Altura, (byte[])Pixels.Clone());

    /// <summary>
    /// Verdadeiro se a imagem é praticamente toda preta: sinal de janela protegida (DRM) ou de
    /// conteúdo que o Windows não deixou capturar. Amostra até ~10 mil pixels.
    /// </summary>
    public bool EhPraticamentePreta(byte limiteEscuro = 8)
    {
        var total = Largura * Altura;
        var passo = Math.Max(1, total / 10_000);
        for (var p = 0; p < total; p += passo)
        {
            var i = p * 4;
            if (Pixels[i] > limiteEscuro || Pixels[i + 1] > limiteEscuro || Pixels[i + 2] > limiteEscuro) return false;
        }
        return true;
    }
}
