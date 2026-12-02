using System.Runtime.InteropServices;
using Prints.Core.Configuracao;
using Prints.Core.Nomes;
using Prints.Core.Servicos;

namespace Prints.Armazenamento;

/// <summary>
/// Grava o arquivo final. Nunca sobrescreve sem decisão explícita: escreve num temporário na
/// mesma pasta e só então move para o nome definitivo sem sobrescrever (se outro arquivo
/// aparecer no meio do caminho, tenta o próximo número). Erros viram mensagens em português.
/// </summary>
public sealed class ServicoSalvar(ISettingsService configuracoes, ILog log) : ISaveService
{
    public Task<ResultadoSalvar> SalvarAsync(byte[] conteudo, string pasta, string nome, string extensao,
                                             Func<string, DecisaoArquivoExistente>? perguntar = null)
    {
        var politica = configuracoes.Atual.QuandoArquivoExiste;
        return Task.Run(() => Salvar(conteudo, pasta, nome, extensao, politica, perguntar));
    }

    internal ResultadoSalvar Salvar(byte[] conteudo, string pasta, string nome, string extensao,
                                    QuandoArquivoExiste politica, Func<string, DecisaoArquivoExistente>? perguntar)
    {
        string? temporario = null;
        try
        {
            if (string.IsNullOrWhiteSpace(pasta)) throw new DirectoryNotFoundException();
            nome = NomesDeArquivo.Higienizar(nome);
            nome = NomesDeArquivo.AjustarAoCaminho(pasta, nome, extensao);
            Directory.CreateDirectory(pasta);

            var desejado = Path.Combine(pasta, nome + extensao);
            var substituir = false;
            if (File.Exists(desejado) && politica == QuandoArquivoExiste.Perguntar && perguntar is not null)
            {
                switch (perguntar(desejado))
                {
                    case DecisaoArquivoExistente.Cancelar:
                        return new ResultadoSalvar(null, TipoErroSalvar.Cancelado, "Gravação cancelada.");
                    case DecisaoArquivoExistente.Substituir:
                        substituir = true;
                        break;
                }
            }

            var tmp = Path.Combine(pasta, $".{Guid.NewGuid():N}.prints-tmp");
            temporario = tmp;
            File.WriteAllBytes(tmp, conteudo);

            if (substituir)
            {
                File.Move(tmp, desejado, overwrite: true);
                temporario = null;
                log.Info("Arquivo salvo (substituindo um existente, por escolha do usuário).");
                return new ResultadoSalvar(desejado);
            }

            for (var tentativa = 0; tentativa < 20; tentativa++)
            {
                var destino = NomesDeArquivo.CaminhoLivre(pasta, nome, extensao, File.Exists);
                try
                {
                    File.Move(tmp, destino, overwrite: false);
                    temporario = null;
                    log.Info("Arquivo salvo.");
                    return new ResultadoSalvar(destino);
                }
                catch (IOException) when (File.Exists(destino))
                {
                    // Outro arquivo com o mesmo nome apareceu agora; tenta o próximo número.
                }
            }
            throw new IOException("Não foi possível encontrar um nome livre.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            var (tipo, mensagem) = Classificar(ex, pasta);
            log.Erro($"Falha ao salvar ({tipo}).", ex);
            return new ResultadoSalvar(null, tipo, mensagem);
        }
        finally
        {
            if (temporario is not null)
            {
                try { File.Delete(temporario); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    // Códigos Win32 dentro do HResult das exceções de E/S.
    private const int ErroDiscoCheio = 0x70;        // ERROR_DISK_FULL
    private const int ErroHandleDiscoCheio = 0x27;  // ERROR_HANDLE_DISK_FULL
    private const int ErroNaoPronto = 0x15;         // ERROR_NOT_READY (unidade removível)
    private const int ErroCaminhoRedeInvalido = 0x35; // ERROR_BAD_NETPATH
    private const int ErroNomeRedeInvalido = 0x43;  // ERROR_BAD_NET_NAME
    private const int ErroRedeInalcancavel = 0x4CF; // ERROR_NETWORK_UNREACHABLE
    private const int ErroSemRede = 0x33;           // ERROR_REM_NOT_LIST
    private const int ErroAcessoNegado = 0x5;       // ERROR_ACCESS_DENIED

    /// <summary>Transforma a exceção numa mensagem clara, dizendo o que fazer.</summary>
    public static (TipoErroSalvar Tipo, string Mensagem) Classificar(Exception ex, string pasta)
    {
        var codigo = ex.HResult & 0xFFFF;
        const string Seguro = "A imagem continua aberta; escolha outra pasta ou copie para a área de transferência.";

        if (ex is PathTooLongException)
            return (TipoErroSalvar.CaminhoLongo, $"O caminho ficou longo demais. Use um nome mais curto ou uma pasta mais próxima da raiz do disco. {Seguro}");
        if (ex is UnauthorizedAccessException || codigo == ErroAcessoNegado)
            return (TipoErroSalvar.SemPermissao, $"Você não tem permissão para salvar em \"{pasta}\". {Seguro}");
        if (codigo is ErroDiscoCheio or ErroHandleDiscoCheio)
            return (TipoErroSalvar.DiscoCheio, $"O disco de \"{pasta}\" está cheio. Libere espaço ou escolha outra pasta. {Seguro}");
        if (ex is DriveNotFoundException || codigo is ErroNaoPronto or ErroCaminhoRedeInvalido or ErroNomeRedeInvalido or ErroRedeInalcancavel or ErroSemRede
            || (ex is DirectoryNotFoundException && EhCaminhoDeRedeOuOutraUnidade(pasta)))
            return (TipoErroSalvar.PastaIndisponivel, $"A pasta \"{pasta}\" não está disponível agora (unidade de rede desconectada ou disco removido). {Seguro}");
        if (ex is DirectoryNotFoundException)
            return (TipoErroSalvar.PastaIndisponivel, $"Não foi possível encontrar nem criar a pasta \"{pasta}\". {Seguro}");
        return (TipoErroSalvar.Outro, $"Não foi possível salvar o arquivo ({ex.Message}). {Seguro}");
    }

    private static bool EhCaminhoDeRedeOuOutraUnidade(string pasta) =>
        pasta.StartsWith(@"\\", StringComparison.Ordinal)
        || (OperatingSystem.IsWindows() && pasta.Length >= 2 && pasta[1] == ':' && !Directory.Exists(Path.GetPathRoot(pasta)));
}
