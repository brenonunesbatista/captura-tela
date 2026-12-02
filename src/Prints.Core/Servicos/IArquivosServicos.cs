using Prints.Core.Nomes;

namespace Prints.Core.Servicos;

/// <summary>Uma opção do seletor de pasta da barra de salvar.</summary>
public sealed record OpcaoPasta(TipoOpcaoPasta Tipo, string Caminho, string Texto, int? AtalhoNumerico = null);

public enum TipoOpcaoPasta { Padrao, Favorita, Recente }

/// <summary>Pasta padrão, favoritas, recentes e subpasta por data. Compartilhado por todos os módulos.</summary>
public interface IFolderService
{
    /// <summary>Pasta padrão já resolvida (Imagens\Prints quando não configurada).</summary>
    string PastaPadrao { get; }

    /// <summary>Pasta que o seletor mostra ao abrir: a última usada ou a padrão, conforme a configuração.</summary>
    string PastaInicial();

    /// <summary>Pasta onde o arquivo será gravado (acrescenta a subpasta da data, se ligada).</summary>
    string PastaDestino(string pastaEscolhida, DateTime momento);

    /// <summary>Lista para o seletor: padrão, favoritas (com Alt+1..9) e recentes, sem repetir.</summary>
    IReadOnlyList<OpcaoPasta> Opcoes();

    /// <summary>Guarda a pasta como última usada e no topo das recentes.</summary>
    void RegistrarUso(string pasta);

    void AdicionarFavorita(string caminho, string? apelido = null);
    void RemoverFavorita(string caminho);
    void MoverFavorita(string caminho, int deslocamento);
}

/// <summary>Gera o nome automático do arquivo a partir do padrão das configurações.</summary>
public interface IFileNamingService
{
    /// <summary>Nome sem extensão, já higienizado. Calcula {contador} olhando a pasta.</summary>
    string GerarNome(ContextoNome contexto, string pasta);
}

public enum DecisaoArquivoExistente { Numerar, Substituir, Cancelar }

public enum TipoErroSalvar { Nenhum, SemPermissao, DiscoCheio, CaminhoLongo, PastaIndisponivel, Cancelado, Outro }

/// <summary>Resultado de uma gravação. Em caso de erro, a mensagem já está pronta para o usuário.</summary>
public sealed record ResultadoSalvar(string? Caminho, TipoErroSalvar Erro = TipoErroSalvar.Nenhum, string Mensagem = "")
{
    public bool Sucesso => Erro == TipoErroSalvar.Nenhum && Caminho is not null;
}

/// <summary>Grava arquivos nas pastas do usuário sem nunca sobrescrever em silêncio.</summary>
public interface ISaveService
{
    /// <param name="perguntar">Chamado quando o arquivo existe e a configuração manda perguntar.</param>
    Task<ResultadoSalvar> SalvarAsync(byte[] conteudo, string pasta, string nome, string extensao,
                                      Func<string, DecisaoArquivoExistente>? perguntar = null);
}
