using Prints.Armazenamento;
using Prints.Core.Servicos;

namespace Prints.Testes;

public class HistoricoTestes
{
    private static (ServicoHistorico Hist, CaminhosApp Caminhos, string PastaUsuario) Criar(PastaTemporaria pasta)
    {
        var caminhos = new CaminhosApp(Path.Combine(pasta.Caminho, "app"));
        var usuario = Directory.CreateDirectory(Path.Combine(pasta.Caminho, "prints")).FullName;
        return (new ServicoHistorico(caminhos, new LogDeTeste()), caminhos, usuario);
    }

    private static string ArquivoDoUsuario(string pasta, string nome)
    {
        var caminho = Path.Combine(pasta, nome);
        File.WriteAllBytes(caminho, [1, 2, 3]);
        return caminho;
    }

    [Fact]
    public void Registra_mais_novo_primeiro_e_persiste()
    {
        using var pasta = new PastaTemporaria();
        var (hist, caminhos, usuario) = Criar(pasta);
        hist.RegistrarSalvo(ArquivoDoUsuario(usuario, "a.png"), 10, 10, [9]);
        hist.RegistrarSalvo(ArquivoDoUsuario(usuario, "b.png"), 20, 20, [9]);

        Assert.Equal(["b.png", "a.png"], hist.Itens.Select(i => i.Nome));
        Assert.True(File.Exists(hist.CaminhoMiniatura(hist.Itens[0])));

        var relido = new ServicoHistorico(caminhos, new LogDeTeste());
        Assert.Equal(["b.png", "a.png"], relido.Itens.Select(i => i.Nome));
        Assert.Equal(20, relido.Itens[0].Largura);
    }

    [Fact]
    public void Limite_de_itens_apaga_so_miniaturas_antigas()
    {
        using var pasta = new PastaTemporaria();
        var (hist, caminhos, usuario) = Criar(pasta);
        var primeiro = ArquivoDoUsuario(usuario, "primeiro.png");
        hist.RegistrarSalvo(primeiro, 1, 1, [9]);
        for (var i = 0; i < ServicoHistorico.MaximoItens; i++) hist.RegistrarSalvo(primeiro, 1, 1, [9]);

        Assert.Equal(ServicoHistorico.MaximoItens, hist.Itens.Count);
        Assert.Equal(ServicoHistorico.MaximoItens, Directory.GetFiles(caminhos.Miniaturas).Length);
        Assert.True(File.Exists(primeiro)); // o arquivo do usuário nunca é apagado
    }

    [Fact]
    public void Renomear_muda_o_arquivo_e_o_indice_sem_sobrescrever()
    {
        using var pasta = new PastaTemporaria();
        var (hist, _, usuario) = Criar(pasta);
        var item = hist.RegistrarSalvo(ArquivoDoUsuario(usuario, "print.png"), 1, 1, [9]);
        ArquivoDoUsuario(usuario, "chamado 123.png");

        var novo = hist.Renomear(item.Id, "chamado: 123");

        Assert.Equal(Path.Combine(usuario, "chamado- 123.png"), novo);
        Assert.True(File.Exists(novo));
        Assert.False(File.Exists(Path.Combine(usuario, "print.png")));
        Assert.Equal(novo, hist.Itens[0].Caminho);

        var outro = hist.Renomear(item.Id, "chamado 123.png"); // já existe: vira (2)
        Assert.Equal(Path.Combine(usuario, "chamado 123 (2).png"), outro);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(usuario, "chamado 123.png")));
    }

    [Fact]
    public void Renomear_arquivo_sumido_da_erro_claro()
    {
        using var pasta = new PastaTemporaria();
        var (hist, _, usuario) = Criar(pasta);
        var caminho = ArquivoDoUsuario(usuario, "x.png");
        var item = hist.RegistrarSalvo(caminho, 1, 1, [9]);
        File.Delete(caminho);

        Assert.False(hist.ArquivoExiste(hist.Itens[0]));
        var erro = Assert.Throws<FileNotFoundException>(() => hist.Renomear(item.Id, "y"));
        Assert.Contains("movido ou apagado", erro.Message);
    }

    [Fact]
    public void Mover_para_outra_pasta()
    {
        using var pasta = new PastaTemporaria();
        var (hist, _, usuario) = Criar(pasta);
        var item = hist.RegistrarSalvo(ArquivoDoUsuario(usuario, "x.png"), 1, 1, [9]);
        var destino = Path.Combine(pasta.Caminho, "outra");

        var novo = hist.Mover(item.Id, destino);

        Assert.Equal(Path.Combine(destino, "x.png"), novo);
        Assert.True(File.Exists(novo));
        Assert.Equal(destino, hist.Itens[0].Pasta);
    }

    [Fact]
    public void Copiado_guarda_imagem_final_interna_e_remove_ao_tirar_do_indice()
    {
        using var pasta = new PastaTemporaria();
        var (hist, _, _) = Criar(pasta);
        var item = hist.RegistrarCopiado([7, 7], 5, 5, [9]);

        Assert.True(item.SoCopiado);
        Assert.StartsWith(hist.PastaCopiados, item.Caminho);
        Assert.Equal([7, 7], File.ReadAllBytes(item.Caminho));
        Assert.Throws<InvalidOperationException>(() => hist.Renomear(item.Id, "x"));

        hist.RemoverDoIndice(item.Id);
        Assert.False(File.Exists(item.Caminho));
        Assert.Empty(hist.Itens);
    }

    [Fact]
    public void Limpar_apaga_indice_e_miniaturas_mas_nunca_arquivos_do_usuario()
    {
        using var pasta = new PastaTemporaria();
        var (hist, caminhos, usuario) = Criar(pasta);
        var arquivo = ArquivoDoUsuario(usuario, "importante.png");
        hist.RegistrarSalvo(arquivo, 1, 1, [9]);
        hist.RegistrarCopiado([1], 1, 1, [9]);

        hist.Limpar();

        Assert.Empty(hist.Itens);
        Assert.Empty(Directory.GetFiles(caminhos.Miniaturas));
        Assert.Empty(Directory.GetFiles(hist.PastaCopiados));
        Assert.True(File.Exists(arquivo));
        Assert.Empty(new ServicoHistorico(caminhos, new LogDeTeste()).Itens);
    }

    [Fact]
    public void Indice_corrompido_comeca_vazio()
    {
        using var pasta = new PastaTemporaria();
        var caminhos = new CaminhosApp(pasta.Caminho);
        File.WriteAllText(caminhos.Historico, "[{ quebrado");
        var hist = new ServicoHistorico(caminhos, new LogDeTeste());
        Assert.Empty(hist.Itens);
        Assert.Single(Directory.GetFiles(pasta.Caminho, "historico.json.corrompido-*"));
    }
}
