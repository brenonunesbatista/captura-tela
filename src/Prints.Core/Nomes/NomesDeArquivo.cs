using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Prints.Core.Nomes;

/// <summary>
/// Gera nomes de arquivo a partir do padrão com variáveis e garante que o resultado seja um
/// nome válido no Windows. Tudo aqui é lógica pura, sem acesso a disco.
/// </summary>
public static partial class NomesDeArquivo
{
    /// <summary>Limite clássico de caminho do Windows; muitos programas ainda não aceitam mais.</summary>
    public const int MaximoCaminho = 259;
    public const int MaximoNome = 150;
    public const string NomeReserva = "print";

    /// <summary>Espaço guardado para o sufixo " (999)" ao evitar colisões.</summary>
    private const int ReservaSufixo = 6;

    private static readonly char[] Invalidos = ['\\', '/', ':', '*', '?', '"', '<', '>', '|'];
    private static readonly HashSet<string> Reservados = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    };

    public static readonly IReadOnlyList<string> Variaveis = ["{data}", "{hora}", "{contador}", "{rotulo}", "{app}", "{monitor}"];

    [GeneratedRegex(@"\{(data|hora|contador|rotulo|rótulo|app|monitor)\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RegexVariavel();

    private const char Vazio = '\u0001';

    // Variável vazia no começo leva junto os separadores seguintes; no meio/fim, os anteriores.
    [GeneratedRegex(@"^\u0001+[ _\-.]*|[ _\-.]*\u0001")]
    private static partial Regex RegexVariavelVazia();

    [GeneratedRegex(@"\s+")]
    private static partial Regex RegexEspacos();

    /// <summary>Indica se o padrão usa {contador}.</summary>
    public static bool UsaContador(string padrao) =>
        padrao.Contains("{contador}", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Aplica o padrão (ex.: "print_{data}_{hora}") e devolve um nome já higienizado, sem extensão.
    /// Variáveis vazias (como {rotulo} sem texto) somem junto com o separador que sobraria.
    /// </summary>
    public static string Gerar(string padrao, ContextoNome contexto)
    {
        if (string.IsNullOrWhiteSpace(padrao)) padrao = Configuracao.Configuracoes.PadraoNomeInicial;

        var substituido = RegexVariavel().Replace(padrao, m => m.Groups[1].Value.ToLowerInvariant() switch
        {
            "data" => contexto.Momento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            "hora" => contexto.Momento.ToString("HH-mm-ss", CultureInfo.InvariantCulture),
            "contador" => Math.Max(0, contexto.Contador).ToString(CultureInfo.InvariantCulture)
                              .PadLeft(Math.Clamp(contexto.DigitosContador, 1, 6), '0'),
            "rotulo" or "rótulo" => OuVazio(Higienizar(contexto.Rotulo, vazioVira: "")),
            "app" => OuVazio(Higienizar(contexto.App, vazioVira: "")),
            "monitor" => contexto.Monitor > 0 ? contexto.Monitor.ToString(CultureInfo.InvariantCulture) : Vazio.ToString(),
            _ => m.Value,
        });

        // Tira a variável vazia junto com o separador que sobraria ("{rotulo}_{data}" -> "2026-11-30").
        substituido = RegexVariavelVazia().Replace(substituido, "").Replace(Vazio.ToString(), "");
        return Higienizar(substituido);

        static string OuVazio(string valor) => valor.Length == 0 ? Vazio.ToString() : valor;
    }

    /// <summary>
    /// Transforma qualquer texto num nome de arquivo válido no Windows: troca caracteres proibidos,
    /// remove controles, pontos e espaços no fim, evita nomes reservados (CON, NUL...) e limita o tamanho.
    /// </summary>
    public static string Higienizar(string? texto, string vazioVira = NomeReserva)
    {
        if (string.IsNullOrWhiteSpace(texto)) return vazioVira;

        var sb = new StringBuilder(texto.Length);
        foreach (var c in texto.Normalize(NormalizationForm.FormC))
        {
            if (char.IsControl(c)) sb.Append(' ');
            else if (Array.IndexOf(Invalidos, c) >= 0) sb.Append('-');
            else sb.Append(c);
        }

        var nome = RegexEspacos().Replace(sb.ToString(), " ").Trim();
        nome = nome.TrimEnd('.', ' ');
        if (nome.Length > MaximoNome) nome = CortarSemQuebrarSurrogate(nome, MaximoNome).TrimEnd('.', ' ');
        if (nome.Length == 0) return vazioVira;

        // "CON", "con.txt", "NUL .algo": o Windows trata a parte antes do primeiro ponto como reservada.
        var base_ = nome.Split('.')[0].TrimEnd(' ');
        if (Reservados.Contains(base_)) nome = "_" + nome;
        return nome;
    }

    /// <summary>
    /// Ajusta o nome para que pasta + nome + sufixo de colisão + extensão caibam em
    /// <see cref="MaximoCaminho"/>. Lança se nem um nome curto couber (pasta funda demais).
    /// </summary>
    public static string AjustarAoCaminho(string pasta, string nome, string extensao)
    {
        var fixo = Path.Combine(pasta, "x").Length - 1 + extensao.Length + ReservaSufixo;
        var disponivel = MaximoCaminho - fixo;
        if (disponivel < 8)
            throw new PathTooLongException("O caminho da pasta é longo demais. Escolha uma pasta mais próxima da raiz do disco.");
        if (nome.Length <= disponivel) return nome;
        return CortarSemQuebrarSurrogate(nome, disponivel).TrimEnd('.', ' ', '_', '-');
    }

    /// <summary>
    /// Primeiro nome livre na pasta: "nome.png", senão "nome (2).png", "nome (3).png"...
    /// <paramref name="existe"/> recebe o caminho completo.
    /// </summary>
    public static string CaminhoLivre(string pasta, string nome, string extensao, Func<string, bool> existe)
    {
        var caminho = Path.Combine(pasta, nome + extensao);
        if (!existe(caminho)) return caminho;
        for (var i = 2; i < 10_000; i++)
        {
            caminho = Path.Combine(pasta, $"{nome} ({i}){extensao}");
            if (!existe(caminho)) return caminho;
        }
        throw new IOException("Há arquivos demais com o mesmo nome nesta pasta.");
    }

    /// <summary>
    /// Próximo valor de {contador} para um padrão, olhando os nomes que já existem na pasta
    /// (sem extensão). Só conta arquivos cujo nome bate com o padrão inteiro.
    /// </summary>
    public static int ProximoContador(string padrao, IEnumerable<string> nomesExistentes)
    {
        if (!UsaContador(padrao)) return 1;

        var partes = RegexVariavel().Split(padrao);
        // Split com grupo de captura intercala texto literal e nome da variável.
        var sb = new StringBuilder("^");
        for (var i = 0; i < partes.Length; i++)
        {
            if (i % 2 == 0)
            {
                sb.Append(Regex.Escape(Higienizar(partes[i], vazioVira: "")));
                continue;
            }
            sb.Append(partes[i].ToLowerInvariant() switch
            {
                "contador" => "(?<n>\\d+)",
                "data" => "\\d{4}-\\d{2}-\\d{2}",
                "hora" => "\\d{2}-\\d{2}-\\d{2}",
                "monitor" => "\\d*",
                _ => ".*?",
            });
        }
        sb.Append(@"(?: \(\d+\))?$");
        var regex = new Regex(sb.ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        var maior = 0;
        foreach (var nome in nomesExistentes)
        {
            var m = regex.Match(nome);
            if (m.Success && int.TryParse(m.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
                maior = Math.Max(maior, n);
        }
        return maior + 1;
    }

    private static string CortarSemQuebrarSurrogate(string texto, int tamanho)
    {
        if (texto.Length <= tamanho) return texto;
        if (tamanho > 0 && char.IsHighSurrogate(texto[tamanho - 1])) tamanho--;
        return texto[..tamanho];
    }
}
