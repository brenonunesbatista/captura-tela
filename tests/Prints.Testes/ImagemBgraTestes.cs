using Prints.Core.Imagem;

namespace Prints.Testes;

public class ImagemBgraTestes
{
    [Fact]
    public void Recorta_regiao_com_os_pixels_certos()
    {
        var img = new ImagemBgra(4, 3);
        for (var y = 0; y < 3; y++)
            for (var x = 0; x < 4; x++)
                img.DefinirPixel(x, y, (byte)x, (byte)y, 0);

        var recorte = img.Recortar(new Retangulo(1, 1, 2, 2));

        Assert.Equal((2, 2), (recorte.Largura, recorte.Altura));
        Assert.Equal((1, 1, 0, 255), recorte.Pixel(0, 0));
        Assert.Equal((2, 2, 0, 255), recorte.Pixel(1, 1));
    }

    [Fact]
    public void Recorte_fora_da_imagem_e_ajustado_aos_limites()
    {
        var recorte = new ImagemBgra(10, 10).Recortar(new Retangulo(-5, 8, 8, 10));
        Assert.Equal((3, 2), (recorte.Largura, recorte.Altura));
    }

    [Fact]
    public void Detecta_imagem_preta_de_janela_protegida()
    {
        var preta = new ImagemBgra(200, 100);
        for (var i = 3; i < preta.Pixels.Length; i += 4) preta.Pixels[i] = 255;
        Assert.True(preta.EhPraticamentePreta());

        preta.DefinirPixel(0, 0, 200, 200, 200);
        Assert.False(preta.EhPraticamentePreta());
    }

    [Fact]
    public void Retangulo_entre_pontos_em_qualquer_direcao_e_coordenadas_negativas()
    {
        Assert.Equal(new Retangulo(-1920, -10, 1930, 30), Retangulo.EntrePontos(10, 20, -1920, -10));
        Assert.True(new Retangulo(0, 0, 10, 10).Intersecao(new Retangulo(20, 20, 5, 5)).Vazio);
    }
}
