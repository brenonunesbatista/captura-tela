using Microsoft.Extensions.DependencyInjection;
using Prints.Core.Captura;
using Prints.Core.Servicos;

namespace Prints.Editor;

public sealed class ServicoEditor(IServiceProvider servicos) : IEditorService
{
    public void Abrir(ResultadoCaptura captura)
    {
        var janela = ActivatorUtilities.CreateInstance<JanelaEditor>(servicos, captura);
        janela.Show();
        janela.Activate();
    }
}
