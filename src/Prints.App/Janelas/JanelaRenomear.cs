using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Prints.App.Janelas;

/// <summary>Caixa pequena para digitar um nome (renomear arquivo, apelido de pasta favorita).</summary>
public sealed class JanelaRenomear : Window
{
    private readonly TextBox _campo;

    public JanelaRenomear(string titulo, string rotulo, string valorInicial)
    {
        Title = titulo;
        Width = 440;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        if (TryFindResource("JanelaPadrao") is Style estilo) Style = estilo;

        var painel = new StackPanel { Margin = new Thickness(16) };
        var label = new Label { Content = rotulo };
        _campo = new TextBox { Text = valorInicial, MinHeight = 30, VerticalContentAlignment = VerticalAlignment.Center };
        label.Target = _campo;
        AutomationProperties.SetName(_campo, rotulo.Replace("_", ""));
        painel.Children.Add(label);
        painel.Children.Add(_campo);

        var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var ok = new Button { Content = "_OK", IsDefault = true, MinWidth = 90 };
        if (TryFindResource("BotaoPrincipal") is Style principal) ok.Style = principal;
        ok.Click += (_, _) => DialogResult = true;
        botoes.Children.Add(ok);
        botoes.Children.Add(new Button { Content = "Cancelar", IsCancel = true, MinWidth = 90, Margin = new Thickness(8, 0, 0, 0) });
        painel.Children.Add(botoes);
        Content = painel;

        Loaded += (_, _) =>
        {
            _campo.Focus();
            _campo.SelectAll();
        };
    }

    public string Valor => _campo.Text.Trim();
}
