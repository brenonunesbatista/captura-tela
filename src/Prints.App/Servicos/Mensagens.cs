using System.Windows;
using Prints.Core.Servicos;

namespace Prints.App.Servicos;

public sealed class Mensagens : IMensagens
{
    private static Window? Dona() =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(j => j.IsActive);

    public void Informar(string titulo, string texto) => Mostrar(titulo, texto, MessageBoxButton.OK, MessageBoxImage.Information);

    public void Erro(string titulo, string texto) => Mostrar(titulo, texto, MessageBoxButton.OK, MessageBoxImage.Warning);

    public bool Confirmar(string titulo, string texto) =>
        Mostrar(titulo, texto, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private static MessageBoxResult Mostrar(string titulo, string texto, MessageBoxButton botoes, MessageBoxImage icone)
    {
        var dona = Dona();
        return dona is null
            ? MessageBox.Show(texto, titulo, botoes, icone)
            : MessageBox.Show(dona, texto, titulo, botoes, icone);
    }
}
