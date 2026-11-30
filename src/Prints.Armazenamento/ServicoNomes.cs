using Prints.Core.Nomes;
using Prints.Core.Servicos;

namespace Prints.Armazenamento;

public sealed class ServicoNomes(ISettingsService configuracoes, ILog log) : IFileNamingService
{
    public string GerarNome(ContextoNome contexto, string pasta)
    {
        var c = configuracoes.Atual;
        var contador = 1;
        if (NomesDeArquivo.UsaContador(c.PadraoNome))
        {
            try
            {
                var existentes = Directory.Exists(pasta)
                    ? Directory.EnumerateFiles(pasta).Select(Path.GetFileNameWithoutExtension).OfType<string>()
                    : [];
                contador = NomesDeArquivo.ProximoContador(c.PadraoNome, existentes);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log.Aviso($"Não foi possível ler a pasta para calcular o contador: {ex.GetType().Name}");
            }
        }
        return NomesDeArquivo.Gerar(c.PadraoNome, contexto with { Contador = contador, DigitosContador = c.DigitosContador });
    }
}
