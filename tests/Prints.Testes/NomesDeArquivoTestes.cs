using Prints.Core.Nomes;

namespace Prints.Testes;

public class NomesDeArquivoTestes
{
    private static readonly DateTime Momento = new(2026, 11, 30, 9, 5, 7);

    [Fact]
    public void Padrao_inicial()
    {
        Assert.Equal("print_2026-11-30_09-05-07", NomesDeArquivo.Gerar("print_{data}_{hora}", new ContextoNome { Momento = Momento }));
    }

    [Fact]
    public void Todas_as_variaveis()
    {
        var ctx = new ContextoNome { Momento = Momento, Rotulo = "Erro no login", App = "chrome", Monitor = 2, Contador = 7, DigitosContador = 4 };
        Assert.Equal("Erro no login_chrome_m2_0007_2026-11-30",
            NomesDeArquivo.Gerar("{rotulo}_{app}_m{monitor}_{contador}_{data}", ctx));
    }

    [Fact]
    public void Variaveis_ignoram_maiusculas()
    {
        Assert.Equal("2026-11-30", NomesDeArquivo.Gerar("{DATA}", new ContextoNome { Momento = Momento }));
    }

    [Theory]
    [InlineData("{rotulo}_{data}", "2026-11-30")]
    [InlineData("{data}_{rotulo}_{hora}", "2026-11-30_09-05-07")]
    [InlineData("chamado - {rotulo} - {data}", "chamado - 2026-11-30")]
    public void Rotulo_vazio_nao_deixa_separador_sobrando(string padrao, string esperado)
    {
        Assert.Equal(esperado, NomesDeArquivo.Gerar(padrao, new ContextoNome { Momento = Momento }));
    }

    [Fact]
    public void Padrao_vazio_usa_o_inicial()
    {
        Assert.StartsWith("print_2026-11-30", NomesDeArquivo.Gerar("  ", new ContextoNome { Momento = Momento }));
    }

    [Fact]
    public void Padrao_que_resulta_em_nada_vira_print()
    {
        Assert.Equal("print", NomesDeArquivo.Gerar("{rotulo}", new ContextoNome()));
    }

    [Fact]
    public void Rotulo_com_caracteres_invalidos_e_higienizado()
    {
        var nome = NomesDeArquivo.Gerar("{rotulo}", new ContextoNome { Rotulo = "Cliente: X/Y? \"teste\" <1>|*" });
        Assert.Equal("Cliente- X-Y- -teste- -1---", nome);
        Assert.DoesNotContain(nome, c => "\\/:*?\"<>|".Contains(c));
    }

    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("nul", "_nul")]
    [InlineData("com1.png", "_com1.png")]
    [InlineData("LPT9 ", "_LPT9")]
    [InlineData("console", "console")]
    [InlineData("nome. . .", "nome")]
    [InlineData("  espaços   no   meio  ", "espaços no meio")]
    [InlineData("linha\nquebrada\t", "linha quebrada")]
    [InlineData("", "print")]
    [InlineData("...", "print")]
    public void Higieniza_nomes(string entrada, string esperado)
    {
        Assert.Equal(esperado, NomesDeArquivo.Higienizar(entrada));
    }

    [Fact]
    public void Limita_tamanho_do_nome()
    {
        Assert.Equal(NomesDeArquivo.MaximoNome, NomesDeArquivo.Higienizar(new string('a', 500)).Length);
    }

    [Fact]
    public void Nao_quebra_emoji_ao_cortar()
    {
        var texto = new string('a', NomesDeArquivo.MaximoNome - 1) + "😀";
        var nome = NomesDeArquivo.Higienizar(texto);
        Assert.False(char.IsHighSurrogate(nome[^1]));
    }

    [Fact]
    public void Ajusta_nome_ao_limite_do_caminho()
    {
        var pasta = "C:\\" + string.Join("\\", Enumerable.Repeat("pasta-comprida", 12)); // ~182 caracteres
        var nome = NomesDeArquivo.AjustarAoCaminho(pasta, new string('n', 120), ".png");
        var caminhoComSufixo = Path.Combine(pasta, nome + " (999).png");
        Assert.True(caminhoComSufixo.Length <= NomesDeArquivo.MaximoCaminho, $"{caminhoComSufixo.Length}");
        Assert.True(nome.Length >= 8);
    }

    [Fact]
    public void Pasta_funda_demais_gera_erro_claro()
    {
        var pasta = "C:\\" + new string('p', 250);
        var erro = Assert.Throws<PathTooLongException>(() => NomesDeArquivo.AjustarAoCaminho(pasta, "nome", ".png"));
        Assert.Contains("longo demais", erro.Message);
    }

    [Fact]
    public void Caminho_livre_numera_sem_sobrescrever()
    {
        var existentes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Path.Combine("pasta", "print.png"),
            Path.Combine("pasta", "print (2).png"),
        };
        Assert.Equal(Path.Combine("pasta", "print (3).png"), NomesDeArquivo.CaminhoLivre("pasta", "print", ".png", existentes.Contains));
        Assert.Equal(Path.Combine("pasta", "outro.png"), NomesDeArquivo.CaminhoLivre("pasta", "outro", ".png", existentes.Contains));
        Assert.Equal(Path.Combine("pasta", "PRINT (3).png"), NomesDeArquivo.CaminhoLivre("pasta", "PRINT", ".png", existentes.Contains));
    }

    [Fact]
    public void Contador_continua_do_maior_existente()
    {
        var existentes = new[] { "chamado_001", "chamado_002", "chamado_010 (2)", "outro_099", "chamado_abc", "chamado_005_extra" };
        Assert.Equal(11, NomesDeArquivo.ProximoContador("chamado_{contador}", existentes));
    }

    [Fact]
    public void Contador_com_data_e_rotulo_no_padrao()
    {
        var existentes = new[] { "Login_2026-11-29_003", "Pagamento_2026-11-30_007", "print_2026-11-30_09-00-00" };
        Assert.Equal(8, NomesDeArquivo.ProximoContador("{rotulo}_{data}_{contador}", existentes));
    }

    [Fact]
    public void Contador_comeca_em_1_em_pasta_vazia_ou_sem_contador_no_padrao()
    {
        Assert.Equal(1, NomesDeArquivo.ProximoContador("print_{contador}", []));
        Assert.Equal(1, NomesDeArquivo.ProximoContador("print_{data}", ["print_2026-11-30"]));
    }
}
