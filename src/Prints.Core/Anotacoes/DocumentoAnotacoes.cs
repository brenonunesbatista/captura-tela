using Prints.Core.Imagem;

namespace Prints.Core.Anotacoes;

/// <summary>
/// O print em edição: imagem original (só em memória, nunca gravada), marcações editáveis e recorte.
/// Desfazer/refazer ilimitado por instantâneos (as marcações são imutáveis, então cada instantâneo é barato).
/// </summary>
public sealed class DocumentoAnotacoes
{
    private sealed record Estado(IReadOnlyList<Anotacao> Anotacoes, Imagem.Retangulo? Recorte);

    private readonly Stack<Estado> _desfazer = new();
    private readonly Stack<Estado> _refazer = new();
    private Estado _atual;

    public DocumentoAnotacoes(ImagemBgra original)
    {
        Original = original;
        _atual = new Estado([], null);
    }

    public ImagemBgra Original { get; }
    public IReadOnlyList<Anotacao> Anotacoes => _atual.Anotacoes;

    /// <summary>Recorte em pixels da imagem original; null = imagem inteira.</summary>
    public Imagem.Retangulo? Recorte => _atual.Recorte;

    /// <summary>Área visível/exportada: o recorte ou a imagem inteira.</summary>
    public Imagem.Retangulo AreaFinal => _atual.Recorte ?? Original.Limites;

    public bool PodeDesfazer => _desfazer.Count > 0;
    public bool PodeRefazer => _refazer.Count > 0;

    /// <summary>Verdadeiro se há algum borrão ou tarja dentro da área final.</summary>
    public bool TemBorrao => Anotacoes.Any(a => a.AlteraPixels && !a.Limites.ParaPixels().Intersecao(AreaFinal).Vazio);

    public event EventHandler? Mudou;

    public void Adicionar(Anotacao anotacao) => Aplicar(_atual with { Anotacoes = [.. Anotacoes, anotacao] });

    public void Substituir(Anotacao nova)
    {
        var lista = Anotacoes.Select(a => a.Id == nova.Id ? nova : a).ToList();
        Aplicar(_atual with { Anotacoes = lista });
    }

    public void Remover(Guid id) => Aplicar(_atual with { Anotacoes = Anotacoes.Where(a => a.Id != id).ToList() });

    /// <summary>Apaga todas as marcações (o recorte continua). Pode ser desfeito.</summary>
    public void Limpar()
    {
        if (Anotacoes.Count > 0) Aplicar(_atual with { Anotacoes = [] });
    }

    public void DefinirRecorte(Imagem.Retangulo? recorte)
    {
        var r = recorte?.Intersecao(Original.Limites);
        if (r is { Vazio: true }) return;
        if (r == Original.Limites) r = null;
        Aplicar(_atual with { Recorte = r });
    }

    public Anotacao? Buscar(Guid id) => Anotacoes.FirstOrDefault(a => a.Id == id);

    public void Desfazer()
    {
        if (!PodeDesfazer) return;
        _refazer.Push(_atual);
        _atual = _desfazer.Pop();
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void Refazer()
    {
        if (!PodeRefazer) return;
        _desfazer.Push(_atual);
        _atual = _refazer.Pop();
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Próximo número da ferramenta de passos.</summary>
    public int ProximoPasso() => Anotacoes.OfType<Passo>().Select(p => p.Numero).DefaultIfEmpty(0).Max() + 1;

    /// <summary>
    /// Ordem de desenho: por camada (mosaico, tarja, destaque, formas, seta, passo, texto) e,
    /// dentro da camada, na ordem em que foram criadas.
    /// </summary>
    public static IReadOnlyList<Anotacao> OrdemDeDesenho(IEnumerable<Anotacao> anotacoes) =>
        anotacoes.Select((a, i) => (a, i)).OrderBy(t => t.a.Camada).ThenBy(t => t.i).Select(t => t.a).ToList();

    /// <summary>
    /// Primeira etapa da exportação: cópia da original com mosaicos e depois tarjas aplicados nos
    /// pixels, já recortada. As demais marcações são desenhadas por cima pela interface.
    /// </summary>
    public ImagemBgra RenderizarPixels() => RenderizarPixels(aplicarRecorte: true);

    /// <param name="aplicarRecorte">Falso para ver a imagem inteira (usado enquanto a ferramenta de recorte está ativa).</param>
    public ImagemBgra RenderizarPixels(bool aplicarRecorte)
    {
        var copia = Original.Clonar();
        foreach (var a in OrdemDeDesenho(Anotacoes))
        {
            switch (a)
            {
                case Mosaico m: Pixels.AplicarMosaico(copia, m.Area.ParaPixels()); break;
                case Tarja t: Pixels.AplicarTarja(copia, t.Area.ParaPixels(), t.Cor); break;
            }
        }
        return aplicarRecorte && Recorte is { } r ? copia.Recortar(r) : copia;
    }

    /// <summary>Marcações desenhadas por cima dos pixels, já na ordem certa.</summary>
    public IReadOnlyList<Anotacao> AnotacoesVetoriais() =>
        OrdemDeDesenho(Anotacoes.Where(a => !a.AlteraPixels));

    private void Aplicar(Estado novo)
    {
        _desfazer.Push(_atual);
        _refazer.Clear();
        _atual = novo;
        Mudou?.Invoke(this, EventArgs.Empty);
    }
}
