using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using Prints.App.Janelas;
using Prints.Core.Captura;
using Prints.Core.Imagem;
using Prints.Core.Servicos;
using Prints.Editor;

namespace Prints.App.Servicos;

public sealed class AcoesArquivo(IHistoryService historico, IEditorService editor, IClipboardService areaTransferencia,
                                 IMensagens mensagens, ILog log) : IAcoesArquivo
{
    public static readonly string[] ExtensoesDeImagem = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff"];

    public void MostrarNoExplorer(string caminho)
    {
        try
        {
            if (File.Exists(caminho))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{caminho}\"") { UseShellExecute = true });
            else if (Directory.Exists(Path.GetDirectoryName(caminho)))
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Path.GetDirectoryName(caminho)}\"") { UseShellExecute = true });
            else
                mensagens.Erro("Abrir pasta", "A pasta deste print não existe mais. Ele pode ter sido movido ou apagado fora do Prints.");
        }
        catch (Win32Exception ex)
        {
            log.Erro("Falha ao abrir o Explorer.", ex);
            mensagens.Erro("Abrir pasta", "Não foi possível abrir o Explorer.");
        }
    }

    public void AbrirNoEditor(string caminho)
    {
        var imagem = Ler(caminho);
        if (imagem is null) return;
        editor.Abrir(new ResultadoCaptura(imagem, new Retangulo(0, 0, imagem.Largura, imagem.Altura), DateTime.Now));
    }

    public void CopiarArquivo(string caminho)
    {
        var imagem = Ler(caminho);
        if (imagem is null) return;
        try
        {
            areaTransferencia.CopiarImagem(imagem);
        }
        catch (InvalidOperationException ex)
        {
            mensagens.Erro("Copiar", ex.Message);
        }
    }

    public bool Renomear(ItemHistorico item, object? janelaDona = null)
    {
        if (item.SoCopiado)
        {
            mensagens.Informar("Renomear", "Este print só foi copiado e não tem arquivo. Use \"Mover para...\" para salvá-lo numa pasta.");
            return false;
        }
        var dialogo = new JanelaRenomear("Renomear print", "_Novo nome", Path.GetFileNameWithoutExtension(item.Caminho))
        {
            Owner = janelaDona as Window,
        };
        if (dialogo.ShowDialog() != true || dialogo.Valor.Length == 0) return false;
        try
        {
            historico.Renomear(item.Id, dialogo.Valor);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            log.Erro("Falha ao renomear.", ex);
            mensagens.Erro("Renomear", ex is UnauthorizedAccessException
                ? "Você não tem permissão para renomear este arquivo."
                : ex.Message);
            return false;
        }
    }

    /// <summary>Manda o arquivo para a Lixeira do Windows (dá para recuperar).</summary>
    public bool ExcluirParaLixeira(string caminho)
    {
        try
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(caminho,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            log.Erro("Falha ao mandar para a Lixeira.", ex);
            mensagens.Erro("Excluir", "Não foi possível mandar o arquivo para a Lixeira. Ele pode estar aberto em outro programa.");
            return false;
        }
    }

    private ImagemBgra? Ler(string caminho)
    {
        try
        {
            return ConversorImagem.LerArquivo(caminho);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or ArgumentException)
        {
            log.Erro("Falha ao ler imagem.", ex);
            mensagens.Erro("Abrir imagem", File.Exists(caminho)
                ? "Não foi possível abrir este arquivo como imagem."
                : "O arquivo não foi encontrado. Ele pode ter sido movido ou apagado fora do Prints.");
            return null;
        }
    }

    /// <summary>Arrastar para dentro do app: arquivos de imagem ou uma imagem solta.</summary>
    public static bool AceitaArrasto(IDataObject dados) =>
        dados.GetDataPresent(DataFormats.Bitmap)
        || (dados.GetData(DataFormats.FileDrop) is string[] arquivos && arquivos.Any(EhImagem));

    public void ReceberArrasto(IDataObject dados)
    {
        if (dados.GetData(DataFormats.FileDrop) is string[] arquivos)
        {
            foreach (var arquivo in arquivos.Where(EhImagem).Take(5)) AbrirNoEditor(arquivo);
            return;
        }
        if (dados.GetData(DataFormats.Bitmap) is System.Windows.Media.Imaging.BitmapSource bitmap)
        {
            var imagem = ConversorImagem.DeBitmap(bitmap);
            editor.Abrir(new ResultadoCaptura(imagem, new Retangulo(0, 0, imagem.Largura, imagem.Altura), DateTime.Now));
        }
    }

    private static bool EhImagem(string caminho) =>
        ExtensoesDeImagem.Contains(Path.GetExtension(caminho), StringComparer.OrdinalIgnoreCase);
}
