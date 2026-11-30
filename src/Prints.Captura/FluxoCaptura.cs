using System.Windows;
using Prints.Core.Captura;
using Prints.Core.Imagem;
using Prints.Core.Servicos;

namespace Prints.Captura;

/// <summary>Os fluxos de captura: decide o que capturar, esconde as janelas do app e abre o editor.</summary>
public sealed class FluxoCaptura(ICaptureService captura, IEditorService editor, ISettingsService configuracoes, IMensagens mensagens, ILog log)
{
    /// <summary>Tempo para as janelas do Prints sumirem da tela antes do BitBlt.</summary>
    private const int EsperaAposOcultar = 200;

    public async Task TelaInteiraAsync()
    {
        var restaurar = OcultarJanelasDoApp();
        try
        {
            if (restaurar is not null) await Task.Delay(EsperaAposOcultar);
            var monitor = captura.MonitorSobOMouse();
            var imagem = captura.CapturarRegiao(monitor.Area, configuracoes.Atual.IncluirCursor);
            restaurar = null; // deu certo: o editor fica em primeiro plano; o app segue na bandeja
            Entregar(new ResultadoCaptura(imagem, monitor.Area, DateTime.Now, Monitor: monitor.Numero));
        }
        finally
        {
            restaurar?.Invoke();
        }
    }

    public async Task JanelaAtivaAsync()
    {
        var restaurar = OcultarJanelasDoApp();
        try
        {
            // Se a ação veio do botão do Prints, a janela ativa passa a ser a que estava atrás dele.
            if (restaurar is not null) await Task.Delay(EsperaAposOcultar);
            var janela = captura.JanelaAtiva();
            if (janela is null || janela.Area.Vazio)
            {
                mensagens.Informar("Capturar janela", "Nenhuma janela ativa para capturar. Clique na janela desejada e use o atalho.");
                return;
            }
            var imagem = captura.CapturarRegiao(janela.Area, configuracoes.Atual.IncluirCursor);
            restaurar = null;
            Entregar(new ResultadoCaptura(imagem, janela.Area, DateTime.Now, App: janela.App, Monitor: MonitorDe(janela.Area)));
        }
        finally
        {
            restaurar?.Invoke();
        }
    }

    private void Entregar(ResultadoCaptura resultado)
    {
        log.Info($"Captura {resultado.Imagem.Largura}x{resultado.Imagem.Altura}.");
        editor.Abrir(resultado);
    }

    private int MonitorDe(Retangulo area)
    {
        var cx = area.X + area.Largura / 2;
        var cy = area.Y + area.Altura / 2;
        return captura.Monitores().FirstOrDefault(m => m.Area.Contem(cx, cy))?.Numero ?? 0;
    }

    /// <summary>
    /// Esconde as janelas visíveis do Prints para que não saiam no print.
    /// Devolve a ação que as mostra de novo, ou null se nenhuma estava visível.
    /// </summary>
    internal static Action? OcultarJanelasDoApp()
    {
        var visiveis = Application.Current.Windows.OfType<Window>()
            .Where(j => j.IsVisible && j.WindowState != WindowState.Minimized)
            .ToList();
        if (visiveis.Count == 0) return null;
        foreach (var j in visiveis) j.Hide();
        // Só usado quando a captura não acontece (cancelada ou com erro).
        return () =>
        {
            foreach (var j in visiveis) j.Show();
        };
    }
}
