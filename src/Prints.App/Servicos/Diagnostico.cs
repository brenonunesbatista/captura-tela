using System.Diagnostics;

namespace Prints.App.Servicos;

/// <summary>Números de desempenho do próprio processo (nada sobre o conteúdo dos prints).</summary>
public static class Diagnostico
{
    public static string Resumo()
    {
        using var p = Process.GetCurrentProcess();
        p.Refresh();
        return $"conjunto de trabalho {p.WorkingSet64 / 1048576.0:0} MB, memória privada {p.PrivateMemorySize64 / 1048576.0:0} MB, " +
               $"heap gerenciado {GC.GetTotalMemory(false) / 1048576.0:0} MB";
    }
}
