using Prints.Core.Configuracao;

namespace Prints.Core.Servicos;

/// <summary>Acesso às configurações do usuário, compartilhado por todos os módulos.</summary>
public interface ISettingsService
{
    Configuracoes Atual { get; }

    /// <summary>Aplica uma alteração, normaliza e grava em disco.</summary>
    void Atualizar(Action<Configuracoes> alteracao);

    /// <summary>Troca todas as configurações (tela de configurações), normaliza e grava.</summary>
    void Substituir(Configuracoes novas);

    /// <summary>Disparado depois de cada alteração gravada.</summary>
    event EventHandler? Alterado;
}
