using Prints.Armazenamento;
using Prints.Core.Configuracao;
using Prints.Core.Nomes;
using Prints.Core.Servicos;

namespace Prints.Testes;

public class ServicoPastasTestes
{
    private static (ServicoConfiguracoes Config, ServicoPastas Pastas) Criar(PastaTemporaria pasta)
    {
        var config = new ServicoConfiguracoes(new CaminhosApp(Path.Combine(pasta.Caminho, "app")), new LogDeTeste());
        return (config, new ServicoPastas(config));
    }

    [Fact]
    public void Pasta_padrao_e_imagens_prints_quando_nao_configurada()
    {
        using var pasta = new PastaTemporaria();
        var (_, pastas) = Criar(pasta);
        Assert.Equal(CaminhosApp.PastaPadraoDosPrints(), pastas.PastaPadrao);
        Assert.EndsWith("Prints", pastas.PastaPadrao);
    }

    [Fact]
    public void Lembrar_ultima_pasta_ou_voltar_a_padrao()
    {
        using var pasta = new PastaTemporaria();
        var (config, pastas) = Criar(pasta);
        config.Atualizar(c => c.PastaPadrao = "/p/padrao");
        pastas.RegistrarUso("/p/chamados");

        Assert.Equal("/p/padrao", pastas.PastaInicial());
        config.Atualizar(c => c.LembrarUltimaPasta = true);
        Assert.Equal("/p/chamados", pastas.PastaInicial());
    }

    [Fact]
    public void Subpasta_por_data()
    {
        using var pasta = new PastaTemporaria();
        var (config, pastas) = Criar(pasta);
        var dia = new DateTime(2026, 11, 30, 10, 0, 0);
        Assert.Equal("/p", pastas.PastaDestino("/p", dia));
        config.Atualizar(c => c.SubpastaPorData = true);
        Assert.Equal(Path.Combine("/p", "2026-11-30"), pastas.PastaDestino("/p", dia));
    }

    [Fact]
    public void Recentes_mais_nova_primeiro_sem_repetir_e_limitadas()
    {
        using var pasta = new PastaTemporaria();
        var (config, pastas) = Criar(pasta);
        for (var i = 0; i < 15; i++) pastas.RegistrarUso($"/p/{i}");
        pastas.RegistrarUso("/p/3/");

        Assert.Equal("/p/3/", config.Atual.Recentes[0]);
        Assert.Equal(Configuracoes.MaximoRecentes, config.Atual.Recentes.Count);
        Assert.Single(config.Atual.Recentes, r => r.TrimEnd('/') == "/p/3");
    }

    [Fact]
    public void Favoritas_adicionar_renomear_mover_remover()
    {
        using var pasta = new PastaTemporaria();
        var (config, pastas) = Criar(pasta);
        pastas.AdicionarFavorita("/p/a", "Cliente X");
        pastas.AdicionarFavorita("/p/b", "Chamados");
        pastas.AdicionarFavorita("/p/c");
        pastas.AdicionarFavorita("/p/a/", "Cliente X novo"); // mesma pasta: só troca o apelido

        Assert.Equal(["Cliente X novo", "Chamados", "c"], config.Atual.Favoritas.Select(f => f.Apelido));

        pastas.MoverFavorita("/p/c", -5);
        Assert.Equal(["/p/c", "/p/a", "/p/b"], config.Atual.Favoritas.Select(f => f.Caminho));

        pastas.RemoverFavorita("/p/a");
        Assert.Equal(["/p/c", "/p/b"], config.Atual.Favoritas.Select(f => f.Caminho));
    }

    [Fact]
    public void Opcoes_listam_padrao_favoritas_com_numero_e_recentes_sem_repetir()
    {
        using var pasta = new PastaTemporaria();
        var (config, pastas) = Criar(pasta);
        config.Atualizar(c => c.PastaPadrao = "/p/padrao");
        pastas.AdicionarFavorita("/p/fav1", "Um");
        pastas.AdicionarFavorita("/p/fav2", "Dois");
        pastas.RegistrarUso("/p/fav1");
        pastas.RegistrarUso("/p/outra");
        pastas.RegistrarUso("/p/padrao");

        var opcoes = pastas.Opcoes();

        Assert.Equal([TipoOpcaoPasta.Padrao, TipoOpcaoPasta.Favorita, TipoOpcaoPasta.Favorita, TipoOpcaoPasta.Recente], opcoes.Select(o => o.Tipo));
        Assert.Equal([null, 1, 2, null], opcoes.Select(o => o.AtalhoNumerico));
        Assert.Equal("/p/outra", opcoes[^1].Caminho);
    }
}

public class ServicoNomesTestes
{
    [Fact]
    public void Contador_olha_a_pasta_de_destino()
    {
        using var pasta = new PastaTemporaria();
        var config = new ServicoConfiguracoes(new CaminhosApp(Path.Combine(pasta.Caminho, "app")), new LogDeTeste());
        config.Atualizar(c => { c.PadraoNome = "chamado_{contador}"; c.DigitosContador = 2; });
        var destino = Directory.CreateDirectory(Path.Combine(pasta.Caminho, "prints")).FullName;
        File.WriteAllBytes(Path.Combine(destino, "chamado_04.png"), [1]);

        var nomes = new ServicoNomes(config, new LogDeTeste());

        Assert.Equal("chamado_05", nomes.GerarNome(new ContextoNome(), destino));
        Assert.Equal("chamado_01", nomes.GerarNome(new ContextoNome(), Path.Combine(pasta.Caminho, "nao-existe")));
    }
}

public class ServicoSalvarTestes
{
    private static ServicoSalvar Criar(PastaTemporaria pasta, QuandoArquivoExiste politica = QuandoArquivoExiste.Numerar)
    {
        var config = new ServicoConfiguracoes(new CaminhosApp(Path.Combine(pasta.Caminho, "app")), new LogDeTeste());
        config.Atualizar(c => c.QuandoArquivoExiste = politica);
        return new ServicoSalvar(config, new LogDeTeste());
    }

    [Fact]
    public async Task Salva_criando_a_pasta_e_sem_deixar_temporario()
    {
        using var pasta = new PastaTemporaria();
        var destino = Path.Combine(pasta.Caminho, "novos", "2026-11-30");

        var r = await Criar(pasta).SalvarAsync([1, 2, 3], destino, "print", ".png");

        Assert.True(r.Sucesso, r.Mensagem);
        Assert.Equal(Path.Combine(destino, "print.png"), r.Caminho);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(r.Caminho!));
        Assert.Empty(Directory.GetFiles(destino, "*.prints-tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Nunca_sobrescreve_em_silencio()
    {
        using var pasta = new PastaTemporaria();
        var servico = Criar(pasta);
        File.WriteAllBytes(Path.Combine(pasta.Caminho, "print.png"), [9]);

        var r2 = await servico.SalvarAsync([2], pasta.Caminho, "print", ".png");
        var r3 = await servico.SalvarAsync([3], pasta.Caminho, "print", ".png");

        Assert.Equal(Path.Combine(pasta.Caminho, "print (2).png"), r2.Caminho);
        Assert.Equal(Path.Combine(pasta.Caminho, "print (3).png"), r3.Caminho);
        Assert.Equal([9], File.ReadAllBytes(Path.Combine(pasta.Caminho, "print.png")));
    }

    [Theory]
    [InlineData(DecisaoArquivoExistente.Numerar, "print (2).png", new byte[] { 9 })]
    [InlineData(DecisaoArquivoExistente.Substituir, "print.png", new byte[] { 5 })]
    public async Task Perguntar_respeita_a_decisao(DecisaoArquivoExistente decisao, string esperado, byte[] originalDepois)
    {
        using var pasta = new PastaTemporaria();
        var original = Path.Combine(pasta.Caminho, "print.png");
        File.WriteAllBytes(original, [9]);
        string? perguntado = null;

        var r = await Criar(pasta, QuandoArquivoExiste.Perguntar)
            .SalvarAsync([5], pasta.Caminho, "print", ".png", c => { perguntado = c; return decisao; });

        Assert.Equal(original, perguntado);
        Assert.Equal(Path.Combine(pasta.Caminho, esperado), r.Caminho);
        Assert.Equal(originalDepois, File.ReadAllBytes(original));
    }

    [Fact]
    public async Task Perguntar_e_cancelar_nao_grava_nada()
    {
        using var pasta = new PastaTemporaria();
        File.WriteAllBytes(Path.Combine(pasta.Caminho, "print.png"), [9]);

        var r = await Criar(pasta, QuandoArquivoExiste.Perguntar)
            .SalvarAsync([5], pasta.Caminho, "print", ".png", _ => DecisaoArquivoExistente.Cancelar);

        Assert.False(r.Sucesso);
        Assert.Equal(TipoErroSalvar.Cancelado, r.Erro);
        Assert.Single(Directory.GetFiles(pasta.Caminho));
    }

    [Fact]
    public async Task Nome_invalido_e_higienizado_ao_salvar()
    {
        using var pasta = new PastaTemporaria();
        var r = await Criar(pasta).SalvarAsync([1], pasta.Caminho, "chamado: 123/abc?", ".png");
        Assert.Equal(Path.Combine(pasta.Caminho, "chamado- 123-abc-.png"), r.Caminho);
    }

    [Fact]
    public async Task Pasta_que_e_arquivo_vira_erro_claro_sem_excecao()
    {
        using var pasta = new PastaTemporaria();
        var arquivo = Path.Combine(pasta.Caminho, "sou-arquivo");
        File.WriteAllBytes(arquivo, [1]);

        var r = await Criar(pasta).SalvarAsync([1], Path.Combine(arquivo, "sub"), "print", ".png");

        Assert.False(r.Sucesso);
        Assert.Contains("A imagem continua aberta", r.Mensagem);
    }

    [Theory]
    [InlineData(TipoErroSalvar.SemPermissao, "permissão")]
    [InlineData(TipoErroSalvar.DiscoCheio, "cheio")]
    [InlineData(TipoErroSalvar.CaminhoLongo, "longo")]
    [InlineData(TipoErroSalvar.PastaIndisponivel, "não está disponível")]
    public void Classifica_erros_com_mensagem_util(TipoErroSalvar tipo, string trecho)
    {
        Exception ex = tipo switch
        {
            TipoErroSalvar.SemPermissao => new UnauthorizedAccessException(),
            TipoErroSalvar.DiscoCheio => new IOException("cheio", unchecked((int)0x80070070)),
            TipoErroSalvar.CaminhoLongo => new PathTooLongException(),
            _ => new IOException("rede", unchecked((int)0x80070035)),
        };
        var (t, msg) = ServicoSalvar.Classificar(ex, @"\\servidor\prints");
        Assert.Equal(tipo, t);
        Assert.Contains(trecho, msg);
        Assert.Contains("A imagem continua aberta", msg);
    }
}
