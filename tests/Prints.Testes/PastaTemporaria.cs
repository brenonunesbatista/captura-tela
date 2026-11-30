namespace Prints.Testes;

/// <summary>Pasta temporária apagada ao final do teste.</summary>
internal sealed class PastaTemporaria : IDisposable
{
    public PastaTemporaria()
    {
        Caminho = Path.Combine(Path.GetTempPath(), "prints-testes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Caminho);
    }

    public string Caminho { get; }

    public void Dispose()
    {
        try { Directory.Delete(Caminho, recursive: true); } catch (IOException) { }
    }
}

internal sealed class LogDeTeste : Prints.Core.Servicos.ILog
{
    public List<string> Linhas { get; } = [];
    public void Info(string mensagem) => Linhas.Add("INFO " + mensagem);
    public void Aviso(string mensagem) => Linhas.Add("AVISO " + mensagem);
    public void Erro(string mensagem, Exception? excecao = null) => Linhas.Add("ERRO " + mensagem);
}
