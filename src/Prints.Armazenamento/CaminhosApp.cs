namespace Prints.Armazenamento;

/// <summary>
/// Onde o app guarda seus próprios arquivos: %LOCALAPPDATA%\Prints (configurações, histórico,
/// miniaturas e logs). Os prints do usuário ficam nas pastas escolhidas por ele, nunca aqui.
/// </summary>
public sealed class CaminhosApp
{
    public CaminhosApp(string? raiz = null)
    {
        Raiz = raiz ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "Prints");
    }

    public string Raiz { get; }
    public string Configuracoes => Path.Combine(Raiz, "settings.json");
    public string Historico => Path.Combine(Raiz, "historico.json");
    public string Miniaturas => Path.Combine(Raiz, "miniaturas");
    public string Logs => Path.Combine(Raiz, "logs");

    /// <summary>Pasta padrão dos prints na primeira execução: Imagens\Prints do usuário.</summary>
    public static string PastaPadraoDosPrints()
    {
        var imagens = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures, Environment.SpecialFolderOption.DoNotVerify);
        if (string.IsNullOrEmpty(imagens))
            imagens = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Pictures");
        return Path.Combine(imagens, "Prints");
    }
}
