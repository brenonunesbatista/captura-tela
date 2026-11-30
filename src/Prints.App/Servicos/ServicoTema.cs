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

    public void Aplicar()
    {
        var escuro = _configuracoes.Atual.Tema switch
        {
            TemaApp.Claro => false,
            TemaApp.Escuro => true,
            _ => WindowsEstaEscuro(),
        };

        var dicionarios = Application.Current.Resources.MergedDictionaries;
        if (dicionarios.Count > 0 && escuro == Escuro && dicionarios[0].Source is not null) return;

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
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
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
