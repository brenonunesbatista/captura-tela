using System.Windows;
using Prints.App.Janelas;
using Prints.Core.Servicos;

namespace Prints.App.Servicos;

public sealed class ServicoNotificacao(IAcoesArquivo acoes) : INotificacaoService
{
    private JanelaNotificacao? _atual;

    public void PrintSalvo(ItemHistorico item, bool copiado)
    {

        Mostrar(copiado ? "Print salvo e copiado" : "Print salvo", $"{item.Nome}\n{item.Pasta}",
        [
            ("Abrir pasta", () => acoes.MostrarNoExplorer(item.Caminho)),
            ("Copiar", () => acoes.CopiarArquivo(item.Caminho)),
            ("Renomear", () => acoes.Renomear(item)),
        ], TimeSpan.FromSeconds(7));
    }

    public void Informar(string titulo, string texto) => Mostrar(titulo, texto, [], TimeSpan.FromSeconds(3));

    private void Mostrar(string titulo, string texto, IEnumerable<(string, Action)> botoes, TimeSpan duracao)
    {
        _atual?.Close();
        _atual = new JanelaNotificacao(titulo, texto, botoes, duracao);
        _atual.Closed += (s, _) =>
        {
            if (ReferenceEquals(s, _atual)) _atual = null;
        };
        _atual.Show();
    }
}
