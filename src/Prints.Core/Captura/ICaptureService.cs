using Prints.Core.Imagem;

namespace Prints.Core.Captura;

/// <summary>Um monitor, em pixels físicos da tela virtual (pode ter coordenadas negativas).</summary>
public sealed record InfoMonitor(int Numero, string Nome, Retangulo Area, Retangulo AreaDeTrabalho, double Escala, bool Principal);

/// <summary>Uma janela de nível superior visível.</summary>
public sealed record InfoJanela(IntPtr Handle, Retangulo Area, string Titulo, string App);

/// <summary>Resultado de uma captura: a imagem e de onde ela veio.</summary>
public sealed record ResultadoCaptura(ImagemBgra Imagem, Retangulo Origem, DateTime Momento, string App = "", int Monitor = 0)
{
    /// <summary>Verdadeiro se a imagem saiu toda preta (janela protegida, DRM, vídeo acelerado).</summary>
    public bool ProvavelmenteBloqueada => Imagem.EhPraticamentePreta();
}

/// <summary>Captura de pixels da tela. Compartilhado: a gravação futura pode reaproveitar monitores e janelas.</summary>
public interface ICaptureService
{
    Retangulo TelaVirtual();
    IReadOnlyList<InfoMonitor> Monitores();
    InfoMonitor MonitorSobOMouse();

    /// <summary>Janela em primeiro plano (a raiz, sem a sombra), ou null se não houver.</summary>
    InfoJanela? JanelaAtiva();

    /// <summary>Janelas visíveis da frente para trás (para selecionar janela no overlay).</summary>
    IReadOnlyList<InfoJanela> JanelasVisiveis();

    /// <summary>Captura uma região da tela virtual, recortada aos limites dela.</summary>
    ImagemBgra CapturarRegiao(Retangulo regiao, bool incluirCursor);
}
