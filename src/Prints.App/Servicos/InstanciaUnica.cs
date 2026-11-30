namespace Prints.App.Servicos;

/// <summary>
/// Garante uma única instância por usuário. Se o app já estiver aberto, a segunda execução
/// só avisa a primeira (que traz a janela para frente) e termina.
/// </summary>
public sealed class InstanciaUnica : IDisposable
{
    private const string NomeMutex = @"Local\Prints.InstanciaUnica.7c1f3a52";
    private const string NomeEvento = @"Local\Prints.Mostrar.7c1f3a52";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle? _evento;
    private readonly RegisteredWaitHandle? _espera;

    private InstanciaUnica(Mutex mutex, EventWaitHandle evento, Action aoPedirParaMostrar)
    {
        _mutex = mutex;
        _evento = evento;
        _espera = ThreadPool.RegisterWaitForSingleObject(evento, (_, _) => aoPedirParaMostrar(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>
    /// Tenta ser a instância principal. Retorna null se já houver outra aberta
    /// (e nesse caso já pediu para ela aparecer).
    /// </summary>
    public static InstanciaUnica? Assumir(Action aoPedirParaMostrar)
    {
        var mutex = new Mutex(initiallyOwned: true, NomeMutex, out var criadoAgora);
        if (!criadoAgora)
        {
            mutex.Dispose();
            if (EventWaitHandle.TryOpenExisting(NomeEvento, out var existente))
            {
                using (existente) existente.Set();
            }
            return null;
        }

        var evento = new EventWaitHandle(false, EventResetMode.AutoReset, NomeEvento);
        return new InstanciaUnica(mutex, evento, aoPedirParaMostrar);
    }

    public void Dispose()
    {
        _espera?.Unregister(null);
        _evento?.Dispose();
        try { _mutex.ReleaseMutex(); } catch (ApplicationException) { }
        _mutex.Dispose();
    }
}
