using System.Windows;
using Microsoft.Win32;
using Prints.Core.Configuracao;
using Prints.Core.Servicos;

namespace Prints.App.Servicos;

/// <summary>Tema claro/escuro: segue o Windows ou a escolha feita nas configurações.</summary>
public sealed class ServicoTema : IAparencia, IDisposable
{
    private readonly ISettingsService _configuracoes;

    public ServicoTema(ISettingsService configuracoes)
    {
        _configuracoes = configuracoes;
        SystemEvents.UserPreferenceChanged += AoMudarPreferencia;
        _configuracoes.Alterado += (_, _) => Aplicar();
    }

    public bool Escuro { get; private set; }

    private bool _altoContraste;

    private static bool CorEscura(System.Windows.Media.Color c) => (c.R * 299 + c.G * 587 + c.B * 114) / 1000 < 128;

    private static ResourceDictionary DicionarioAltoContraste()
    {
        static System.Windows.Media.SolidColorBrush P(System.Windows.Media.Color c)
        {
            var b = new System.Windows.Media.SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        return new ResourceDictionary
        {
            ["Fundo"] = P(SystemColors.WindowColor),
            ["FundoCartao"] = P(SystemColors.WindowColor),
            ["FundoCartaoHover"] = P(SystemColors.HighlightColor),
            ["FundoCartaoPressionado"] = P(SystemColors.HighlightColor),
            ["Texto"] = P(SystemColors.WindowTextColor),
            ["TextoSecundario"] = P(SystemColors.WindowTextColor),
            ["Borda"] = P(SystemColors.WindowTextColor),
            ["Destaque"] = P(SystemColors.HighlightColor),
            ["TextoSobreDestaque"] = P(SystemColors.HighlightTextColor),
            ["Foco"] = P(SystemColors.WindowTextColor),
        };
    }

    public void Aplicar()
    {
        var dicionarios = Application.Current.Resources.MergedDictionaries;
        if (SystemParameters.HighContrast)
        {
            // Alto contraste do Windows: usa as cores do sistema em vez do tema próprio.
            Escuro = CorEscura(SystemColors.WindowColor);
            dicionarios[0] = DicionarioAltoContraste();
            _altoContraste = true;
            foreach (Window janela in Application.Current.Windows) Nativo.AplicarBarraDeTitulo(janela, Escuro);
            return;
        }

        var escuro = _configuracoes.Atual.Tema switch
        {
            TemaApp.Claro => false,
            TemaApp.Escuro => true,
            _ => WindowsEstaEscuro(),
        };

        if (!_altoContraste && dicionarios.Count > 0 && escuro == Escuro && dicionarios[0].Source is not null) return;

        _altoContraste = false;
        Escuro = escuro;
        dicionarios[0] = new ResourceDictionary
        {
            Source = new Uri(escuro ? "/Prints;component/Temas/Escuro.xaml" : "/Prints;component/Temas/Claro.xaml", UriKind.Relative),
        };

        foreach (Window janela in Application.Current.Windows) Nativo.AplicarBarraDeTitulo(janela, escuro);
    }

    /// <summary>Chamar no SourceInitialized de cada janela nova.</summary>
    public void AplicarNaJanela(Window janela) => Nativo.AplicarBarraDeTitulo(janela, Escuro);

    void IAparencia.AplicarNaJanela(object janela)
    {
        if (janela is Window w) AplicarNaJanela(w);
    }

    private void AoMudarPreferencia(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.Accessibility)
            Application.Current?.Dispatcher.BeginInvoke(Aplicar);
    }

    private static bool WindowsEstaEscuro()
    {
        try
        {
            using var chave = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return chave?.GetValue("AppsUseLightTheme") is int claro && claro == 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Dispose() => SystemEvents.UserPreferenceChanged -= AoMudarPreferencia;
}
