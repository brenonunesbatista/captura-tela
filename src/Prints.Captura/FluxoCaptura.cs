using System.Windows;
using Prints.Core.Captura;
using Prints.Core.Configuracao;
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

    private bool _selecionando;

    /// <summary>Atalho → overlay sobre a tela congelada → editor.</summary>
    public Task AreaAsync() => AreaAsync(atrasoSegundos: 0);

    /// <summary>Espera alguns segundos (para abrir menus e dicas), congela a tela e abre o overlay.</summary>
    public Task ComAtrasoAsync() => AreaAsync(configuracoes.Atual.AtrasoSegundos);

    /// <summary>Captura de novo a última área, sem overlay. Sem área anterior, abre o overlay.</summary>
    public async Task RepetirAreaAsync()
    {
        if (configuracoes.Atual.UltimaArea is not { } ultima)
        {
            await AreaAsync();
            return;
        }
        var area = new Retangulo(ultima.X, ultima.Y, ultima.Largura, ultima.Altura).Intersecao(captura.TelaVirtual());
        if (area.Vazio)
        {
            // A área anterior era de um monitor que não está mais conectado.
            await AreaAsync();
            return;
        }

        var restaurar = OcultarJanelasDoApp();
        try
        {
            if (restaurar is not null) await Task.Delay(EsperaAposOcultar);
            var imagem = captura.CapturarRegiao(area, configuracoes.Atual.IncluirCursor);
            restaurar = null;
            Entregar(new ResultadoCaptura(imagem, area, DateTime.Now, Monitor: MonitorDe(area)));
        }
        finally
        {
            restaurar?.Invoke();
        }
    }

    private async Task AreaAsync(int atrasoSegundos)
    {
        if (_selecionando) return; // atalho apertado de novo com o overlay aberto
        _selecionando = true;
        var restaurar = OcultarJanelasDoApp();
        try
        {
            if (restaurar is not null) await Task.Delay(EsperaAposOcultar);
            if (atrasoSegundos > 0) await JanelaContagem.ContarAsync(atrasoSegundos, captura.MonitorSobOMouse().AreaDeTrabalho);

            // Congela a tela inteira antes de mostrar o overlay: menus e dicas abertos ficam no print.
            var virtualArea = captura.TelaVirtual();
            var momento = DateTime.Now;
            var congelada = captura.CapturarRegiao(virtualArea, configuracoes.Atual.IncluirCursor);
            var sessao = new SessaoSelecao(congelada, virtualArea, captura.Monitores(), captura.JanelasVisiveis());
            sessao.Abrir();
            var escolha = await sessao.Resultado;
            if (escolha is null)
            {
                log.Info("Seleção de área cancelada.");
                return;
            }

            var imagem = congelada.Recortar(escolha.Area.Deslocar(-virtualArea.X, -virtualArea.Y));
            configuracoes.Atualizar(c => c.UltimaArea = new AreaSalva { X = escolha.Area.X, Y = escolha.Area.Y, Largura = escolha.Area.Largura, Altura = escolha.Area.Altura });
            restaurar = null;
            Entregar(new ResultadoCaptura(imagem, escolha.Area, momento, App: escolha.Janela?.App ?? "", Monitor: MonitorDe(escolha.Area)));
        }
        finally
        {
            _selecionando = false;
            restaurar?.Invoke();
        }
    }

    private void Entregar(ResultadoCaptura resultado)
    {
        log.Info($"Captura {resultado.Imagem.Largura}x{resultado.Imagem.Altura}.");
        editor.Abrir(resultado);
    }

    private int MonitorDe(Retangulo area) => SelecaoArea.MonitorDe(area, captura.Monitores())?.Numero ?? 0;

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
