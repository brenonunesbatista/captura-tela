using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Prints.App.Janelas;

/// <summary>
/// Aviso pequeno no canto da tela, acima do relógio. Não pega o foco (quem está digitando em outro
/// app continua digitando) e some sozinho, a não ser que o mouse esteja em cima.
/// </summary>
public sealed partial class JanelaNotificacao : Window
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80;

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static partial IntPtr GetWindowLongPtr(IntPtr hwnd, int indice);
    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static partial IntPtr SetWindowLongPtr(IntPtr hwnd, int indice, IntPtr valor);

    private readonly DispatcherTimer _relogio;

    public JanelaNotificacao(string titulo, string texto, IEnumerable<(string Texto, Action Acao)> acoes, TimeSpan duracao)
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Width = 360;
        SizeToContent = SizeToContent.Height;
        if (TryFindResource("JanelaPadrao") is Style estilo) Style = estilo;
        BorderThickness = new Thickness(1);
        SetResourceReference(BorderBrushProperty, "Borda");
        SetResourceReference(BackgroundProperty, "FundoCartao");

        var painel = new StackPanel { Margin = new Thickness(14, 12, 14, 12) };
        var topo = new DockPanel();
        var fechar = new Button { Content = "✕", Padding = new Thickness(6, 0, 6, 0), MinHeight = 24, BorderThickness = new Thickness(0), Background = Brushes.Transparent };
        AutomationProperties.SetName(fechar, "Fechar aviso");
        fechar.Click += (_, _) => Close();
        DockPanel.SetDock(fechar, Dock.Right);
        topo.Children.Add(fechar);
        topo.Children.Add(new TextBlock { Text = titulo, FontWeight = FontWeights.SemiBold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center });
        painel.Children.Add(topo);
        var corpo = new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), FontSize = 12 };
        corpo.SetResourceReference(TextBlock.ForegroundProperty, "TextoSecundario");
        painel.Children.Add(corpo);

        var linha = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        foreach (var (rotulo, acao) in acoes)
        {
            var botao = new Button { Content = rotulo, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 4, 10, 4), MinHeight = 28 };
            botao.Click += (_, _) =>
            {
                Close();
                acao();
            };
            linha.Children.Add(botao);
        }
        if (linha.Children.Count > 0) painel.Children.Add(linha);
        Content = painel;
        AutomationProperties.SetName(this, titulo);

        _relogio = new DispatcherTimer { Interval = duracao };
        _relogio.Tick += (_, _) =>
        {
            if (IsMouseOver) return; // espera o mouse sair
            Close();
        };
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var estiloEx = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(estiloEx | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
        };
        Loaded += (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - ActualWidth - 12;
            Top = area.Bottom - ActualHeight - 12;
            _relogio.Start();
        };
        Closed += (_, _) => _relogio.Stop();
    }
}
