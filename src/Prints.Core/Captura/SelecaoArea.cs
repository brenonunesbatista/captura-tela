using Prints.Core.Imagem;

namespace Prints.Core.Captura;

/// <summary>
/// Regras da seleção de área no overlay, sem interface (testáveis): retângulo a partir do arrasto,
/// Shift para quadrado, clique simples seleciona a janela sob o mouse, limites da tela virtual.
/// Todas as coordenadas em pixels físicos da tela virtual.
/// </summary>
public static class SelecaoArea
{
    /// <summary>Arrasto menor que isto (em pixels) conta como clique, não como seleção.</summary>
    public const int ArrastoMinimo = 4;

    /// <summary>
    /// Retângulo entre o ponto de início e o ponto atual (inclusivo: o pixel sob o cursor entra).
    /// Com <paramref name="quadrado"/>, o lado menor acompanha o maior, a partir do ponto de início.
    /// </summary>
    public static Retangulo DoArrasto(int x0, int y0, int x1, int y1, bool quadrado, Retangulo limites)
    {
        if (quadrado)
        {
            var dx = x1 - x0;
            var dy = y1 - y0;
            var lado = Math.Max(Math.Abs(dx), Math.Abs(dy));
            x1 = x0 + (dx < 0 ? -lado : lado);
            y1 = y0 + (dy < 0 ? -lado : lado);
        }
        var r = Retangulo.DeBordas(Math.Min(x0, x1), Math.Min(y0, y1), Math.Max(x0, x1) + 1, Math.Max(y0, y1) + 1);
        return r.Intersecao(limites);
    }

    public static bool EhClique(int x0, int y0, int x1, int y1) =>
        Math.Abs(x1 - x0) < ArrastoMinimo && Math.Abs(y1 - y0) < ArrastoMinimo;

    /// <summary>Janela mais à frente que contém o ponto (a lista vem da frente para trás).</summary>
    public static InfoJanela? JanelaSob(int x, int y, IEnumerable<InfoJanela> janelasDaFrenteParaTras) =>
        janelasDaFrenteParaTras.FirstOrDefault(j => !j.Area.Vazio && j.Area.Contem(x, y));

    /// <summary>Monitor que contém o centro da área (ou o primeiro que a toca).</summary>
    public static InfoMonitor? MonitorDe(Retangulo area, IReadOnlyList<InfoMonitor> monitores)
    {
        var cx = area.X + area.Largura / 2;
        var cy = area.Y + area.Altura / 2;
        return monitores.FirstOrDefault(m => m.Area.Contem(cx, cy))
               ?? monitores.FirstOrDefault(m => !m.Area.Intersecao(area).Vazio);
    }

    /// <summary>Texto de dimensões mostrado ao vivo: "640 x 480".</summary>
    public static string Dimensoes(Retangulo r) => $"{r.Largura} x {r.Altura}";
}
