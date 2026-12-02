namespace Prints.Core.Imagem;

/// <summary>Retângulo inteiro em pixels físicos (pode ter X e Y negativos na tela virtual).</summary>
public readonly record struct Retangulo(int X, int Y, int Largura, int Altura)
{
    public int Direita => X + Largura;
    public int Baixo => Y + Altura;
    public bool Vazio => Largura <= 0 || Altura <= 0;

    public static Retangulo DeBordas(int esquerda, int topo, int direita, int baixo) =>
        new(esquerda, topo, direita - esquerda, baixo - topo);

    /// <summary>Retângulo entre dois pontos quaisquer (arrastar em qualquer direção).</summary>
    public static Retangulo EntrePontos(int x1, int y1, int x2, int y2) =>
        DeBordas(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2));

    public Retangulo Intersecao(Retangulo outro)
    {
        var e = Math.Max(X, outro.X);
        var t = Math.Max(Y, outro.Y);
        var d = Math.Min(Direita, outro.Direita);
        var b = Math.Min(Baixo, outro.Baixo);
        return d <= e || b <= t ? default : DeBordas(e, t, d, b);
    }

    public Retangulo Deslocar(int dx, int dy) => this with { X = X + dx, Y = Y + dy };

    public bool Contem(int x, int y) => x >= X && x < Direita && y >= Y && y < Baixo;
}
