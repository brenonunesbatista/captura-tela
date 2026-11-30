using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Prints.Core.Imagem;

namespace Prints.Captura;

/// <summary>Janela sem borda que cobre exatamente um monitor e mostra o pedaço congelado da tela.</summary>
internal sealed class JanelaOverlay : Window
{
    private readonly SessaoSelecao _sessao;
    private readonly CamadaSelecao _camada;

    public JanelaOverlay(SessaoSelecao sessao, Retangulo area, BitmapSource fatia)
    {
        _sessao = sessao;
        Area = area;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = false;
        Background = Brushes.Black;
        Cursor = Cursors.Cross;
        Title = "Prints - seleção";
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        _camada = new CamadaSelecao(sessao, area, fatia);
        var grade = new Grid();
        var imagem = new Image { Source = fatia, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(imagem, BitmapScalingMode.NearestNeighbor);
        grade.Children.Add(imagem);
        grade.Children.Add(_camada);
        Content = grade;

        sessao.Mudou += AoMudar;
        MouseMove += (_, _) => _sessao.AtualizarCursor(ShiftPressionado);
        MouseLeftButtonDown += (_, e) =>
        {
            CaptureMouse();
            _sessao.ComecarArrasto(ShiftPressionado);
            e.Handled = true;
        };
        MouseLeftButtonUp += (_, e) =>
        {
            ReleaseMouseCapture();
            _sessao.SoltarArrasto(ShiftPressionado);
            e.Handled = true;
        };
        MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            _sessao.Cancelar();
        };
        PreviewKeyDown += AoTeclar;
        PreviewKeyUp += (_, e) =>
        {
            if (e.Key is Key.LeftShift or Key.RightShift) _sessao.AtualizarCursor(false);
        };
        // Sem foco de teclado (o Windows pode negar), o clique direito continua cancelando.
    }

    public Retangulo Area { get; }

    private static bool ShiftPressionado => Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

    public void Mostrar()
    {
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        Posicionar(hwnd);
        // Mover para um monitor com outra escala dispara a troca de DPI, e o WPF pode
        // redimensionar a janela; posiciona de novo para ficar exatamente sobre o monitor.
        Posicionar(hwnd);
        Show();
        Posicionar(hwnd);
        Loaded += (_, _) => Posicionar(hwnd);
    }

    public void Ativar()
    {
        Activate();
        NativoCaptura.SetForegroundWindow(new WindowInteropHelper(this).Handle);
        Focus();
        Keyboard.Focus(this);
    }

    public void Fechar()
    {
        _sessao.Mudou -= AoMudar;
        Close();
    }

    private void Posicionar(IntPtr hwnd) =>
        NativoCaptura.SetWindowPos(hwnd, NativoCaptura.HWND_TOPMOST, Area.X, Area.Y, Area.Largura, Area.Altura,
                                   NativoCaptura.SWP_NOOWNERZORDER);

    private void AoMudar(object? sender, EventArgs e) => _camada.InvalidateVisual();

    private void AoTeclar(object sender, KeyEventArgs e)
    {
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;
        switch (tecla)
        {
            case Key.Escape:
                _sessao.Cancelar();
                break;
            case Key.Enter:
            case Key.Space:
                _sessao.SelecionarJanelaSobOMouse();
                break;
            case Key.Left: _sessao.Empurrar(-1, 0, ShiftPressionado); break;
            case Key.Right: _sessao.Empurrar(1, 0, ShiftPressionado); break;
            case Key.Up: _sessao.Empurrar(0, -1, ShiftPressionado); break;
            case Key.Down: _sessao.Empurrar(0, 1, ShiftPressionado); break;
            case Key.LeftShift or Key.RightShift:
                _sessao.AtualizarCursor(true);
                break;
            default:
                return;
        }
        e.Handled = true;
    }
}
