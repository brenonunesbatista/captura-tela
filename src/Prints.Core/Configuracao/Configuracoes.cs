namespace Prints.Core.Configuracao;

public enum FormatoImagem { Png, Jpg }

public enum QuandoArquivoExiste
{
    /// <summary>Acrescenta " (2)", " (3)"... ao nome.</summary>
    Numerar,
    /// <summary>Pergunta o que fazer.</summary>
    Perguntar,
}

public enum TemaApp { Sistema, Claro, Escuro }

/// <summary>Retângulo gravado nas configurações.</summary>
public sealed class AreaSalva
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Largura { get; set; }
    public int Altura { get; set; }
}

/// <summary>Pasta favorita com apelido curto (ex.: "Chamados").</summary>
public sealed class PastaFavorita
{
    public string Apelido { get; set; } = "";
    public string Caminho { get; set; } = "";
}

/// <summary>
/// Todas as configurações do usuário, gravadas em %LOCALAPPDATA%\Prints\settings.json.
/// Campos novos precisam ter valor padrão, para que arquivos antigos continuem válidos.
/// </summary>
public sealed class Configuracoes
{
    public const string PadraoNomeInicial = "print_{data}_{hora}";
    public const int MaximoRecentes = 10;
    public const int MaximoCoresRecentes = 6;

    public int Versao { get; set; } = 1;

    // Geral
    public bool FecharMinimizaParaBandeja { get; set; } = true;
    public bool IniciarComWindows { get; set; }
    public bool IniciarMinimizado { get; set; } = true;
    public TemaApp Tema { get; set; } = TemaApp.Sistema;

    // Nomes e pastas
    /// <summary>Vazio = pasta Imagens\Prints do usuário.</summary>
    public string PastaPadrao { get; set; } = "";
    public string PadraoNome { get; set; } = PadraoNomeInicial;
    public int DigitosContador { get; set; } = 3;
    public bool LembrarUltimaPasta { get; set; }
    public string UltimaPasta { get; set; } = "";
    public bool SubpastaPorData { get; set; }
    public QuandoArquivoExiste QuandoArquivoExiste { get; set; } = QuandoArquivoExiste.Numerar;
    public List<PastaFavorita> Favoritas { get; set; } = [];
    public List<string> Recentes { get; set; } = [];

    // Salvar
    public FormatoImagem Formato { get; set; } = FormatoImagem.Png;
    public int QualidadeJpg { get; set; } = 90;
    public bool EnterFechaEditor { get; set; } = true;
    public bool AvisarSemBorrao { get; set; } = true;

    // Editor
    public List<string> CoresFavoritas { get; set; } = ["#FFE51C23", "#FFFFD600", "#FF2E7D32", "#FF1565C0", "#FF000000", "#FFFFFFFF", "#FFFF6D00"];
    public List<string> CoresRecentes { get; set; } = [];
    public string CorAtual { get; set; } = "#FFE51C23";
    public double Espessura { get; set; } = 4;
    public double TamanhoFonte { get; set; } = 24;

    // Captura
    public int AtrasoSegundos { get; set; } = 3;
    public bool IncluirCursor { get; set; }

    /// <summary>Última área selecionada (pixels físicos da tela virtual), para "Repetir a última área".</summary>
    public AreaSalva? UltimaArea { get; set; }

    // Histórico
    public bool HistoricoIncluiCopiados { get; set; }

    /// <summary>Atalhos personalizados por Id de ação. Texto vazio = atalho desligado.</summary>
    public Dictionary<string, string> Atalhos { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Corrige valores fora da faixa (arquivo editado à mão ou de versão antiga).</summary>
    public void Normalizar()
    {
        if (string.IsNullOrWhiteSpace(PadraoNome)) PadraoNome = PadraoNomeInicial;
        DigitosContador = Math.Clamp(DigitosContador, 1, 6);
        QualidadeJpg = Math.Clamp(QualidadeJpg, 10, 100);
        AtrasoSegundos = Math.Clamp(AtrasoSegundos, 1, 60);
        PastaPadrao ??= "";
        UltimaPasta ??= "";

        Favoritas = (Favoritas ?? [])
            .Where(f => f is not null && !string.IsNullOrWhiteSpace(f.Caminho))
            .Select(f => new PastaFavorita
            {
                Caminho = f.Caminho.Trim(),
                Apelido = string.IsNullOrWhiteSpace(f.Apelido) ? NomeDaPasta(f.Caminho) : f.Apelido.Trim(),
            })
            .ToList();

        Recentes = (Recentes ?? [])
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaximoRecentes)
            .ToList();

        Atalhos = new Dictionary<string, string>(Atalhos ?? new(), StringComparer.OrdinalIgnoreCase);
        CoresFavoritas = (CoresFavoritas ?? []).Where(c => Anotacoes.Cor.TentarLer(c, out _)).Distinct(StringComparer.OrdinalIgnoreCase).Take(16).ToList();
        CoresRecentes = (CoresRecentes ?? []).Where(c => Anotacoes.Cor.TentarLer(c, out _)).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaximoCoresRecentes).ToList();
        if (!Anotacoes.Cor.TentarLer(CorAtual, out _)) CorAtual = "#FFE51C23";
        Espessura = Math.Clamp(Espessura, 1, 40);
        TamanhoFonte = Math.Clamp(TamanhoFonte, 8, 144);
        if (UltimaArea is { Largura: <= 0 } or { Altura: <= 0 }) UltimaArea = null;
    }

    private static string NomeDaPasta(string caminho)
    {
        var limpo = caminho.Trim().TrimEnd('\\', '/');
        var i = limpo.LastIndexOfAny(['\\', '/']);
        return i >= 0 && i < limpo.Length - 1 ? limpo[(i + 1)..] : limpo;
    }
}
