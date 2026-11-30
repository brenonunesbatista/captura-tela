using Prints.Core.Atalhos;

namespace Prints.Core.Modulos;

/// <summary>
/// Uma ação oferecida por um módulo: vira botão na janela principal, item no menu da bandeja
/// e, se tiver atalho, atalho global configurável.
/// </summary>
public sealed class AcaoModulo
{
    public required string Id { get; init; }
    public required string Texto { get; init; }
    public string Descricao { get; init; } = "";

    /// <summary>Caractere da fonte de ícones do Windows (Segoe Fluent Icons / Segoe MDL2 Assets).</summary>
    public string Glifo { get; init; } = "";

    public Atalho? AtalhoPadrao { get; init; }
    public bool MostrarNaJanela { get; init; } = true;
    public bool MostrarNaBandeja { get; init; } = true;
    public required Func<Task> Executar { get; init; }
}
