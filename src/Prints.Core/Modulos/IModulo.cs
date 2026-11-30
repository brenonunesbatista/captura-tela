using Microsoft.Extensions.DependencyInjection;

namespace Prints.Core.Modulos;

/// <summary>
/// Uma funcionalidade independente do app (captura de imagem, futuramente gravação de tela etc.).
/// O app registra cada módulo na inicialização; a janela principal, a bandeja e a tela de atalhos
/// são montadas a partir dos módulos registrados. Um módulo não depende de outro módulo, só dos
/// serviços compartilhados do Core e do Armazenamento.
/// </summary>
public interface IModulo
{
    /// <summary>Identificador estável, usado em configurações (ex.: "captura").</summary>
    string Id { get; }

    string Nome { get; }

    /// <summary>Ordem de exibição; menor aparece primeiro.</summary>
    int Ordem { get; }

    /// <summary>Registra os serviços próprios do módulo antes de o contêiner ser criado.</summary>
    void RegistrarServicos(IServiceCollection servicos);

    /// <summary>Chamado uma vez, depois que o contêiner foi criado.</summary>
    void Inicializar(IServiceProvider servicos);

    /// <summary>Ações do módulo. Só é lido depois de <see cref="Inicializar"/>.</summary>
    IReadOnlyList<AcaoModulo> Acoes { get; }

    /// <summary>Página de configurações própria do módulo (um elemento WPF) ou null.</summary>
    object? CriarPaginaConfiguracoes() => null;
}
