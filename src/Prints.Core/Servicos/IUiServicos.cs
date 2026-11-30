using Prints.Core.Atalhos;

namespace Prints.Core.Servicos;

/// <summary>Ícone na área de notificação (bandeja) do Windows.</summary>
public interface ITrayService
{
    /// <summary>Recria o menu a partir dos módulos registrados (ex.: depois de mudar atalhos).</summary>
    void AtualizarMenu();
}

/// <summary>Atalhos globais do Windows (RegisterHotKey).</summary>
public interface IHotkeyService
{
    /// <summary>
    /// Registra os atalhos efetivos de todas as ações. Devolve as ações cujo atalho não pôde ser
    /// registrado porque outro programa já usa a combinação.
    /// </summary>
    IReadOnlyList<(string AcaoId, Atalho Atalho)> RegistrarTodos();

    void RemoverTodos();
}

/// <summary>Mensagens ao usuário, em português, sem jargão.</summary>
public interface IMensagens
{
    void Informar(string titulo, string texto);
    void Erro(string titulo, string texto);
    bool Confirmar(string titulo, string texto);
}
