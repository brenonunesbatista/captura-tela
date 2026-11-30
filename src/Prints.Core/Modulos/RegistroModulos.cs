using Prints.Core.Atalhos;

namespace Prints.Core.Modulos;

/// <summary>Lista dos módulos registrados, com validação de identificadores e resolução de atalhos.</summary>
public sealed class RegistroModulos
{
    private readonly List<IModulo> _modulos = [];

    public IReadOnlyList<IModulo> Modulos => _modulos.OrderBy(m => m.Ordem).ThenBy(m => m.Nome, StringComparer.CurrentCulture).ToList();

    public void Adicionar(IModulo modulo)
    {
        ArgumentNullException.ThrowIfNull(modulo);
        if (string.IsNullOrWhiteSpace(modulo.Id))
            throw new ArgumentException("O módulo precisa de um Id.", nameof(modulo));
        if (_modulos.Any(m => string.Equals(m.Id, modulo.Id, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Já existe um módulo com o Id \"{modulo.Id}\".");
        _modulos.Add(modulo);
    }

    /// <summary>Todas as ações, na ordem dos módulos. Falha se dois módulos usarem o mesmo Id de ação.</summary>
    public IReadOnlyList<AcaoModulo> TodasAsAcoes()
    {
        var acoes = Modulos.SelectMany(m => m.Acoes).ToList();
        var repetida = acoes.GroupBy(a => a.Id, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (repetida is not null)
            throw new InvalidOperationException($"A ação \"{repetida.Key}\" foi registrada mais de uma vez.");
        return acoes;
    }

    /// <summary>
    /// Atalho efetivo de cada ação: o personalizado nas configurações (texto vazio = desligado)
    /// ou, se não houver, o padrão do módulo.
    /// </summary>
    public IReadOnlyDictionary<string, Atalho> ResolverAtalhos(IReadOnlyDictionary<string, string> personalizados)
    {
        var resultado = new Dictionary<string, Atalho>(StringComparer.OrdinalIgnoreCase);
        foreach (var acao in TodasAsAcoes())
        {
            if (personalizados.TryGetValue(acao.Id, out var texto))
            {
                if (Atalho.TentarLer(texto, out var atalho)) resultado[acao.Id] = atalho;
            }
            else if (acao.AtalhoPadrao is { } padrao)
            {
                resultado[acao.Id] = padrao;
            }
        }
        return resultado;
    }

    /// <summary>Pares de ações que ficariam com o mesmo atalho (conflito interno do app).</summary>
    public static IReadOnlyList<(string AcaoA, string AcaoB, Atalho Atalho)> Conflitos(IReadOnlyDictionary<string, Atalho> atalhos)
    {
        var lista = new List<(string, string, Atalho)>();
        var porAtalho = atalhos.GroupBy(p => p.Value);
        foreach (var grupo in porAtalho)
        {
            var ids = grupo.Select(p => p.Key).OrderBy(i => i, StringComparer.Ordinal).ToList();
            for (var i = 1; i < ids.Count; i++) lista.Add((ids[0], ids[i], grupo.Key));
        }
        return lista;
    }
}
