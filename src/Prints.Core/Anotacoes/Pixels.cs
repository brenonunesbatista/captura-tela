using Prints.Core.Imagem;

namespace Prints.Core.Anotacoes;

/// <summary>
/// Alterações feitas diretamente nos pixels da imagem: mosaico e tarja. Não é um efeito visual por
/// cima: o conteúdo original da região é substituído e não sobra em lugar nenhum da imagem final.
/// </summary>
public static class Pixels
{
    /// <summary>Tamanho mínimo do bloco do mosaico, em pixels.</summary>
    public const int BlocoMinimo = 6;

    /// <summary>Bloco proporcional à região: um quinto do lado menor, nunca menos que <see cref="BlocoMinimo"/>.</summary>
    public static int TamanhoDoBloco(Imagem.Retangulo regiao) =>
        Math.Max(BlocoMinimo, Math.Min(regiao.Largura, regiao.Altura) / 5);

    /// <summary>
    /// Aplica mosaico: cada bloco vira a média dos pixels originais dele. Os blocos partem do canto
    /// da região; uma sobra menor que meio bloco é juntada ao bloco vizinho, para que nenhuma faixa
    /// fina da região fique com pouca mistura.
    /// </summary>
    public static void AplicarMosaico(ImagemBgra imagem, Imagem.Retangulo regiao)
    {
        var r = regiao.Intersecao(imagem.Limites);
        if (r.Vazio) return;
        var bloco = TamanhoDoBloco(r);
        var colunas = Divisoes(r.Largura, bloco);
        var linhas = Divisoes(r.Altura, bloco);
        var px = imagem.Pixels;
        var stride = imagem.Stride;

        foreach (var (y0, alt) in linhas)
        {
            foreach (var (x0, larg) in colunas)
            {
                long b = 0, g = 0, rr = 0, a = 0;
                for (var y = r.Y + y0; y < r.Y + y0 + alt; y++)
                {
                    var i = y * stride + (r.X + x0) * 4;
                    for (var x = 0; x < larg; x++, i += 4)
                    {
                        b += px[i]; g += px[i + 1]; rr += px[i + 2]; a += px[i + 3];
                    }
                }
                var n = (long)larg * alt;
                byte mb = (byte)(b / n), mg = (byte)(g / n), mr = (byte)(rr / n), ma = (byte)(a / n);
                for (var y = r.Y + y0; y < r.Y + y0 + alt; y++)
                {
                    var i = y * stride + (r.X + x0) * 4;
                    for (var x = 0; x < larg; x++, i += 4)
                    {
                        px[i] = mb; px[i + 1] = mg; px[i + 2] = mr; px[i + 3] = ma;
                    }
                }
            }
        }
    }

    /// <summary>Pinta a região com uma cor sólida e opaca.</summary>
    public static void AplicarTarja(ImagemBgra imagem, Imagem.Retangulo regiao, Cor cor)
    {
        var r = regiao.Intersecao(imagem.Limites);
        if (r.Vazio) return;
        var px = imagem.Pixels;
        for (var y = r.Y; y < r.Baixo; y++)
        {
            var i = y * imagem.Stride + r.X * 4;
            for (var x = 0; x < r.Largura; x++, i += 4)
            {
                px[i] = cor.B; px[i + 1] = cor.G; px[i + 2] = cor.R; px[i + 3] = 255;
            }
        }
    }

    /// <summary>Divide um comprimento em segmentos de tamanho <paramref name="bloco"/>; sobra pequena vai para o último.</summary>
    internal static List<(int Inicio, int Tamanho)> Divisoes(int comprimento, int bloco)
    {
        var lista = new List<(int, int)>();
        for (var i = 0; i < comprimento; i += bloco) lista.Add((i, Math.Min(bloco, comprimento - i)));
        if (lista.Count > 1 && lista[^1].Item2 < (bloco + 1) / 2)
        {
            var sobra = lista[^1].Item2;
            lista.RemoveAt(lista.Count - 1);
            lista[^1] = (lista[^1].Item1, lista[^1].Item2 + sobra);
        }
        return lista;
    }
}
