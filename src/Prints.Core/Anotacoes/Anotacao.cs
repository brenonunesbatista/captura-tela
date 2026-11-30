namespace Prints.Core.Anotacoes;

/// <summary>
/// Camada de desenho na exportação. A ordem é uma regra de proteção de dados: primeiro os borrões
/// (mosaico) e as tarjas, que mudam os pixels da imagem; depois tudo o que é desenhado por cima.
/// Assim uma seta que cruza um borrão nunca é pixelada por ele.
/// </summary>
public enum Camada
{
    Mosaico = 0,
    Tarja = 1,
    Destaque = 2,
    Formas = 3,   // caixa, elipse, linha
    Seta = 4,
    Passo = 5,
    Texto = 6,
}

/// <summary>Cor ARGB.</summary>
public readonly record struct Cor(byte A, byte R, byte G, byte B)
{
    public static readonly Cor Vermelho = new(255, 0xE5, 0x1C, 0x23);
    public static readonly Cor Preto = new(255, 0, 0, 0);
    public static readonly Cor Branco = new(255, 255, 255, 255);
    public static readonly Cor Amarelo = new(255, 0xFF, 0xD6, 0x00);

    public Cor ComAlfa(byte alfa) => this with { A = alfa };

    public override string ToString() => $"#{A:X2}{R:X2}{G:X2}{B:X2}";

    public static bool TentarLer(string? texto, out Cor cor)
    {
        cor = default;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var t = texto.Trim().TrimStart('#');
        if (t.Length == 6) t = "FF" + t;
        if (t.Length != 8 || !uint.TryParse(t, System.Globalization.NumberStyles.HexNumber, null, out var v)) return false;
        cor = new Cor((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }
}

/// <summary>Uma marcação editável sobre a imagem, em coordenadas de pixel da imagem original.</summary>
public abstract record Anotacao
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Cor Cor { get; init; } = Cor.Vermelho;
    public double Espessura { get; init; } = 4;

    public abstract Camada Camada { get; }

    /// <summary>Retângulo que envolve a marcação (para seleção e redesenho).</summary>
    public abstract Caixa Limites { get; }

    public abstract Anotacao Mover(double dx, double dy);

    /// <summary>Verdadeiro se a marcação altera os pixels da imagem (mosaico e tarja).</summary>
    public bool AlteraPixels => Camada is Camada.Mosaico or Camada.Tarja;
}

/// <summary>Marcações definidas por dois pontos (seta, linha).</summary>
public abstract record AnotacaoDePontos(Ponto Inicio, Ponto Fim) : Anotacao
{
    public override Caixa Limites => Caixa.EntrePontos(Inicio, Fim).Expandir(Espessura * 3);
    public override Anotacao Mover(double dx, double dy) =>
        this with { Inicio = Inicio + new Ponto(dx, dy), Fim = Fim + new Ponto(dx, dy) };
}

/// <summary>Marcações definidas por um retângulo.</summary>
public abstract record AnotacaoDeArea(Caixa Area) : Anotacao
{
    public override Caixa Limites => Area;
    public override Anotacao Mover(double dx, double dy) => this with { Area = Area.Deslocar(dx, dy) };
}

public sealed record Seta(Ponto Inicio, Ponto Fim) : AnotacaoDePontos(Inicio, Fim)
{
    public override Camada Camada => Camada.Seta;
    public GeometriaSeta Geometria => GeometriaSeta.Calcular(Inicio, Fim, Espessura);
}

public sealed record Linha(Ponto Inicio, Ponto Fim) : AnotacaoDePontos(Inicio, Fim)
{
    public override Camada Camada => Camada.Formas;
}

public sealed record Moldura(Caixa Area) : AnotacaoDeArea(Area)
{
    public override Camada Camada => Camada.Formas;
    /// <summary>Preenchimento transparente da cor (25%).</summary>
    public bool Preenchido { get; init; }
}

public sealed record Elipse(Caixa Area) : AnotacaoDeArea(Area)
{
    public override Camada Camada => Camada.Formas;
    public bool Preenchido { get; init; }
}

/// <summary>Marca-texto: retângulo semitransparente.</summary>
public sealed record Destaque(Caixa Area) : AnotacaoDeArea(Area)
{
    public override Camada Camada => Camada.Destaque;
    public const byte Opacidade = 0x66;
}

/// <summary>Borrão por mosaico, aplicado de verdade nos pixels.</summary>
public sealed record Mosaico(Caixa Area) : AnotacaoDeArea(Area)
{
    public override Camada Camada => Camada.Mosaico;
}

/// <summary>Tarja sólida (preta por padrão), aplicada nos pixels.</summary>
public sealed record Tarja : AnotacaoDeArea
{
    public Tarja(Caixa area) : base(area) => Cor = Cor.Preto;

    public override Camada Camada => Camada.Tarja;
}

/// <summary>Círculo numerado (1, 2, 3...) para tutoriais e chamados.</summary>
public sealed record Passo(Ponto Centro, int Numero) : Anotacao
{
    public override Camada Camada => Camada.Passo;
    /// <summary>Raio em pixels: acompanha a espessura escolhida.</summary>
    public double Raio => Math.Max(12, Espessura * 3.5);
    public override Caixa Limites => new(Centro.X - Raio, Centro.Y - Raio, Raio * 2, Raio * 2);
    public override Anotacao Mover(double dx, double dy) => this with { Centro = Centro + new Ponto(dx, dy) };
}

/// <summary>Texto curto. O tamanho real é medido pela interface; aqui guardamos uma estimativa para seleção.</summary>
public sealed record Texto(Ponto Posicao, string Conteudo) : Anotacao
{
    public override Camada Camada => Camada.Texto;
    public double TamanhoFonte { get; init; } = 24;
    public string Fonte { get; init; } = "Segoe UI";
    public bool ComFundo { get; init; }
    public Cor CorFundo { get; init; } = Cor.Branco;

    /// <summary>Largura e altura medidas pela interface (0 = ainda não medido).</summary>
    public double LarguraMedida { get; init; }
    public double AlturaMedida { get; init; }

    public override Caixa Limites
    {
        get
        {
            var linhas = Math.Max(1, Conteudo.Split('\n').Length);
            var maior = Conteudo.Split('\n').Max(l => l.Length);
            var largura = LarguraMedida > 0 ? LarguraMedida : Math.Max(1, maior) * TamanhoFonte * 0.55;
            var altura = AlturaMedida > 0 ? AlturaMedida : linhas * TamanhoFonte * 1.35;
            return new Caixa(Posicao.X, Posicao.Y, largura, altura).Expandir(ComFundo ? TamanhoFonte * 0.3 : 0);
        }
    }

    public override Anotacao Mover(double dx, double dy) => this with { Posicao = Posicao + new Ponto(dx, dy) };
}
