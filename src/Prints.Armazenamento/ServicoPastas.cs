using Prints.Core.Configuracao;
using Prints.Core.Servicos;

namespace Prints.Armazenamento;

public sealed class ServicoPastas(ISettingsService configuracoes) : IFolderService
{
    private static readonly StringComparer Comparador = StringComparer.OrdinalIgnoreCase;

    public string PastaPadrao =>
        string.IsNullOrWhiteSpace(configuracoes.Atual.PastaPadrao) ? CaminhosApp.PastaPadraoDosPrints() : configuracoes.Atual.PastaPadrao;

    public string PastaInicial()
    {
        var c = configuracoes.Atual;
        return c.LembrarUltimaPasta && !string.IsNullOrWhiteSpace(c.UltimaPasta) ? c.UltimaPasta : PastaPadrao;
    }

    public string PastaDestino(string pastaEscolhida, DateTime momento) =>
        configuracoes.Atual.SubpastaPorData ? Path.Combine(pastaEscolhida, momento.ToString("yyyy-MM-dd")) : pastaEscolhida;

    public IReadOnlyList<OpcaoPasta> Opcoes()
    {
        var c = configuracoes.Atual;
        var lista = new List<OpcaoPasta> { new(TipoOpcaoPasta.Padrao, PastaPadrao, $"Pasta padrão ({NomeCurto(PastaPadrao)})") };
        var vistos = new HashSet<string>(Comparador) { Normalizar(PastaPadrao) };

        var numero = 1;
        foreach (var f in c.Favoritas)
        {
            if (!vistos.Add(Normalizar(f.Caminho))) continue;
            lista.Add(new(TipoOpcaoPasta.Favorita, f.Caminho, f.Apelido, numero <= 9 ? numero : null));
            numero++;
        }

        foreach (var r in c.Recentes)
        {
            if (!vistos.Add(Normalizar(r))) continue;
            lista.Add(new(TipoOpcaoPasta.Recente, r, NomeCurto(r)));
        }
        return lista;
    }

    public void RegistrarUso(string pasta)
    {
        if (string.IsNullOrWhiteSpace(pasta)) return;
        configuracoes.Atualizar(c =>
        {
            c.UltimaPasta = pasta;
            c.Recentes.RemoveAll(r => Comparador.Equals(Normalizar(r), Normalizar(pasta)));
            c.Recentes.Insert(0, pasta);
            if (c.Recentes.Count > Configuracoes.MaximoRecentes) c.Recentes.RemoveRange(Configuracoes.MaximoRecentes, c.Recentes.Count - Configuracoes.MaximoRecentes);
        });
    }

    public void AdicionarFavorita(string caminho, string? apelido = null)
    {
        if (string.IsNullOrWhiteSpace(caminho)) return;
        configuracoes.Atualizar(c =>
        {
            var existente = c.Favoritas.FirstOrDefault(f => Comparador.Equals(Normalizar(f.Caminho), Normalizar(caminho)));
            if (existente is not null)
            {
                if (!string.IsNullOrWhiteSpace(apelido)) existente.Apelido = apelido.Trim();
                return;
            }
            c.Favoritas.Add(new PastaFavorita { Caminho = caminho.Trim(), Apelido = apelido?.Trim() ?? "" });
        });
    }

    public void RemoverFavorita(string caminho) =>
        configuracoes.Atualizar(c => c.Favoritas.RemoveAll(f => Comparador.Equals(Normalizar(f.Caminho), Normalizar(caminho))));

    public void MoverFavorita(string caminho, int deslocamento) => configuracoes.Atualizar(c =>
    {
        var i = c.Favoritas.FindIndex(f => Comparador.Equals(Normalizar(f.Caminho), Normalizar(caminho)));
        if (i < 0) return;
        var destino = Math.Clamp(i + deslocamento, 0, c.Favoritas.Count - 1);
        var item = c.Favoritas[i];
        c.Favoritas.RemoveAt(i);
        c.Favoritas.Insert(destino, item);
    });

    private static string Normalizar(string caminho) => caminho.Trim().TrimEnd('\\', '/');

    private static string NomeCurto(string caminho)
    {
        var limpo = Normalizar(caminho);
        var nome = Path.GetFileName(limpo);
        return string.IsNullOrEmpty(nome) ? limpo : nome;
    }
}
