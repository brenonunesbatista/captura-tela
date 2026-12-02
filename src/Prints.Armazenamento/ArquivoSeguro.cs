namespace Prints.Armazenamento;

/// <summary>Gravação atômica de arquivos de texto do app (evita JSON pela metade se o PC desligar).</summary>
internal static class ArquivoSeguro
{
    public static void GravarTexto(string caminho, string conteudo)
    {
        var pasta = Path.GetDirectoryName(caminho);
        if (!string.IsNullOrEmpty(pasta)) Directory.CreateDirectory(pasta);

        var temporario = caminho + ".tmp";
        File.WriteAllText(temporario, conteudo);
        File.Move(temporario, caminho, overwrite: true);
    }
}
