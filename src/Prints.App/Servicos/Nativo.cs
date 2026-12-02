using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Prints.App.Servicos;

internal static partial class Nativo
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

    /// <summary>Deixa a barra de título escura ou clara, acompanhando o tema do app.</summary>
    public static void AplicarBarraDeTitulo(Window janela, bool escuro)
    {
        var hwnd = new WindowInteropHelper(janela).Handle;
        if (hwnd == IntPtr.Zero) return;
        var valor = escuro ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref valor, sizeof(int));
    }
}
