using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Prints.Core.Imagem;

namespace Prints.Captura;

/// <summary>
/// Contagem regressiva da captura com atraso: um quadradinho no canto do monitor que não pega o
/// foco (para menus e dicas continuarem abertos) e some antes da captura.
/// </summary>
internal sealed class JanelaContagem : Window
{
    private readonly TextBlock _numero;

    private JanelaContagem(Retangulo areaDeTrabalho)
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        Width = 72;
        Height = 72;
        Background = new SolidColorBrush(Color.FromArgb(0xF0, 0x20, 0x20, 0x20));
        Title = "Prints - contagem";
        _numero = new TextBlock
        {
            Foreground = Brushes.White,
            FontSize = 34,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Content = _numero;
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var estilo = NativoCaptura.GetWindowLongPtr(hwnd, NativoCaptura.GWL_EXSTYLE).ToInt64();
            NativoCaptura.SetWindowLongPtr(hwnd, NativoCaptura.GWL_EXSTYLE, new IntPtr(estilo | NativoCaptura.WS_EX_NOACTIVATE | NativoCaptura.WS_EX_TOOLWINDOW));
            // Canto superior direito da área de trabalho, em pixels físicos.
            var lado = (int)Math.Round(72 * VisualTreeHelper.GetDpi(this).DpiScaleX);
            NativoCaptura.SetWindowPos(hwnd, NativoCaptura.HWND_TOPMOST, areaDeTrabalho.Direita - lado - 24, areaDeTrabalho.Y + 24, lado, lado,
                                       NativoCaptura.SWP_NOACTIVATE | NativoCaptura.SWP_NOOWNERZORDER);
        };
    }

    /// <summary>Mostra a contagem e termina quando ela some da tela.</summary>
    public static async Task ContarAsync(int segundos, Retangulo areaDeTrabalho)
    {
        var janela = new JanelaContagem(areaDeTrabalho);
        try
        {
            janela.Show();
            for (var s = segundos; s > 0; s--)
            {
                janela._numero.Text = s.ToString();
                await Task.Delay(1000);
            }
        }
        finally
        {
            janela.Close();
        }
        // Dá tempo de a janela sumir da tela antes do BitBlt.
        await Dispatcher.Yield(DispatcherPriority.Render);
        await Task.Delay(150);
    }
}
