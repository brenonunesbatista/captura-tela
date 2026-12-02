namespace Prints.Core.Nomes;

/// <summary>Valores disponíveis para as variáveis do padrão de nome.</summary>
public sealed record ContextoNome
{
    public DateTime Momento { get; init; } = DateTime.Now;
    public string Rotulo { get; init; } = "";
    /// <summary>Nome do aplicativo/janela capturada ({app}).</summary>
    public string App { get; init; } = "";
    /// <summary>Número do monitor ({monitor}), começando em 1. Zero = não se aplica.</summary>
    public int Monitor { get; init; }
    public int Contador { get; init; } = 1;
    public int DigitosContador { get; init; } = 3;
}
