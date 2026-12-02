using System.Diagnostics;
using System.Runtime.InteropServices;
using Prints.Core.Captura;
using Prints.Core.Imagem;
using Prints.Core.Servicos;
using static Prints.Captura.NativoCaptura;

namespace Prints.Captura;

/// <summary>
/// Captura por GDI (BitBlt com CAPTUREBLT) da tela virtual. O app roda com DPI Per-Monitor V2,
/// então todas as coordenadas são pixels físicos, inclusive com monitores em escalas diferentes.
/// </summary>
public sealed class ServicoCapturaGdi(ILog log) : ICaptureService
{
    public Retangulo TelaVirtual() => new(
        GetSystemMetrics(SM_XVIRTUALSCREEN), GetSystemMetrics(SM_YVIRTUALSCREEN),
        GetSystemMetrics(SM_CXVIRTUALSCREEN), GetSystemMetrics(SM_CYVIRTUALSCREEN));

    public IReadOnlyList<InfoMonitor> Monitores()
    {
        var lista = new List<InfoMonitor>();
        var indice = 0;
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr _, ref RECT _, IntPtr _) =>
        {
            indice++;
            if (Info(h, indice) is { } info) lista.Add(info);
            return true;
        }, IntPtr.Zero);
        return lista;
    }

    public InfoMonitor MonitorSobOMouse()
    {
        GetCursorPos(out var ponto);
        var h = MonitorFromPoint(ponto, MONITOR_DEFAULTTONEAREST);
        var todos = Monitores();
        var info = Info(h, 0);
        return todos.FirstOrDefault(m => info is not null && m.Area == info.Area)
               ?? info
               ?? todos.First(m => m.Principal);
    }

    private static InfoMonitor? Info(IntPtr hMonitor, int indice)
    {
        var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
        if (!GetMonitorInfo(hMonitor, ref mi)) return null;
        var escala = GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out var dpi, out _) == 0 ? dpi / 96.0 : 1.0;
        // "\\.\DISPLAY2" -> 2, que é o número que o Windows mostra em Configurações > Vídeo.
        var digitos = new string(mi.szDevice.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
        var numero = int.TryParse(digitos, out var n) ? n : indice;
        return new InfoMonitor(numero, mi.szDevice, ParaRetangulo(mi.rcMonitor), ParaRetangulo(mi.rcWork), escala,
                               (mi.dwFlags & MONITORINFOF_PRIMARY) != 0);
    }

    public InfoJanela? JanelaAtiva()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        var raiz = GetAncestor(hwnd, GA_ROOT);
        return DescreverJanela(raiz == IntPtr.Zero ? hwnd : raiz);
    }

    public IReadOnlyList<InfoJanela> JanelasVisiveis()
    {
        var lista = new List<InfoJanela>();
        var meuProcesso = (uint)Environment.ProcessId;
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
            if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int oculta, sizeof(int)) == 0 && oculta != 0) return true;
            if ((GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64() & WS_EX_TOOLWINDOW) != 0 && NativoCaptura.TextoDaJanela(hwnd).Length == 0) return true;
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == meuProcesso) return true;
            if (DescreverJanela(hwnd) is { Area.Vazio: false } info) lista.Add(info);
            return true;
        }, IntPtr.Zero);
        return lista;
    }

    private InfoJanela? DescreverJanela(IntPtr hwnd)
    {
        // Sem a sombra invisível do Windows 10/11 (DWMWA_EXTENDED_FRAME_BOUNDS).
        RECT r;
        if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf<RECT>()) != 0 && !GetWindowRect(hwnd, out r))
            return null;
        var area = ParaRetangulo(r).Intersecao(TelaVirtual());
        return new InfoJanela(hwnd, area, NativoCaptura.TextoDaJanela(hwnd), NomeDoApp(hwnd));
    }

    private string NomeDoApp(IntPtr hwnd)
    {
        try
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0) return "";
            using var processo = Process.GetProcessById((int)pid);
            return processo.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            log.Aviso($"Não foi possível obter o nome do aplicativo: {ex.GetType().Name}");
            return "";
        }
    }

    public ImagemBgra CapturarRegiao(Retangulo regiao, bool incluirCursor)
    {
        var r = regiao.Intersecao(TelaVirtual());
        if (r.Vazio) throw new InvalidOperationException("A área escolhida está fora das telas.");

        var telaDc = GetDC(IntPtr.Zero);
        var memDc = IntPtr.Zero;
        var bitmap = IntPtr.Zero;
        var anterior = IntPtr.Zero;
        try
        {
            memDc = CreateCompatibleDC(telaDc);
            var cabecalho = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = r.Largura,
                biHeight = -r.Altura, // negativo = linhas de cima para baixo
                biPlanes = 1,
                biBitCount = 32,
            };
            bitmap = CreateDIBSection(telaDc, ref cabecalho, 0, out var bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero || bits == IntPtr.Zero)
                throw new InvalidOperationException("Memória insuficiente para capturar uma área tão grande.");
            anterior = SelectObject(memDc, bitmap);

            if (!BitBlt(memDc, 0, 0, r.Largura, r.Altura, telaDc, r.X, r.Y, SRCCOPY | CAPTUREBLT))
                throw new InvalidOperationException("O Windows não permitiu capturar a tela agora. Tente de novo.");

            if (incluirCursor) DesenharCursor(memDc, r);
            GdiFlush();

            var imagem = new ImagemBgra(r.Largura, r.Altura);
            Marshal.Copy(bits, imagem.Pixels, 0, imagem.Pixels.Length);
            // O GDI deixa o canal alfa em zero; o print é sempre opaco.
            for (var i = 3; i < imagem.Pixels.Length; i += 4) imagem.Pixels[i] = 255;
            return imagem;
        }
        finally
        {
            if (anterior != IntPtr.Zero) SelectObject(memDc, anterior);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            if (memDc != IntPtr.Zero) DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, telaDc);
        }
    }

    private static void DesenharCursor(IntPtr memDc, Retangulo r)
    {
        var info = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
        if (!GetCursorInfo(ref info) || (info.flags & CURSOR_SHOWING) == 0 || info.hCursor == IntPtr.Zero) return;
        if (!GetIconInfo(info.hCursor, out var icone)) return;
        try
        {
            var x = info.ptScreenPos.X - icone.xHotspot - r.X;
            var y = info.ptScreenPos.Y - icone.yHotspot - r.Y;
            DrawIconEx(memDc, x, y, info.hCursor, 0, 0, 0, IntPtr.Zero, DI_NORMAL);
        }
        finally
        {
            if (icone.hbmMask != IntPtr.Zero) DeleteObject(icone.hbmMask);
            if (icone.hbmColor != IntPtr.Zero) DeleteObject(icone.hbmColor);
        }
    }

    private static Retangulo ParaRetangulo(RECT r) => Retangulo.DeBordas(r.Left, r.Top, r.Right, r.Bottom);
}
