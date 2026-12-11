using System.Globalization;
using System.Security.Cryptography;

namespace InsiMAX.Services;

public static class Formatos
{
    public static readonly CultureInfo PtBr = new("pt-BR");

    /// <summary>Normaliza CPF/CNPJ: se tiver 11 ou 14 dígitos aplica a máscara, senão devolve o texto limpo.</summary>
    public static string Documento(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var t = s.Trim();
        var d = new string(t.Where(char.IsDigit).ToArray());
        return d.Length switch
        {
            11 => $"{d[..3]}.{d[3..6]}.{d[6..9]}-{d[9..]}",
            14 => $"{d[..2]}.{d[2..5]}.{d[5..8]}/{d[8..12]}-{d[12..]}",
            _ => t
        };
    }

    /// <summary>Normaliza COOP_PA: "305401" → "3054_01".</summary>
    public static string Coop(string? s)
    {
        var t = (s ?? "").Trim().Replace('-', '_').Replace(' ', '_');
        if (!t.Contains('_') && t.All(char.IsDigit) && t.Length is 5 or 6) t = t[..^2] + "_" + t[^2..];
        return t;
    }

    public static bool EhCnpj(string? doc) => (doc ?? "").Count(char.IsDigit) == 14;

    public static string Numero(double v) => v.ToString("N0", PtBr);
    public static string Pct(double v) => (v * 100).ToString("0.0", PtBr) + "%";

    /// <summary>Nome legível a partir do login (ex.: "andrieli.bock" → "Andrieli Bock").</summary>
    public static string Nome(string? login)
    {
        if (string.IsNullOrWhiteSpace(login)) return "—";
        return string.Join(' ', login.Split('.', ' ', '_').Where(p => p.Length > 0)
            .Select(p => char.ToUpper(p[0], PtBr) + p[1..]));
    }

    public static string Iniciais(string? login)
    {
        var limpo = new string((login ?? "").Select(ch => char.IsLetter(ch) ? ch : ' ').ToArray());
        var partes = limpo.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(p => p != "act").ToArray();
        return partes.Length switch
        {
            0 => "?",
            1 => partes[0][..1].ToUpperInvariant(),
            _ => (partes[0][..1] + partes[^1][..1]).ToUpperInvariant()
        };
    }

    public static int DiasUteis(DateTime de, DateTime ate)
    {
        var n = 0;
        for (var d = de.Date; d <= ate.Date; d = d.AddDays(1))
            if (d.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday) n++;
        return Math.Max(n, 1);
    }
}

public static class Senha
{
    private const int Iteracoes = 120_000;

    public static string Hash(string senha)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(senha, salt, Iteracoes, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2${Iteracoes}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verificar(string senha, string armazenado)
    {
        var p = armazenado.Split('$');
        if (p.Length != 4 || p[0] != "pbkdf2") return false;
        var it = int.Parse(p[1], CultureInfo.InvariantCulture);
        var salt = Convert.FromBase64String(p[2]);
        var esperado = Convert.FromBase64String(p[3]);
        var hash = Rfc2898DeriveBytes.Pbkdf2(senha, salt, it, HashAlgorithmName.SHA256, esperado.Length);
        return CryptographicOperations.FixedTimeEquals(hash, esperado);
    }
}
