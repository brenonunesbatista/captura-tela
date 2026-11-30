using Microsoft.Extensions.DependencyInjection;
using Prints.Core.Atalhos;
using Prints.Core.Captura;
using Prints.Core.Modulos;
using Prints.Core.Servicos;

namespace Prints.Captura;

/// <summary>Módulo de captura de imagem: área, janela, tela inteira, com atraso e repetir a última área.</summary>
public sealed class ModuloCaptura : IModulo
{
    public const string AcaoArea = "captura.area";
    public const string AcaoJanela = "captura.janela";
    public const string AcaoTela = "captura.tela";
    public const string AcaoAtraso = "captura.atraso";
    public const string AcaoRepetir = "captura.repetir";

    private IReadOnlyList<AcaoModulo> _acoes = [];

    public string Id => "captura";
    public string Nome => "Captura";
    public int Ordem => 10;
    public IReadOnlyList<AcaoModulo> Acoes => _acoes;

    public void RegistrarServicos(IServiceCollection servicos)
    {
        servicos.AddSingleton<ICaptureService, ServicoCapturaGdi>();
        servicos.AddSingleton<FluxoCaptura>();
    }

    public void Inicializar(IServiceProvider servicos)
    {
        var mensagens = servicos.GetRequiredService<IMensagens>();
        var fluxo = servicos.GetRequiredService<FluxoCaptura>();
        // Área, atraso e repetir chegam na fase C, junto com o overlay de seleção.
        Task EmBreve(string oque)
        {
            mensagens.Informar("Prints", $"\"{oque}\" ainda está em construção.");
            return Task.CompletedTask;
        }

        static Atalho Ctrl_Shift(string tecla) => new(Modificadores.Ctrl | Modificadores.Shift, tecla);

        _acoes =
        [
            new AcaoModulo { Id = AcaoArea, Texto = "Capturar área", Descricao = "Selecione com o mouse a parte da tela que quer capturar.",
                Glifo = "", AtalhoPadrao = Ctrl_Shift("D1"), Executar = () => EmBreve("Capturar área") },
            new AcaoModulo { Id = AcaoJanela, Texto = "Capturar janela", Descricao = "Captura a janela ativa.",
                Glifo = "", AtalhoPadrao = Ctrl_Shift("D2"), Executar = fluxo.JanelaAtivaAsync },
            new AcaoModulo { Id = AcaoTela, Texto = "Tela inteira", Descricao = "Captura o monitor onde está o mouse.",
                Glifo = "", AtalhoPadrao = Ctrl_Shift("D3"), Executar = fluxo.TelaInteiraAsync },
            new AcaoModulo { Id = AcaoAtraso, Texto = "Capturar com atraso", Descricao = "Espera alguns segundos antes de capturar, para pegar menus e dicas que somem.",
                Glifo = "", Executar = () => EmBreve("Capturar com atraso") },
            new AcaoModulo { Id = AcaoRepetir, Texto = "Repetir a última área", Descricao = "Captura de novo a mesma área da última vez.",
                Glifo = "", AtalhoPadrao = Ctrl_Shift("D4"), MostrarNaJanela = false, Executar = () => EmBreve("Repetir a última área") },
        ];
    }
}
