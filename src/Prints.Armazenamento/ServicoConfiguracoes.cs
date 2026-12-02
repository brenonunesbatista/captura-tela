using System.Text.Json;
using System.Text.Json.Serialization;
using Prints.Core.Configuracao;
using Prints.Core.Servicos;

namespace Prints.Armazenamento;

/// <summary>Configurações em JSON. Arquivo ausente ou corrompido nunca impede o app de abrir.</summary>
public sealed class ServicoConfiguracoes : ISettingsService
{
    internal static readonly JsonSerializerOptions OpcoesJson = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly string _caminho;
    private readonly ILog _log;
    private readonly object _trava = new();

    public ServicoConfiguracoes(CaminhosApp caminhos, ILog log)
    {
        _caminho = caminhos.Configuracoes;
        _log = log;
        Atual = Carregar();
    }

    public Configuracoes Atual { get; private set; }

    public event EventHandler? Alterado;

    public void Atualizar(Action<Configuracoes> alteracao)
    {
        lock (_trava)
        {
            // Trabalha numa cópia: se a alteração falhar no meio, as configurações em uso não ficam pela metade.
            var copia = Clonar(Atual);
            alteracao(copia);
            copia.Normalizar();
            Gravar(copia);
            Atual = copia;
        }
        Alterado?.Invoke(this, EventArgs.Empty);
    }

    public void Substituir(Configuracoes novas)
    {
        ArgumentNullException.ThrowIfNull(novas);
        lock (_trava)
        {
            var copia = Clonar(novas);
            copia.Normalizar();
            Gravar(copia);
            Atual = copia;
        }
        Alterado?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Cópia independente, para a tela de configurações editar sem afetar as atuais.</summary>
    public static Configuracoes Clonar(Configuracoes origem) =>
        JsonSerializer.Deserialize<Configuracoes>(JsonSerializer.Serialize(origem, OpcoesJson), OpcoesJson)!;

    private Configuracoes Carregar()
    {
        try
        {
            if (!File.Exists(_caminho))
            {
                var novas = new Configuracoes();
                novas.Normalizar();
                return novas;
            }

            var lidas = JsonSerializer.Deserialize<Configuracoes>(File.ReadAllText(_caminho), OpcoesJson)
                        ?? throw new JsonException("Arquivo vazio.");
            lidas.Normalizar();
            return lidas;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _log.Erro("Não foi possível ler as configurações; usando os valores padrão.", ex);
            GuardarCopiaCorrompida();
            var padrao = new Configuracoes();
            padrao.Normalizar();
            return padrao;
        }
    }

    private void GuardarCopiaCorrompida()
    {
        try
        {
            if (File.Exists(_caminho))
                File.Move(_caminho, $"{_caminho}.corrompido-{DateTime.Now:yyyyMMdd-HHmmss}", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Aviso($"Não foi possível guardar a cópia do arquivo de configurações corrompido: {ex.Message}");
        }
    }

    private void Gravar(Configuracoes configuracoes)
    {
        try
        {
            ArquivoSeguro.GravarTexto(_caminho, JsonSerializer.Serialize(configuracoes, OpcoesJson));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Erro("Não foi possível gravar as configurações.", ex);
            throw new ErroDeArmazenamento("Não foi possível gravar as configurações. Verifique se há espaço em disco e se a pasta %LOCALAPPDATA%\\Prints não está bloqueada.", ex);
        }
    }
}
