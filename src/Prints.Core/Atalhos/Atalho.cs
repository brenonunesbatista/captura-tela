namespace Prints.Core.Atalhos;

/// <summary>Teclas modificadoras de um atalho global.</summary>
[Flags]
public enum Modificadores
{
    Nenhum = 0,
    Ctrl = 1,
    Alt = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>
/// Atalho de teclado, como "Ctrl+Shift+1". A tecla usa o nome do enum <c>Key</c> do WPF
/// (ex.: "A", "D1", "F5", "PrintScreen"), para que a camada de interface converta sem tabela própria.
/// </summary>
public readonly record struct Atalho(Modificadores Modificadores, string Tecla)
{
    private static readonly string[] TeclasSemModificadorPermitidas =
        ["PrintScreen", "Snapshot", "F13", "F14", "F15", "F16", "F17", "F18", "F19", "F20", "F21", "F22", "F23", "F24"];

    /// <summary>Um atalho global sem modificador só é aceito para teclas que não atrapalham a digitação.</summary>
    public bool EhValido =>
        !string.IsNullOrWhiteSpace(Tecla)
        && (Modificadores != Modificadores.Nenhum
            || TeclasSemModificadorPermitidas.Contains(Tecla, StringComparer.OrdinalIgnoreCase));

    public override string ToString()
    {
        var partes = new List<string>(5);
        if (Modificadores.HasFlag(Modificadores.Ctrl)) partes.Add("Ctrl");
        if (Modificadores.HasFlag(Modificadores.Alt)) partes.Add("Alt");
        if (Modificadores.HasFlag(Modificadores.Shift)) partes.Add("Shift");
        if (Modificadores.HasFlag(Modificadores.Win)) partes.Add("Win");
        partes.Add(Tecla);
        return string.Join('+', partes);
    }

    /// <summary>Texto amigável para a interface (mostra "1" em vez de "D1").</summary>
    public string ParaExibicao()
    {
        var tecla = Tecla.Length == 2 && Tecla[0] == 'D' && char.IsDigit(Tecla[1]) ? Tecla[1..] : Tecla;
        if (tecla is "Snapshot" or "PrintScreen") tecla = "PrtSc";
        return (this with { Tecla = tecla }).ToString();
    }

    /// <summary>Lê um atalho no formato "Ctrl+Shift+A". Retorna falso para texto vazio ou inválido.</summary>
    public static bool TentarLer(string? texto, out Atalho atalho)
    {
        atalho = default;
        if (string.IsNullOrWhiteSpace(texto)) return false;

        var partes = texto.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length == 0) return false;

        var mods = Modificadores.Nenhum;
        foreach (var parte in partes[..^1])
        {
            var mod = parte.ToLowerInvariant() switch
            {
                "ctrl" or "control" => Modificadores.Ctrl,
                "alt" => Modificadores.Alt,
                "shift" => Modificadores.Shift,
                "win" or "windows" => Modificadores.Win,
                _ => (Modificadores?)null,
            };
            if (mod is null || mods.HasFlag(mod.Value)) return false;
            mods |= mod.Value;
        }

        var tecla = partes[^1];
        if (tecla.Length == 1 && char.IsDigit(tecla[0])) tecla = "D" + tecla;
        else if (tecla.Length == 1) tecla = tecla.ToUpperInvariant();

        var candidato = new Atalho(mods, tecla);
        if (!candidato.EhValido) return false;
        atalho = candidato;
        return true;
    }
}
