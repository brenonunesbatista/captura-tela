using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using Prints.Core.Atalhos;
using Prints.Core.Modulos;
using Prints.Core.Servicos;

namespace Prints.App.Servicos;

/// <summary>
/// Atalhos globais com RegisterHotKey, numa janela invisível só de mensagens. Funcionam com
/// qualquer aplicativo em primeiro plano (exceto apps rodando como administrador, por isolamento do Windows).
/// </summary>
public sealed partial class ServicoAtalhos : IHotkeyService, IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8, MOD_NOREPEAT = 0x4000;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(IntPtr hwnd, int id, uint modificadores, uint tecla);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(IntPtr hwnd, int id);

    private readonly RegistroModulos _modulos;
    private readonly ISettingsService _configuracoes;
    private readonly ControladorApp _controlador;
    private readonly ILog _log;
    private readonly HwndSource _janela;
    private readonly Dictionary<int, AcaoModulo> _registrados = [];
    private Dictionary<string, Atalho> _ultimosAplicados = new();

    public ServicoAtalhos(RegistroModulos modulos, ISettingsService configuracoes, ControladorApp controlador, ILog log)
    {
        _modulos = modulos;
        _configuracoes = configuracoes;
        _controlador = controlador;
        _log = log;
        _janela = new HwndSource(new HwndSourceParameters("PrintsAtalhos") { ParentWindow = HWND_MESSAGE, Width = 0, Height = 0 });
        _janela.AddHook(Processar);
        _configuracoes.Alterado += (_, _) => _janela.Dispatcher.BeginInvoke(ReaplicarSeMudou);
    }

    public bool Suspenso { get; set; }

    /// <summary>Atalhos que não puderam ser registrados na última aplicação (em uso por outro programa).</summary>
    public IReadOnlyList<(string AcaoId, Atalho Atalho)> UltimasFalhas { get; private set; } = [];

    public IReadOnlyList<(string AcaoId, Atalho Atalho)> RegistrarTodos()
    {
        RemoverTodos();
        var falhas = new List<(string, Atalho)>();
        var atalhos = _modulos.ResolverAtalhos(_configuracoes.Atual.Atalhos);
        var acoes = _modulos.TodasAsAcoes().ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
        var id = 1;

        foreach (var (acaoId, atalho) in atalhos)
        {
            if (!acoes.TryGetValue(acaoId, out var acao)) continue;
            if (!TentarConverter(atalho, out var mods, out var vk))
            {
                _log.Aviso($"Atalho inválido para {acaoId}: {atalho}");
                continue;
            }
            if (RegisterHotKey(_janela.Handle, id, mods | MOD_NOREPEAT, vk))
            {
                _registrados[id] = acao;
            }
            else
            {
                _log.Aviso($"Atalho {atalho} ({acaoId}) já está em uso por outro programa (erro {Marshal.GetLastPInvokeError()}).");
                falhas.Add((acaoId, atalho));
            }
            id++;
        }

        _ultimosAplicados = new Dictionary<string, Atalho>(atalhos, StringComparer.OrdinalIgnoreCase);
        UltimasFalhas = falhas;
        return falhas;
    }

    public void RemoverTodos()
    {
        foreach (var id in _registrados.Keys) UnregisterHotKey(_janela.Handle, id);
        _registrados.Clear();
    }

    private void ReaplicarSeMudou()
    {
        var novos = _modulos.ResolverAtalhos(_configuracoes.Atual.Atalhos);
        if (novos.Count == _ultimosAplicados.Count && novos.All(p => _ultimosAplicados.TryGetValue(p.Key, out var a) && a == p.Value)) return;
        RegistrarTodos();
    }

    /// <summary>Converte "Ctrl+Shift+D1" para os códigos do RegisterHotKey.</summary>
    public static bool TentarConverter(Atalho atalho, out uint modificadores, out uint teclaVirtual)
    {
        modificadores = 0;
        teclaVirtual = 0;
        if (!Enum.TryParse<Key>(atalho.Tecla, ignoreCase: true, out var tecla) || tecla == Key.None) return false;
        teclaVirtual = (uint)KeyInterop.VirtualKeyFromKey(tecla);
        if (teclaVirtual == 0) return false;
        if (atalho.Modificadores.HasFlag(Modificadores.Ctrl)) modificadores |= MOD_CONTROL;
        if (atalho.Modificadores.HasFlag(Modificadores.Alt)) modificadores |= MOD_ALT;
        if (atalho.Modificadores.HasFlag(Modificadores.Shift)) modificadores |= MOD_SHIFT;
        if (atalho.Modificadores.HasFlag(Modificadores.Win)) modificadores |= MOD_WIN;
        return true;
    }

    private IntPtr Processar(IntPtr hwnd, int mensagem, IntPtr wParam, IntPtr lParam, ref bool tratado)
    {
        if (mensagem != WM_HOTKEY) return IntPtr.Zero;
        tratado = true;
        if (!Suspenso && _registrados.TryGetValue(wParam.ToInt32(), out var acao))
            _ = _controlador.ExecutarAsync(acao);
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        RemoverTodos();
        _janela.RemoveHook(Processar);
        _janela.Dispose();
    }
}
