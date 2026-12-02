using Microsoft.Extensions.DependencyInjection;
using Prints.Core.Captura;
using Prints.Core.Servicos;

namespace Prints.Editor;

public sealed class ServicoEditor(IServiceProvider servicos) : IEditorService
{
    private static void LiberarMemoria()
    {
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
    }

    public void Abrir(ResultadoCaptura captura)
    {
        var janela = ActivatorUtilities.CreateInstance<JanelaEditor>(servicos, captura);
        // A imagem original e as cópias podem ter dezenas de MB; devolve a memória ao fechar.
        janela.Closed += (_, _) => janela.Dispatcher.BeginInvoke(LiberarMemoria, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        janela.Show();
        janela.Activate();
    }
}
