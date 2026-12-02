using Prints.Armazenamento;

namespace Prints.Testes;

public class LogArquivoTestes
{
    [Fact]
    public void Escreve_e_rotaciona_por_tamanho()
    {
        using var pasta = new PastaTemporaria();
        var caminhos = new CaminhosApp(pasta.Caminho);
        var log = new LogArquivo(caminhos, tamanhoMaximoBytes: 200, arquivosAntigos: 2);

        for (var i = 0; i < 40; i++) log.Info($"evento {i:00} " + new string('x', 20));

        var arquivos = Directory.GetFiles(caminhos.Logs).Select(Path.GetFileName).Order().ToList();
        Assert.Equal(["prints.1.log", "prints.2.log", "prints.log"], arquivos);
        Assert.All(Directory.GetFiles(caminhos.Logs), f => Assert.True(new FileInfo(f).Length < 400));
        Assert.Contains("evento 39", File.ReadAllText(Path.Combine(caminhos.Logs, "prints.log")));
    }

    [Fact]
    public void Erro_registra_tipo_da_excecao()
    {
        using var pasta = new PastaTemporaria();
        var caminhos = new CaminhosApp(pasta.Caminho);
        new LogArquivo(caminhos).Erro("falhou", new IOException("disco cheio"));
        var texto = File.ReadAllText(Path.Combine(caminhos.Logs, "prints.log"));
        Assert.Contains("[ERRO] falhou", texto);
        Assert.Contains("IOException: disco cheio", texto);
    }
}
