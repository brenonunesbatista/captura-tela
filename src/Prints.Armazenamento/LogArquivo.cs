using Prints.Core.Servicos;

namespace Prints.Armazenamento;

/// <summary>
/// Log em texto puro em %LOCALAPPDATA%\Prints\logs\prints.log, com rotação por tamanho
/// (prints.log, prints.1.log ... prints.N.log). Falha ao escrever no log nunca derruba o app.
/// </summary>
public sealed class LogArquivo : ILog
{
    private readonly string _arquivo;
    private readonly long _tamanhoMaximo;
    private readonly int _arquivosAntigos;
    private readonly object _trava = new();

    public LogArquivo(CaminhosApp caminhos, long tamanhoMaximoBytes = 1024 * 1024, int arquivosAntigos = 3)
    {
        _arquivo = Path.Combine(caminhos.Logs, "prints.log");
        _tamanhoMaximo = tamanhoMaximoBytes;
        _arquivosAntigos = Math.Max(1, arquivosAntigos);
    }

    public void Info(string mensagem) => Escrever("INFO", mensagem, null);
    public void Aviso(string mensagem) => Escrever("AVISO", mensagem, null);
    public void Erro(string mensagem, Exception? excecao = null) => Escrever("ERRO", mensagem, excecao);

    private void Escrever(string nivel, string mensagem, Exception? excecao)
    {
        var linha = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{nivel}] {mensagem}";
        // Só tipo e mensagem técnica da exceção, mais a pilha; nada de conteúdo do usuário.
        if (excecao is not null) linha += $"{Environment.NewLine}    {excecao.GetType().Name}: {excecao.Message}{Environment.NewLine}{excecao.StackTrace}";

        lock (_trava)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
                RotacionarSePreciso();
                File.AppendAllText(_arquivo, linha + Environment.NewLine);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Sem onde registrar; segue em frente.
            }
        }
    }

    private void RotacionarSePreciso()
    {
        var info = new FileInfo(_arquivo);
        if (!info.Exists || info.Length < _tamanhoMaximo) return;

        var maisAntigo = Antigo(_arquivosAntigos);
        if (File.Exists(maisAntigo)) File.Delete(maisAntigo);
        for (var i = _arquivosAntigos - 1; i >= 1; i--)
        {
            var origem = Antigo(i);
            if (File.Exists(origem)) File.Move(origem, Antigo(i + 1));
        }
        File.Move(_arquivo, Antigo(1));
    }

    private string Antigo(int indice) => Path.Combine(Path.GetDirectoryName(_arquivo)!, $"prints.{indice}.log");
}
