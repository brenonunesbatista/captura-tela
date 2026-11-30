namespace Prints.Core.Anotacoes;

/// <summary>Ponto em pixels da imagem (com fração, para desenho suave).</summary>
public readonly record struct Ponto(double X, double Y)
{
    public static Ponto operator +(Ponto a, Ponto b) => new(a.X + b.X, a.Y + b.Y);
    public static Ponto operator -(Ponto a, Ponto b) => new(a.X - b.X, a.Y - b.Y);
    public static Ponto operator *(Ponto a, double k) => new(a.X * k, a.Y * k);
    public double Comprimento => Math.Sqrt(X * X + Y * Y);
    public double DistanciaAte(Ponto outro) => (outro - this).Comprimento;
}

/// <summary>Retângulo em pixels da imagem (com fração), sempre com largura e altura não negativas.</summary>
public readonly record struct Caixa(double X, double Y, double Largura, double Altura)
{
    public double Direita => X + Largura;
    public double Baixo => Y + Altura;
    public Ponto Centro => new(X + Largura / 2, Y + Altura / 2);

    public static Caixa EntrePontos(Ponto a, Ponto b) =>
        new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));

    public Caixa Deslocar(double dx, double dy) => this with { X = X + dx, Y = Y + dy };

    public Caixa Expandir(double margem) => new(X - margem, Y - margem, Largura + 2 * margem, Altura + 2 * margem);

    public bool Contem(Ponto p) => p.X >= X && p.X <= Direita && p.Y >= Y && p.Y <= Baixo;

    /// <summary>Menor retângulo de pixels inteiros que cobre esta caixa.</summary>
    public Imagem.Retangulo ParaPixels() =>
        Imagem.Retangulo.DeBordas((int)Math.Floor(X), (int)Math.Floor(Y), (int)Math.Ceiling(Direita), (int)Math.Ceiling(Baixo));
}

/// <summary>
/// Geometria da seta: a haste termina na BASE da ponta e a ponta é um triângulo preenchido.
/// A haste nunca atravessa a ponta (lição da ferramenta web anterior).
/// </summary>
public readonly record struct GeometriaSeta(Ponto HasteInicio, Ponto HasteFim, Ponto Ponta, Ponto BaseEsquerda, Ponto BaseDireita)
{
    /// <summary>Comprimento da ponta em relação à espessura.</summary>
    public const double FatorComprimentoPonta = 4.5;

    public static GeometriaSeta Calcular(Ponto inicio, Ponto fim, double espessura)
    {
        var direcao = fim - inicio;
        var comprimento = direcao.Comprimento;
        if (comprimento < 0.001) return new GeometriaSeta(inicio, inicio, fim, fim, fim);

        var unitario = direcao * (1 / comprimento);
        var normal = new Ponto(-unitario.Y, unitario.X);

        // Ponta proporcional à espessura, mas nunca maior que 60% da seta.
        var tamanhoPonta = Math.Min(Math.Max(10, espessura * FatorComprimentoPonta), comprimento * 0.6);
        var meiaLargura = tamanhoPonta * 0.5;
        var baseCentro = fim - unitario * tamanhoPonta;

        return new GeometriaSeta(
            HasteInicio: inicio,
            HasteFim: baseCentro,
            Ponta: fim,
            BaseEsquerda: baseCentro + normal * meiaLargura,
            BaseDireita: baseCentro - normal * meiaLargura);
    }
}
