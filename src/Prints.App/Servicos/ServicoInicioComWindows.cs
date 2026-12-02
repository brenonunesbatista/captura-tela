using Microsoft.Win32;
using Prints.Core.Servicos;

namespace Prints.App.Servicos;

/// <summary>
/// "Iniciar com o Windows": valor na chave Run do usuário atual (HKCU), sem administrador.
/// É o único uso do registro pelo app.
/// </summary>
public sealed class ServicoInicioComWindows(ILog log)
{
    private const string Chave = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string NomeValor = "Prints";
    public const string ArgumentoBandeja = "--bandeja";

    public void Aplicar(bool ligado)
    {
        try
        {
            using var run = Registry.CurrentUser.CreateSubKey(Chave, writable: true);
            if (ligado && Environment.ProcessPath is { } exe)
                run.SetValue(NomeValor, $"\"{exe}\" {ArgumentoBandeja}");
            else if (run.GetValue(NomeValor) is not null)
                run.DeleteValue(NomeValor, throwOnMissingValue: false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            log.Erro("Não foi possível alterar a opção de iniciar com o Windows.", ex);
            throw new InvalidOperationException("Não foi possível alterar a opção \"Iniciar com o Windows\". Alguma política do computador pode estar bloqueando.", ex);
        }
    }
}
