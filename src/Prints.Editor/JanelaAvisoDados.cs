using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Prints.Editor;

/// <summary>Aviso "Revise se há dados pessoais" antes de salvar ou copiar um print sem borrão.</summary>
internal sealed class JanelaAvisoDados : Window
{
    private readonly CheckBox _naoMostrar;

    public JanelaAvisoDados()
    {
        Title = "Revise se há dados pessoais";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        if (TryFindResource("JanelaPadrao") is Style estilo) Style = estilo;

        var painel = new StackPanel { Margin = new Thickness(20), MaxWidth = 440 };
        painel.Children.Add(new TextBlock
        {
            Text = "Revise se há dados pessoais",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8),
        });
        painel.Children.Add(new TextBlock
        {
            Text = "Este print não tem nenhum borrão nem tarja. Se aparecer nome, CPF, e-mail, telefone ou outro dado de cliente, " +
                   "use Borrar (B) ou Tarja (X) antes de salvar ou copiar.",
            TextWrapping = TextWrapping.Wrap,
        });
        _naoMostrar = new CheckBox { Content = "Não mostrar este aviso de novo", Margin = new Thickness(0, 14, 0, 0) };
        painel.Children.Add(_naoMostrar);

        var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        var continuar = new Button { Content = "_Continuar", IsDefault = true, MinWidth = 100 };
        if (TryFindResource("BotaoPrincipal") is Style principal) continuar.Style = principal;
        continuar.Click += (_, _) => DialogResult = true;
        var voltar = new Button { Content = "_Voltar e borrar", IsCancel = true, MinWidth = 100, Margin = new Thickness(8, 0, 0, 0) };
        botoes.Children.Add(continuar);
        botoes.Children.Add(voltar);
        painel.Children.Add(botoes);
        AutomationProperties.SetName(painel, Title);
        Content = painel;
        Loaded += (_, _) => continuar.Focus();
    }

    public bool NaoMostrarMais => _naoMostrar.IsChecked == true;
}
