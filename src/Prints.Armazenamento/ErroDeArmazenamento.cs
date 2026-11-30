namespace Prints.Armazenamento;

/// <summary>Falha de disco com mensagem pronta para mostrar ao usuário, em português.</summary>
public sealed class ErroDeArmazenamento(string mensagemParaUsuario, Exception? interna = null)
    : Exception(mensagemParaUsuario, interna);
