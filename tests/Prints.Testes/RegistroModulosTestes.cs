using Microsoft.Extensions.DependencyInjection;
using Prints.Core.Atalhos;
using Prints.Core.Modulos;

namespace Prints.Testes;

public class RegistroModulosTestes
{
    private sealed class ModuloFalso(string id, int ordem, params AcaoModulo[] acoes) : IModulo
    {
        public string Id => id;
        public string Nome => id;
        public int Ordem => ordem;
        public IReadOnlyList<AcaoModulo> Acoes => acoes;
        public void RegistrarServicos(IServiceCollection servicos) { }
        public void Inicializar(IServiceProvider servicos) { }
    }

    private static AcaoModulo Acao(string id, string? atalho = null) => new()
    {
        Id = id,
        Texto = id,
        AtalhoPadrao = atalho is null ? null : Atalho.TentarLer(atalho, out var a) ? a : throw new ArgumentException(atalho),
        Executar = () => Task.CompletedTask,
    };

    [Fact]
    public void Ordena_modulos_e_lista_acoes_na_ordem()
    {
        var registro = new RegistroModulos();
        registro.Adicionar(new ModuloFalso("gravacao", 20, Acao("gravacao.iniciar")));
        registro.Adicionar(new ModuloFalso("captura", 10, Acao("captura.area"), Acao("captura.janela")));

        Assert.Equal(["captura", "gravacao"], registro.Modulos.Select(m => m.Id));
        Assert.Equal(["captura.area", "captura.janela", "gravacao.iniciar"], registro.TodasAsAcoes().Select(a => a.Id));
    }

    [Fact]
    public void Rejeita_modulo_com_id_repetido()
    {
        var registro = new RegistroModulos();
        registro.Adicionar(new ModuloFalso("captura", 1));
        Assert.Throws<InvalidOperationException>(() => registro.Adicionar(new ModuloFalso("CAPTURA", 2)));
    }

    [Fact]
    public void Rejeita_acao_com_id_repetido_entre_modulos()
    {
        var registro = new RegistroModulos();
        registro.Adicionar(new ModuloFalso("a", 1, Acao("x")));
        registro.Adicionar(new ModuloFalso("b", 2, Acao("x")));
        Assert.Throws<InvalidOperationException>(() => registro.TodasAsAcoes());
    }

    [Fact]
    public void Atalho_personalizado_substitui_padrao_e_vazio_desliga()
    {
        var registro = new RegistroModulos();
        registro.Adicionar(new ModuloFalso("captura", 1,
            Acao("captura.area", "Ctrl+Shift+1"),
            Acao("captura.janela", "Ctrl+Shift+2"),
            Acao("captura.tela", "Ctrl+Shift+3")));

        var efetivos = registro.ResolverAtalhos(new Dictionary<string, string>
        {
            ["captura.area"] = "PrintScreen",
            ["captura.janela"] = "",
        });

        Assert.Equal("PrintScreen", efetivos["captura.area"].ToString());
        Assert.False(efetivos.ContainsKey("captura.janela"));
        Assert.Equal("Ctrl+Shift+D3", efetivos["captura.tela"].ToString());
    }

    [Fact]
    public void Detecta_conflito_interno_de_atalhos()
    {
        Atalho.TentarLer("Ctrl+Shift+1", out var a);
        Atalho.TentarLer("Ctrl+Shift+2", out var b);
        var conflitos = RegistroModulos.Conflitos(new Dictionary<string, Atalho> { ["x"] = a, ["y"] = a, ["z"] = b });
        var unico = Assert.Single(conflitos);
        Assert.Equal(("x", "y"), (unico.AcaoA, unico.AcaoB));
    }
}
