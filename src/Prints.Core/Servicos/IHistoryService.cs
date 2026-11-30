namespace Prints.Core.Servicos;

/// <summary>
/// Um item do histórico. O histórico é só um índice: o arquivo fica na pasta do usuário. Para
/// prints só copiados (sem arquivo), o app guarda a imagem FINAL (já com borrões) na pasta dele.
/// </summary>
public sealed class ItemHistorico
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Caminho { get; set; } = "";
    public DateTime Data { get; set; } = DateTime.Now;
    public int Largura { get; set; }
    public int Altura { get; set; }
    /// <summary>Nome do arquivo de miniatura dentro de %LOCALAPPDATA%\Prints\miniaturas.</summary>
    public string Miniatura { get; set; } = "";
    /// <summary>Verdadeiro quando o print foi só copiado; <see cref="Caminho"/> aponta para a cópia interna.</summary>
    public bool SoCopiado { get; set; }

    [System.Text.Json.Serialization.JsonIgnore] public string Nome => Path.GetFileName(Caminho);
    [System.Text.Json.Serialization.JsonIgnore] public string Pasta => Path.GetDirectoryName(Caminho) ?? "";
}

/// <summary>Histórico local dos últimos prints, compartilhado pelos módulos.</summary>
public interface IHistoryService
{
    /// <summary>Itens do mais novo para o mais antigo.</summary>
    IReadOnlyList<ItemHistorico> Itens { get; }

    event EventHandler? Mudou;

    /// <summary>Registra um print salvo. <paramref name="miniaturaPng"/> é a miniatura já codificada.</summary>
    ItemHistorico RegistrarSalvo(string caminho, int largura, int altura, byte[] miniaturaPng);

    /// <summary>Registra um print só copiado, guardando a imagem final (PNG) na pasta do app.</summary>
    ItemHistorico RegistrarCopiado(byte[] imagemPng, int largura, int altura, byte[] miniaturaPng);

    string CaminhoMiniatura(ItemHistorico item);

    bool ArquivoExiste(ItemHistorico item);

    /// <summary>Renomeia o arquivo no disco (sem sobrescrever) e atualiza o índice. Devolve o novo caminho.</summary>
    string Renomear(Guid id, string novoNome);

    /// <summary>Move o arquivo para outra pasta (sem sobrescrever) e atualiza o índice.</summary>
    string Mover(Guid id, string novaPasta);

    /// <summary>Tira o item do índice e apaga a miniatura (e a cópia interna, se for só copiado). Não toca no arquivo do usuário.</summary>
    void RemoverDoIndice(Guid id);

    /// <summary>Apaga todo o índice, as miniaturas e as cópias internas. Nunca apaga arquivos do usuário.</summary>
    void Limpar();
}
