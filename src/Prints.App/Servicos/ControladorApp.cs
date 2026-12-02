using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Prints.App.Janelas;
using Prints.Core.Modulos;
using Prints.Core.Servicos;

namespace Prints.App.Servicos;

/// <summary>Abre as janelas do app e executa as ações dos módulos com tratamento de erro único.</summary>
public sealed class ControladorApp(IServiceProvider servicos, ILog log, IMensagens mensagens)
{
    private JanelaPrincipal? _principal;
    private JanelaConfiguracoes? _configuracoes;
    private JanelaHistorico? _historico;

    public void AbrirHistorico()
    {
        if (_historico is null)
        {
            _historico = servicos.GetRequiredService<JanelaHistorico>();
            _historico.Closed += (_, _) => _historico = null;
        }
        Trazer(_historico);
    }

    public void MostrarJanelaPrincipal()
    {
        if (_principal is null)
        {
            _principal = servicos.GetRequiredService<JanelaPrincipal>();
            _principal.Closed += (_, _) => _principal = null;
        }
        Trazer(_principal);
    }

    public void AbrirConfiguracoes()
    {
        if (_configuracoes is null)
        {
            _configuracoes = servicos.GetRequiredService<JanelaConfiguracoes>();
            _configuracoes.Closed += (_, _) => _configuracoes = null;
        }
        Trazer(_configuracoes);
    }

    public async Task ExecutarAsync(AcaoModulo acao)
    {
        try
        {
            log.Info($"Ação: {acao.Id}");
            await acao.Executar();
        }
        catch (Exception ex)
        {
            log.Erro($"Falha na ação {acao.Id}.", ex);
            mensagens.Erro("Prints", $"Não foi possível concluir \"{acao.Texto}\".\n\n{ex.Message}");
        }
    }

    public void Sair()
    {
        log.Info("Encerrando.");
        App.MarcarEncerrando();
        Application.Current.Shutdown();
    }

    private static void Trazer(Window janela)
    {
        if (!janela.IsVisible) janela.Show();
        if (janela.WindowState == WindowState.Minimized) janela.WindowState = WindowState.Normal;
        janela.Activate();
        // Truque comum para garantir que a janela venha para a frente mesmo quando outro app tem o foco.
        janela.Topmost = true;
        janela.Topmost = false;
        janela.Focus();
    }
}
