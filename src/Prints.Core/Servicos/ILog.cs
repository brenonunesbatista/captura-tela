namespace Prints.Core.Servicos;

/// <summary>
/// Log local simples. Nunca registre conteúdo de imagens, textos digitados pelo usuário
/// nem outros dados pessoais: só eventos e erros técnicos.
/// </summary>
public interface ILog
{
    void Info(string mensagem);
    void Aviso(string mensagem);
    void Erro(string mensagem, Exception? excecao = null);
}
