using Prints.Armazenamento;
using Prints.Core.Configuracao;

namespace Prints.Testes;

public class ConfiguracoesTestes
{
    [Fact]
    public void Primeira_execucao_usa_padroes_sem_criar_arquivo()
    {
        using var pasta = new PastaTemporaria();
        var caminhos = new CaminhosApp(pasta.Caminho);
        var servico = new ServicoConfiguracoes(caminhos, new LogDeTeste());

        Assert.Equal("print_{data}_{hora}", servico.Atual.PadraoNome);
        Assert.Equal(FormatoImagem.Png, servico.Atual.Formato);
        Assert.True(servico.Atual.AvisarSemBorrao);
        Assert.False(File.Exists(caminhos.Configuracoes));
    }

    [Fact]
    public void Grava_e_relê_alteracoes()
    {
        using var pasta = new PastaTemporaria();
        var caminhos = new CaminhosApp(pasta.Caminho);
        var servico = new ServicoConfiguracoes(caminhos, new LogDeTeste());
        var disparos = 0;
        servico.Alterado += (_, _) => disparos++;

        servico.Atualizar(c =>
        {
            c.PadraoNome = "{rotulo}_{data}";
            c.Formato = FormatoImagem.Jpg;
            c.Favoritas.Add(new PastaFavorita { Apelido = "Chamados", Caminho = @"D:\Chamados" });
            c.Atalhos["captura.area"] = "PrintScreen";
        });

        Assert.Equal(1, disparos);
        Assert.Contains("\"Jpg\"", File.ReadAllText(caminhos.Configuracoes));

        var relido = new ServicoConfiguracoes(caminhos, new LogDeTeste()).Atual;
        Assert.Equal("{rotulo}_{data}", relido.PadraoNome);
        Assert.Equal(FormatoImagem.Jpg, relido.Formato);
        Assert.Equal("Chamados", Assert.Single(relido.Favoritas).Apelido);
        Assert.Equal("PrintScreen", relido.Atalhos["CAPTURA.AREA"]);
    }

    [Fact]
    public void Arquivo_corrompido_nao_impede_abrir_e_e_guardado()
    {
        using var pasta = new PastaTemporaria();
        var caminhos = new CaminhosApp(pasta.Caminho);
        File.WriteAllText(caminhos.Configuracoes, "{ isto não é json");
        var log = new LogDeTeste();

        var servico = new ServicoConfiguracoes(caminhos, log);

        Assert.Equal(Configuracoes.PadraoNomeInicial, servico.Atual.PadraoNome);
        Assert.Contains(log.Linhas, l => l.StartsWith("ERRO"));
        Assert.Single(Directory.GetFiles(pasta.Caminho, "settings.json.corrompido-*"));
    }

    [Fact]
    public void Campos_desconhecidos_e_ausentes_sao_tolerados()
    {
        using var pasta = new PastaTemporaria();
        var caminhos = new CaminhosApp(pasta.Caminho);
        File.WriteAllText(caminhos.Configuracoes, """{ "CampoDoFuturo": 1, "QualidadeJpg": 70, }""");

        var atual = new ServicoConfiguracoes(caminhos, new LogDeTeste()).Atual;

        Assert.Equal(70, atual.QualidadeJpg);
        Assert.Equal(Configuracoes.PadraoNomeInicial, atual.PadraoNome);
    }

    [Fact]
    public void Normalizar_corrige_valores_fora_da_faixa()
    {
        var c = new Configuracoes
        {
            PadraoNome = "  ",
            DigitosContador = 99,
            QualidadeJpg = 0,
            AtrasoSegundos = -5,
            Favoritas = [new() { Caminho = @"C:\Clientes\Cliente X\" }, new() { Caminho = "  " }],
            Recentes = [@"C:\a", @"c:\A", "", @"C:\b"],
        };

        c.Normalizar();

        Assert.Equal(Configuracoes.PadraoNomeInicial, c.PadraoNome);
        Assert.Equal(6, c.DigitosContador);
        Assert.Equal(10, c.QualidadeJpg);
        Assert.Equal(1, c.AtrasoSegundos);
        Assert.Equal("Cliente X", Assert.Single(c.Favoritas).Apelido);
        Assert.Equal([@"C:\a", @"C:\b"], c.Recentes);
    }

    [Fact]
    public void Recentes_ficam_limitados()
    {
        var c = new Configuracoes { Recentes = Enumerable.Range(1, 30).Select(i => $"C:\\p{i}").ToList() };
        c.Normalizar();
        Assert.Equal(Configuracoes.MaximoRecentes, c.Recentes.Count);
    }

    [Fact]
    public void Alteracao_que_falha_nao_deixa_configuracao_pela_metade()
    {
        using var pasta = new PastaTemporaria();
        var servico = new ServicoConfiguracoes(new CaminhosApp(pasta.Caminho), new LogDeTeste());

        Assert.Throws<InvalidOperationException>(() => servico.Atualizar(c =>
        {
            c.PadraoNome = "meio";
            throw new InvalidOperationException();
        }));

        Assert.Equal(Configuracoes.PadraoNomeInicial, servico.Atual.PadraoNome);
    }
}

public class SubstituirConfiguracoesTestes
{
    [Fact]
    public void Substituir_grava_copia_independente()
    {
        using var pasta = new PastaTemporaria();
        var caminhos = new CaminhosApp(pasta.Caminho);
        var servico = new ServicoConfiguracoes(caminhos, new LogDeTeste());

        var edicao = ServicoConfiguracoes.Clonar(servico.Atual);
        edicao.SubpastaPorData = true;
        Assert.False(servico.Atual.SubpastaPorData); // editar a cópia não afeta as atuais

        servico.Substituir(edicao);
        edicao.SubpastaPorData = false; // mexer depois também não afeta

        Assert.True(servico.Atual.SubpastaPorData);
        Assert.True(new ServicoConfiguracoes(caminhos, new LogDeTeste()).Atual.SubpastaPorData);
    }
}
