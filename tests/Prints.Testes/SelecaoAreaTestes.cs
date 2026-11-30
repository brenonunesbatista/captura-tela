using Prints.Core.Captura;
using Prints.Core.Configuracao;
using Prints.Core.Imagem;

namespace Prints.Testes;

public class SelecaoAreaTestes
{
    // Dois monitores: um à esquerda do principal, com coordenadas negativas.
    private static readonly Retangulo Virtual = new(-1920, 0, 1920 + 2560, 1440);

    [Fact]
    public void Arrasto_em_qualquer_direcao_inclui_o_pixel_final()
    {
        Assert.Equal(new Retangulo(10, 20, 91, 31), SelecaoArea.DoArrasto(100, 50, 10, 20, false, Virtual));
        Assert.Equal(new Retangulo(10, 20, 91, 31), SelecaoArea.DoArrasto(10, 20, 100, 50, false, Virtual));
    }

    [Fact]
    public void Arrasto_atravessando_monitores_com_coordenadas_negativas()
    {
        var r = SelecaoArea.DoArrasto(-100, 100, 199, 299, false, Virtual);
        Assert.Equal(new Retangulo(-100, 100, 300, 200), r);
    }

    [Fact]
    public void Shift_faz_quadrado_a_partir_do_inicio()
    {
        Assert.Equal(new Retangulo(0, 0, 101, 101), SelecaoArea.DoArrasto(0, 0, 100, 30, true, Virtual));
        Assert.Equal(new Retangulo(-50, 50, 51, 51), SelecaoArea.DoArrasto(0, 100, -20, 50, true, Virtual));
    }

    [Fact]
    public void Selecao_fica_dentro_da_tela_virtual()
    {
        var r = SelecaoArea.DoArrasto(-1910, 10, -5000, -5000, false, Virtual);
        Assert.Equal(new Retangulo(-1920, 0, 11, 11), r);
    }

    [Fact]
    public void Clique_sem_arrastar()
    {
        Assert.True(SelecaoArea.EhClique(10, 10, 12, 13));
        Assert.False(SelecaoArea.EhClique(10, 10, 10, 30));
    }

    [Fact]
    public void Janela_sob_o_mouse_e_a_mais_a_frente()
    {
        var frente = new InfoJanela(1, new Retangulo(100, 100, 200, 200), "Menu", "app");
        var tras = new InfoJanela(2, new Retangulo(0, 0, 1000, 800), "Navegador", "chrome");
        Assert.Equal("Menu", SelecaoArea.JanelaSob(150, 150, [frente, tras])?.Titulo);
        Assert.Equal("Navegador", SelecaoArea.JanelaSob(50, 50, [frente, tras])?.Titulo);
        Assert.Null(SelecaoArea.JanelaSob(5000, 50, [frente, tras]));
    }

    [Fact]
    public void Monitor_da_area_pelo_centro()
    {
        var monitores = new List<InfoMonitor>
        {
            new(2, "D2", new Retangulo(-1920, 0, 1920, 1080), new Retangulo(-1920, 0, 1920, 1040), 1.0, false),
            new(1, "D1", new Retangulo(0, 0, 2560, 1440), new Retangulo(0, 0, 2560, 1400), 1.5, true),
        };
        Assert.Equal(2, SelecaoArea.MonitorDe(new Retangulo(-500, 10, 600, 100), monitores)?.Numero);
        Assert.Equal(1, SelecaoArea.MonitorDe(new Retangulo(-100, 10, 600, 100), monitores)?.Numero);
    }

    [Fact]
    public void Ultima_area_invalida_e_descartada_ao_normalizar()
    {
        var c = new Configuracoes { UltimaArea = new AreaSalva { X = 1, Y = 1, Largura = 0, Altura = 10 } };
        c.Normalizar();
        Assert.Null(c.UltimaArea);
    }
}
