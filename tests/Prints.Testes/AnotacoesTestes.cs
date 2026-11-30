using Prints.Core.Anotacoes;
using Prints.Core.Imagem;
using Ret = Prints.Core.Imagem.Retangulo;

namespace Prints.Testes;

public class MosaicoETarjaTestes
{
    /// <summary>Imagem com ruído: cada pixel diferente do vizinho, como um texto pequeno.</summary>
    private static ImagemBgra Ruido(int largura, int altura, int semente = 42)
    {
        var rnd = new Random(semente);
        var img = new ImagemBgra(largura, altura);
        rnd.NextBytes(img.Pixels);
        for (var i = 3; i < img.Pixels.Length; i += 4) img.Pixels[i] = 255;
        return img;
    }

    [Theory]
    [InlineData(10, 10, 6)]
    [InlineData(300, 40, 8)]
    [InlineData(500, 500, 100)]
    [InlineData(3, 200, 6)]
    public void Bloco_proporcional_com_minimo_de_6(int l, int a, int esperado)
    {
        Assert.Equal(esperado, Pixels.TamanhoDoBloco(new Ret(0, 0, l, a)));
    }

    [Fact]
    public void Mosaico_substitui_todos_os_pixels_da_regiao()
    {
        var original = Ruido(120, 80);
        var img = original.Clonar();
        var regiao = new Ret(10, 10, 63, 41);

        Pixels.AplicarMosaico(img, regiao);

        // Nenhum pixel da região sobrevive (com ruído aleatório, a média de um bloco quase nunca
        // coincide com um pixel original; contamos as coincidências exatas).
        var coincidencias = 0;
        for (var y = regiao.Y; y < regiao.Baixo; y++)
            for (var x = regiao.X; x < regiao.Direita; x++)
                if (img.Pixel(x, y) == original.Pixel(x, y)) coincidencias++;
        Assert.True(coincidencias <= 1, $"{coincidencias} pixels originais sobreviveram");

        // Cada bloco é uma cor única: poucas cores distintas na região.
        var cores = new HashSet<(byte, byte, byte, byte)>();
        for (var y = regiao.Y; y < regiao.Baixo; y++)
            for (var x = regiao.X; x < regiao.Direita; x++)
                cores.Add(img.Pixel(x, y));
        var bloco = Pixels.TamanhoDoBloco(regiao);
        Assert.True(cores.Count <= Math.Ceiling(63.0 / bloco) * Math.Ceiling(41.0 / bloco));
    }

    [Fact]
    public void Mosaico_nao_mexe_fora_da_regiao()
    {
        var original = Ruido(60, 60);
        var img = original.Clonar();
        var regiao = new Ret(20, 20, 20, 20);
        Pixels.AplicarMosaico(img, regiao);

        for (var y = 0; y < 60; y++)
            for (var x = 0; x < 60; x++)
                if (!regiao.Contem(x, y)) Assert.Equal(original.Pixel(x, y), img.Pixel(x, y));
    }

    [Fact]
    public void Mosaico_nao_deixa_faixa_fina_na_borda()
    {
        // 25 px com bloco 6 daria 4 blocos + 1 px de sobra; a sobra vai para o último bloco.
        Assert.Equal([(0, 6), (6, 6), (12, 6), (18, 7)], Pixels.Divisoes(25, 6));
        Assert.Equal([(0, 6), (6, 6), (12, 3)], Pixels.Divisoes(15, 6));
        Assert.Equal([(0, 4)], Pixels.Divisoes(4, 6));
    }

    [Fact]
    public void Mosaico_fora_da_imagem_e_ignorado_ou_recortado()
    {
        var img = Ruido(20, 20);
        Pixels.AplicarMosaico(img, new Ret(100, 100, 10, 10));
        Pixels.AplicarMosaico(img, new Ret(-5, -5, 12, 12)); // não lança
    }

    [Fact]
    public void Tarja_pinta_solido_e_opaco()
    {
        var img = Ruido(30, 30);
        Pixels.AplicarTarja(img, new Ret(5, 5, 10, 10), Cor.Preto);
        for (var y = 5; y < 15; y++)
            for (var x = 5; x < 15; x++)
                Assert.Equal((0, 0, 0, 255), img.Pixel(x, y));
    }
}

public class GeometriaSetaTestes
{
    [Fact]
    public void Haste_termina_na_base_da_ponta_e_nao_atravessa()
    {
        var g = GeometriaSeta.Calcular(new Ponto(0, 0), new Ponto(200, 0), espessura: 4);

        var tamanhoPonta = Math.Max(10, 4 * GeometriaSeta.FatorComprimentoPonta);
        Assert.Equal(new Ponto(200, 0), g.Ponta);
        Assert.Equal(200 - tamanhoPonta, g.HasteFim.X, 6);
        Assert.Equal(0, g.HasteFim.Y, 6);

        // A base do triângulo passa exatamente pelo fim da haste.
        var baseCentro = new Ponto((g.BaseEsquerda.X + g.BaseDireita.X) / 2, (g.BaseEsquerda.Y + g.BaseDireita.Y) / 2);
        Assert.Equal(g.HasteFim.X, baseCentro.X, 6);
        Assert.Equal(g.HasteFim.Y, baseCentro.Y, 6);
        Assert.True(g.HasteFim.DistanciaAte(g.HasteInicio) < g.Ponta.DistanciaAte(g.HasteInicio));
    }

    [Fact]
    public void Ponta_acompanha_a_direcao_em_diagonal()
    {
        var g = GeometriaSeta.Calcular(new Ponto(100, 100), new Ponto(0, 0), espessura: 6);
        Assert.True(g.HasteFim.X > 0 && g.HasteFim.Y > 0);
        Assert.Equal(g.HasteFim.X, g.HasteFim.Y, 6); // continua na diagonal
        Assert.Equal(g.Ponta.DistanciaAte(g.BaseEsquerda), g.Ponta.DistanciaAte(g.BaseDireita), 6);
    }

    [Fact]
    public void Seta_curta_nao_fica_so_ponta_invertida()
    {
        var g = GeometriaSeta.Calcular(new Ponto(0, 0), new Ponto(20, 0), espessura: 10);
        Assert.True(g.HasteFim.X >= 0 && g.HasteFim.X < 20);
    }
}

public class DocumentoAnotacoesTestes
{
    private static ImagemBgra Branca(int l = 200, int a = 100)
    {
        var img = new ImagemBgra(l, a);
        Array.Fill(img.Pixels, (byte)255);
        return img;
    }

    [Fact]
    public void Ordem_de_desenho_borrao_tarja_formas_seta_passo_texto()
    {
        var anotacoes = new Anotacao[]
        {
            new Texto(new Ponto(0, 0), "a"),
            new Seta(new Ponto(0, 0), new Ponto(10, 10)),
            new Tarja(new Caixa(0, 0, 5, 5)),
            new Moldura(new Caixa(0, 0, 5, 5)),
            new Passo(new Ponto(5, 5), 1),
            new Mosaico(new Caixa(0, 0, 5, 5)),
            new Destaque(new Caixa(0, 0, 5, 5)),
            new Mosaico(new Caixa(10, 0, 5, 5)),
        };

        var ordem = DocumentoAnotacoes.OrdemDeDesenho(anotacoes).Select(a => a.GetType().Name).ToList();

        Assert.Equal(["Mosaico", "Mosaico", "Tarja", "Destaque", "Moldura", "Seta", "Passo", "Texto"], ordem);
    }

    [Fact]
    public void Exportacao_aplica_mosaico_nos_pixels_e_seta_fica_fora_dos_pixels()
    {
        var original = Branca();
        // "Dado pessoal": um pixel preto dentro da área que será borrada.
        original.DefinirPixel(50, 50, 0, 0, 0);
        var doc = new DocumentoAnotacoes(original);
        doc.Adicionar(new Seta(new Ponto(0, 50), new Ponto(100, 50)));
        doc.Adicionar(new Mosaico(new Caixa(40, 40, 30, 30)));

        var pixels = doc.RenderizarPixels();

        Assert.NotEqual((0, 0, 0, 255), pixels.Pixel(50, 50));               // dado borrado de verdade
        Assert.Equal((0, 0, 0, 255), original.Pixel(50, 50));                // original intacto em memória
        Assert.Equal([typeof(Seta)], doc.AnotacoesVetoriais().Select(a => a.GetType())); // seta desenhada depois, nítida
    }

    [Fact]
    public void Exportacao_respeita_recorte()
    {
        var doc = new DocumentoAnotacoes(Branca(200, 100));
        doc.Adicionar(new Tarja(new Caixa(0, 0, 20, 20)));
        doc.DefinirRecorte(new Ret(10, 10, 50, 40));

        var pixels = doc.RenderizarPixels();

        Assert.Equal((50, 40), (pixels.Largura, pixels.Altura));
        Assert.Equal((0, 0, 0, 255), pixels.Pixel(0, 0));      // parte da tarja dentro do recorte
        Assert.Equal((255, 255, 255, 255), pixels.Pixel(15, 15));
    }

    [Fact]
    public void Desfazer_e_refazer_ilimitados()
    {
        var doc = new DocumentoAnotacoes(Branca());
        for (var i = 0; i < 500; i++) doc.Adicionar(new Linha(new Ponto(i, 0), new Ponto(i, 10)));
        for (var i = 0; i < 500; i++) doc.Desfazer();
        Assert.Empty(doc.Anotacoes);
        Assert.False(doc.PodeDesfazer);
        for (var i = 0; i < 500; i++) doc.Refazer();
        Assert.Equal(500, doc.Anotacoes.Count);
    }

    [Fact]
    public void Nova_acao_apaga_o_refazer()
    {
        var doc = new DocumentoAnotacoes(Branca());
        doc.Adicionar(new Linha(new Ponto(0, 0), new Ponto(1, 1)));
        doc.Desfazer();
        doc.Adicionar(new Moldura(new Caixa(0, 0, 3, 3)));
        Assert.False(doc.PodeRefazer);
    }

    [Fact]
    public void Editar_mover_remover_limpar_e_recorte_podem_ser_desfeitos()
    {
        var doc = new DocumentoAnotacoes(Branca());
        var caixa = new Moldura(new Caixa(0, 0, 10, 10));
        doc.Adicionar(caixa);
        doc.Substituir(caixa.Mover(5, 5) with { Cor = Cor.Amarelo });
        Assert.Equal(new Caixa(5, 5, 10, 10), ((Moldura)doc.Anotacoes[0]).Area);

        doc.DefinirRecorte(new Ret(0, 0, 50, 50));
        doc.Limpar();
        Assert.Empty(doc.Anotacoes);
        Assert.NotNull(doc.Recorte);

        doc.Desfazer(); // limpar
        doc.Desfazer(); // recorte
        Assert.Null(doc.Recorte);
        doc.Desfazer(); // edição
        Assert.Equal(Cor.Vermelho, doc.Anotacoes[0].Cor);
        doc.Remover(caixa.Id);
        Assert.Empty(doc.Anotacoes);
    }

    [Fact]
    public void Tem_borrao_so_conta_dentro_da_area_final()
    {
        var doc = new DocumentoAnotacoes(Branca(200, 100));
        Assert.False(doc.TemBorrao);
        doc.Adicionar(new Moldura(new Caixa(0, 0, 10, 10)));
        Assert.False(doc.TemBorrao);
        doc.Adicionar(new Mosaico(new Caixa(150, 0, 20, 20)));
        Assert.True(doc.TemBorrao);
        doc.DefinirRecorte(new Ret(0, 0, 100, 100)); // o borrão ficou fora do recorte
        Assert.False(doc.TemBorrao);
    }

    [Fact]
    public void Passos_numerados_em_sequencia()
    {
        var doc = new DocumentoAnotacoes(Branca());
        Assert.Equal(1, doc.ProximoPasso());
        doc.Adicionar(new Passo(new Ponto(1, 1), doc.ProximoPasso()));
        doc.Adicionar(new Passo(new Ponto(2, 2), doc.ProximoPasso()));
        Assert.Equal(3, doc.ProximoPasso());
    }

    [Fact]
    public void Recorte_igual_a_imagem_inteira_vira_sem_recorte()
    {
        var doc = new DocumentoAnotacoes(Branca(200, 100));
        doc.DefinirRecorte(new Ret(-10, -10, 500, 500));
        Assert.Null(doc.Recorte);
    }

    [Fact]
    public void Cor_le_e_escreve_hex()
    {
        Assert.True(Cor.TentarLer("#E51C23", out var c));
        Assert.Equal(Cor.Vermelho, c);
        Assert.Equal("#FFE51C23", c.ToString());
        Assert.False(Cor.TentarLer("xyz", out _));
    }
}
