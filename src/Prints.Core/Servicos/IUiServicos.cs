using Prints.Core.Atalhos;

namespace Prints.Core.Servicos;

/// <summary>Ícone na área de notificação (bandeja) do Windows.</summary>
public interface ITrayService
{
    /// <summary>Recria o menu a partir dos módulos registrados (ex.: depois de mudar atalhos).</summary>
    void AtualizarMenu();

    /// <summary>Aviso discreto perto do relógio, sem roubar o foco.</summary>
    void Notificar(string titulo, string texto);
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

    /// <summary>Suspende os atalhos (ex.: enquanto a pessoa grava um atalho novo nas configurações).</summary>
    bool Suspenso { get; set; }
}

/// <summary>Mensagens ao usuário, em português, sem jargão.</summary>
public interface IMensagens
{
    void Informar(string titulo, string texto);
    void Erro(string titulo, string texto);
    bool Confirmar(string titulo, string texto);
}

/// <summary>Aplica o tema atual (claro/escuro) numa janela criada por um módulo.</summary>
public interface IAparencia
{
    /// <param name="janela">Uma <c>System.Windows.Window</c>.</param>
    void AplicarNaJanela(object janela);
}
