using Prints.Core.Atalhos;

namespace Prints.Testes;

public class AtalhoTestes
{
    [Theory]
    [InlineData("Ctrl+Shift+1", Modificadores.Ctrl | Modificadores.Shift, "D1")]
    [InlineData("shift + ctrl + a", Modificadores.Ctrl | Modificadores.Shift, "A")]
    [InlineData("Win+Alt+F5", Modificadores.Alt | Modificadores.Win, "F5")]
    [InlineData("PrintScreen", Modificadores.Nenhum, "PrintScreen")]
    public void Le_e_normaliza(string texto, Modificadores mods, string tecla)
    {
        Assert.True(Atalho.TentarLer(texto, out var atalho));
        Assert.Equal(mods, atalho.Modificadores);
        Assert.Equal(tecla, atalho.Tecla);
    }

    [Fact]
    public void ToString_usa_ordem_canonica_e_volta_igual()
    {
        Assert.True(Atalho.TentarLer("Win+Shift+Alt+Ctrl+Q", out var atalho));
        Assert.Equal("Ctrl+Alt+Shift+Win+Q", atalho.ToString());
        Assert.True(Atalho.TentarLer(atalho.ToString(), out var relido));
        Assert.Equal(atalho, relido);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("A")]              // sem modificador atrapalha a digitação
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Ctrl+A")]    // modificador repetido
    [InlineData("Hiper+A")]        // modificador desconhecido
    public void Rejeita_invalidos(string? texto)
    {
        Assert.False(Atalho.TentarLer(texto, out _));
    }

    [Fact]
    public void Exibicao_amigavel()
    {
        Assert.Equal("Ctrl+Shift+1", new Atalho(Modificadores.Ctrl | Modificadores.Shift, "D1").ParaExibicao());
        Assert.Equal("Shift+PrtSc", new Atalho(Modificadores.Shift, "Snapshot").ParaExibicao());
    }
}
