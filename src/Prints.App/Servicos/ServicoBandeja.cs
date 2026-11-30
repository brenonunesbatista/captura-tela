using System.Windows;
using Prints.Core.Atalhos;
using Prints.Core.Modulos;
using Prints.Core.Servicos;
using Forms = System.Windows.Forms;

namespace Prints.App.Servicos;

/// <summary>Ícone ao lado do relógio, com menu montado a partir dos módulos registrados.</summary>
public sealed class ServicoBandeja : ITrayService, IDisposable
{
    private readonly RegistroModulos _modulos;
    private readonly ControladorApp _controlador;
    private readonly ISettingsService _configuracoes;
    private readonly Forms.NotifyIcon _icone;

    public ServicoBandeja(RegistroModulos modulos, ControladorApp controlador, ISettingsService configuracoes)
    {
        _modulos = modulos;
        _controlador = controlador;
        _configuracoes = configuracoes;

        _icone = new Forms.NotifyIcon
        {
            Text = "Prints",
            Icon = CarregarIcone(),
            Visible = true,
        };
        _icone.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) _controlador.MostrarJanelaPrincipal();
        };
        AtualizarMenu();
        _configuracoes.Alterado += (_, _) => Application.Current.Dispatcher.BeginInvoke(AtualizarMenu);
    }

    public void AtualizarMenu()
    {
        var menu = new Forms.ContextMenuStrip { ShowImageMargin = false };
        var atalhos = _modulos.ResolverAtalhos(_configuracoes.Atual.Atalhos);

        foreach (var modulo in _modulos.Modulos)
        {
            var acoes = modulo.Acoes.Where(a => a.MostrarNaBandeja).ToList();
            if (acoes.Count == 0) continue;
            if (menu.Items.Count > 0) menu.Items.Add(new Forms.ToolStripSeparator());

            foreach (var acao in acoes)
            {
                var item = new Forms.ToolStripMenuItem(acao.Texto);
                if (atalhos.TryGetValue(acao.Id, out var atalho)) item.ShortcutKeyDisplayString = atalho.ParaExibicao();
                var capturada = acao;
                item.Click += async (_, _) => await _controlador.ExecutarAsync(capturada);
                menu.Items.Add(item);
            }
        }

        if (menu.Items.Count > 0) menu.Items.Add(new Forms.ToolStripSeparator());
        var abrir = new Forms.ToolStripMenuItem("Abrir o Prints") { Font = new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold) };
        abrir.Click += (_, _) => _controlador.MostrarJanelaPrincipal();
        menu.Items.Add(abrir);
        var historico = new Forms.ToolStripMenuItem("Histórico");
        historico.Click += (_, _) => _controlador.AbrirHistorico();
        menu.Items.Add(historico);
        var configurar = new Forms.ToolStripMenuItem("Configurações");
        configurar.Click += (_, _) => _controlador.AbrirConfiguracoes();
        menu.Items.Add(configurar);
        menu.Items.Add(new Forms.ToolStripSeparator());
        var sair = new Forms.ToolStripMenuItem("Sair");
        sair.Click += (_, _) => _controlador.Sair();
        menu.Items.Add(sair);

        var antigo = _icone.ContextMenuStrip;
        _icone.ContextMenuStrip = menu;
        antigo?.Dispose();
    }

    public void Notificar(string titulo, string texto)
    {
        // Balão da bandeja: vira notificação do Windows 10/11 e não rouba o foco.
        _icone.ShowBalloonTip(4000, titulo, texto, Forms.ToolTipIcon.None);
    }

    private static System.Drawing.Icon CarregarIcone()
    {
        var recurso = Application.GetResourceStream(new Uri("pack://application:,,,/Recursos/prints.ico"))
                      ?? throw new InvalidOperationException("Ícone do app não encontrado.");
        using var fluxo = recurso.Stream;
        return new System.Drawing.Icon(fluxo, Forms.SystemInformation.SmallIconSize);
    }

    public void Dispose()
    {
        _icone.Visible = false;
        _icone.ContextMenuStrip?.Dispose();
        _icone.Icon?.Dispose();
        _icone.Dispose();
    }
}
