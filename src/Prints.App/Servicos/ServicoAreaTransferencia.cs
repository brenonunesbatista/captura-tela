using System.Runtime.InteropServices;
using System.Windows;
using Prints.Core.Imagem;
using Prints.Core.Servicos;
using Prints.Editor;

namespace Prints.App.Servicos;

/// <summary>
/// Copia a imagem em dois formatos: "PNG" (preferido por navegadores, WhatsApp Web, chats) e
/// bitmap (Office, Paint, e-mail). A imagem copiada é sempre a final, já com borrões aplicados.
/// </summary>
public sealed class ServicoAreaTransferencia(ILog log) : IClipboardService
{
    private const int Tentativas = 6;

    public void CopiarImagem(ImagemBgra imagem)
    {
        var dados = new DataObject();
        dados.SetData("PNG", new MemoryStream(ConversorImagem.CodificarPng(imagem)), autoConvert: false);
        dados.SetImage(ConversorImagem.SemAlfa(imagem));
        Colocar(dados);
    }

    public void CopiarTexto(string texto)
    {
        var dados = new DataObject();
        dados.SetText(texto, TextDataFormat.UnicodeText);
        Colocar(dados);
    }

    private void Colocar(DataObject dados)
    {
        // Outro programa pode estar com a área de transferência aberta por um instante.
        for (var i = 1; ; i++)
        {
            try
            {
                Clipboard.SetDataObject(dados, copy: true);
                return;
            }
            catch (COMException ex) when (i < Tentativas)
            {
                log.Aviso($"Área de transferência ocupada (tentativa {i}): 0x{ex.HResult:X8}");
                Thread.Sleep(60 * i);
            }
            catch (COMException ex)
            {
                log.Erro("Não foi possível usar a área de transferência.", ex);
                throw new InvalidOperationException("A área de transferência está sendo usada por outro programa. Tente copiar de novo em alguns segundos.", ex);
            }
        }
    }
}
