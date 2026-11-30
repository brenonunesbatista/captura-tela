using System.Text.Json;
using Prints.Core.Nomes;
using Prints.Core.Servicos;

namespace Prints.Armazenamento;

/// <summary>
/// Índice do histórico em %LOCALAPPDATA%\Prints\historico.json, miniaturas em \miniaturas e
/// cópias de prints só copiados em \copiados. Arquivo de índice corrompido não impede o app de abrir.
/// </summary>
public sealed class ServicoHistorico : IHistoryService
{
    public const int MaximoItens = 300;

    private readonly CaminhosApp _caminhos;
    private readonly ILog _log;
    private readonly object _trava = new();
    private List<ItemHistorico> _itens;

    public ServicoHistorico(CaminhosApp caminhos, ILog log)
    {
        _caminhos = caminhos;
        _log = log;
        _itens = Carregar();
    }

    public string PastaCopiados => Path.Combine(_caminhos.Raiz, "copiados");

    public IReadOnlyList<ItemHistorico> Itens
    {
        get { lock (_trava) return _itens.ToList(); }
    }

    public event EventHandler? Mudou;

    public ItemHistorico RegistrarSalvo(string caminho, int largura, int altura, byte[] miniaturaPng) =>
        Registrar(new ItemHistorico { Caminho = caminho, Largura = largura, Altura = altura }, miniaturaPng);

    public ItemHistorico RegistrarCopiado(byte[] imagemPng, int largura, int altura, byte[] miniaturaPng)
    {
        Directory.CreateDirectory(PastaCopiados);
        var caminho = Path.Combine(PastaCopiados, $"copiado_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}_{Guid.NewGuid().ToString("N")[..8]}.png");
        File.WriteAllBytes(caminho, imagemPng);
        return Registrar(new ItemHistorico { Caminho = caminho, Largura = largura, Altura = altura, SoCopiado = true }, miniaturaPng);
    }

    private ItemHistorico Registrar(ItemHistorico item, byte[] miniaturaPng)
    {
        try
        {
            Directory.CreateDirectory(_caminhos.Miniaturas);
            item.Miniatura = item.Id.ToString("N") + ".png";
            File.WriteAllBytes(Path.Combine(_caminhos.Miniaturas, item.Miniatura), miniaturaPng);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Aviso($"Não foi possível gravar a miniatura: {ex.GetType().Name}");
            item.Miniatura = "";
        }

        List<ItemHistorico> excedentes;
        lock (_trava)
        {
            _itens.Insert(0, item);
            excedentes = _itens.Skip(MaximoItens).ToList();
            if (excedentes.Count > 0) _itens.RemoveRange(MaximoItens, excedentes.Count);
            Gravar();
        }
        foreach (var antigo in excedentes) ApagarArquivosInternos(antigo);
        Mudou?.Invoke(this, EventArgs.Empty);
        return item;
    }

    public string CaminhoMiniatura(ItemHistorico item) =>
        string.IsNullOrEmpty(item.Miniatura) ? "" : Path.Combine(_caminhos.Miniaturas, item.Miniatura);

    public bool ArquivoExiste(ItemHistorico item) => File.Exists(item.Caminho);

    public string Renomear(Guid id, string novoNome)
    {
        var item = Buscar(id);
        if (item.SoCopiado) throw new InvalidOperationException("Este print só foi copiado; salve-o antes de renomear.");
        if (!File.Exists(item.Caminho)) throw new FileNotFoundException("O arquivo não foi encontrado. Ele pode ter sido movido ou apagado fora do Prints.");

        var extensao = Path.GetExtension(item.Caminho);
        var digitado = novoNome.Trim();
        if (digitado.EndsWith(extensao, StringComparison.OrdinalIgnoreCase)) digitado = digitado[..^extensao.Length];
        var nome = NomesDeArquivo.Higienizar(digitado);
        nome = NomesDeArquivo.AjustarAoCaminho(item.Pasta, nome, extensao);
        var destino = Path.Combine(item.Pasta, nome + extensao);
        if (string.Equals(destino, item.Caminho, StringComparison.Ordinal)) return item.Caminho;

        // Só mudar maiúsculas/minúsculas é o mesmo arquivo no Windows; fora isso, nunca sobrescreve.
        if (!string.Equals(destino, item.Caminho, StringComparison.OrdinalIgnoreCase))
            destino = NomesDeArquivo.CaminhoLivre(item.Pasta, nome, extensao, File.Exists);
        File.Move(item.Caminho, destino, overwrite: false);
        Atualizar(id, i => i.Caminho = destino);
        return destino;
    }

    public string Mover(Guid id, string novaPasta)
    {
        var item = Buscar(id);
        if (!File.Exists(item.Caminho)) throw new FileNotFoundException("O arquivo não foi encontrado. Ele pode ter sido movido ou apagado fora do Prints.");
        Directory.CreateDirectory(novaPasta);
        var extensao = Path.GetExtension(item.Caminho);
        var nome = item.SoCopiado ? $"print_{item.Data:yyyy-MM-dd_HH-mm-ss}" : Path.GetFileNameWithoutExtension(item.Caminho);
        var destino = NomesDeArquivo.CaminhoLivre(novaPasta, NomesDeArquivo.AjustarAoCaminho(novaPasta, nome, extensao), extensao, File.Exists);
        File.Move(item.Caminho, destino, overwrite: false);
        Atualizar(id, i =>
        {
            i.Caminho = destino;
            i.SoCopiado = false; // agora é um arquivo do usuário
        });
        return destino;
    }

    public void RemoverDoIndice(Guid id)
    {
        ItemHistorico? item;
        lock (_trava)
        {
            item = _itens.FirstOrDefault(i => i.Id == id);
            if (item is null) return;
            _itens.Remove(item);
            Gravar();
        }
        ApagarArquivosInternos(item);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void Limpar()
    {
        List<ItemHistorico> todos;
        lock (_trava)
        {
            todos = _itens.ToList();
            _itens.Clear();
            Gravar();
        }
        foreach (var item in todos) ApagarArquivosInternos(item);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    private ItemHistorico Buscar(Guid id)
    {
        lock (_trava)
            return _itens.FirstOrDefault(i => i.Id == id) ?? throw new InvalidOperationException("Item não encontrado no histórico.");
    }

    private void Atualizar(Guid id, Action<ItemHistorico> alteracao)
    {
        lock (_trava)
        {
            var item = _itens.First(i => i.Id == id);
            alteracao(item);
            Gravar();
        }
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Apaga só o que é do app: miniatura e, se for só copiado, a cópia interna.</summary>
    private void ApagarArquivosInternos(ItemHistorico item)
    {
        try
        {
            var mini = CaminhoMiniatura(item);
            if (mini.Length > 0 && File.Exists(mini)) File.Delete(mini);
            if (item.SoCopiado && EstaDentro(item.Caminho, PastaCopiados) && File.Exists(item.Caminho)) File.Delete(item.Caminho);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Aviso($"Não foi possível apagar um arquivo interno do histórico: {ex.GetType().Name}");
        }
    }

    private static bool EstaDentro(string caminho, string pasta) =>
        Path.GetFullPath(caminho).StartsWith(Path.GetFullPath(pasta) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private List<ItemHistorico> Carregar()
    {
        try
        {
            if (!File.Exists(_caminhos.Historico)) return [];
            return JsonSerializer.Deserialize<List<ItemHistorico>>(File.ReadAllText(_caminhos.Historico), ServicoConfiguracoes.OpcoesJson)
                       ?.Where(i => !string.IsNullOrWhiteSpace(i.Caminho)).ToList() ?? [];
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            _log.Erro("Não foi possível ler o histórico; começando vazio.", ex);
            try { File.Move(_caminhos.Historico, $"{_caminhos.Historico}.corrompido-{DateTime.Now:yyyyMMdd-HHmmss}", overwrite: true); }
            catch (Exception e2) when (e2 is IOException or UnauthorizedAccessException) { }
            return [];
        }
    }

    private void Gravar()
    {
        try
        {
            ArquivoSeguro.GravarTexto(_caminhos.Historico, JsonSerializer.Serialize(_itens, ServicoConfiguracoes.OpcoesJson));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Erro("Não foi possível gravar o histórico.", ex);
        }
    }
}
