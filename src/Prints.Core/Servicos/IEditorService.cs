using Prints.Core.Captura;

namespace Prints.Core.Servicos;

/// <summary>Abre o editor de imagem com um print recém-capturado (ou reaberto do histórico).</summary>
public interface IEditorService
{
    void Abrir(ResultadoCaptura captura);
}

/// <summary>Área de transferência do Windows.</summary>
public interface IClipboardService
{
    /// <summary>Copia a imagem (PNG e bitmap, para colar em qualquer app). Lança com mensagem clara se falhar.</summary>
    void CopiarImagem(Imagem.ImagemBgra imagem);

    void CopiarTexto(string texto);
}
