using InsiMAX.Data;
using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Configuracoes;

public class ExclusaoModel : PaginaBase
{
    private readonly IDataStore _db;
    public ExclusaoModel(IDataStore db) => _db = db;

    [BindProperty(SupportsGet = true)] public string Tipo { get; set; } = "chamados";   // chamados | desvios | ambos
    [BindProperty(SupportsGet = true)] public string Modo { get; set; } = "antes";      // antes | periodo | tudo
    [BindProperty(SupportsGet = true)] public DateTime? Antes { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Ate { get; set; }
    [BindProperty] public string? Confirmacao { get; set; }

    public bool Previa { get; set; }
    public int QtdChamados, QtdDesvios, TotalChamados, TotalDesvios;
    public DateTime? PrimeiroChamado, PrimeiroDesvio;
    public string Descricao { get; set; } = "";

    public (DateTime? de, DateTime? ate) Intervalo() => Modo switch
    {
        "tudo" => (null, null),
        "periodo" => (De, Ate),
        _ => (null, Antes?.AddDays(-1))
    };

    private bool Valido(out string erro)
    {
        erro = "";
        if (Modo == "antes" && Antes is null) erro = "Informe a data de corte.";
        else if (Modo == "periodo" && (De is null || Ate is null)) erro = "Informe o início e o fim do período.";
        else if (Modo == "periodo" && De > Ate) erro = "A data inicial é maior que a final.";
        return erro.Length == 0;
    }

    private async Task Contar()
    {
        var (de, ate) = Intervalo();
        var ch = await _db.ListarChamadosAsync();
        var dv = await _db.ListarDesviosAsync();
        TotalChamados = ch.Count; TotalDesvios = dv.Count;
        PrimeiroChamado = ch.Count == 0 ? null : ch.Min(c => c.Data);
        PrimeiroDesvio = dv.Count == 0 ? null : dv.Min(d => d.DataInspecao);
        bool Em(DateTime d) => (de is null || d >= de) && (ate is null || d <= ate);
        QtdChamados = Tipo is "chamados" or "ambos" ? ch.Count(c => Em(c.Data)) : 0;
        QtdDesvios = Tipo is "desvios" or "ambos" ? dv.Count(d => Em(d.DataInspecao)) : 0;
        Descricao = Modo switch
        {
            "tudo" => "todos os registros",
            "periodo" => $"de {De:dd/MM/yyyy} a {Ate:dd/MM/yyyy}",
            _ => $"anteriores a {Antes:dd/MM/yyyy}"
        };
    }

    public async Task OnGetAsync(bool previa = false)
    {
        Antes ??= new DateTime(DateTime.Today.Year, 1, 1);
        if (previa)
        {
            if (!Valido(out var erro)) { Avisar(erro, true); }
            else Previa = true;
        }
        await Contar();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!Valido(out var erro)) { Avisar(erro, true); return RedirectToPage(); }
        if (!string.Equals(Confirmacao?.Trim(), "APAGAR", StringComparison.Ordinal))
        {
            Avisar("Digite APAGAR (em maiúsculas) para confirmar.", true);
            return RedirectToPage(new { Tipo, Modo, Antes = Antes?.ToString("yyyy-MM-dd"), De = De?.ToString("yyyy-MM-dd"), Ate = Ate?.ToString("yyyy-MM-dd"), previa = true });
        }
        var (de, ate) = Intervalo();
        var nc = Tipo is "chamados" or "ambos" ? await _db.ExcluirChamadosPeriodoAsync(de, ate) : 0;
        var nd = Tipo is "desvios" or "ambos" ? await _db.ExcluirDesviosPeriodoAsync(de, ate) : 0;
        await Auditar(Auditoria.Acoes.ExclusaoMassa, Tipo == "ambos" ? "Chamado/Desvio" : Tipo == "desvios" ? "Desvio" : "Chamado",
            $"{nc} chamados, {nd} desvios", Modo switch { "tudo" => "Todos os registros", "periodo" => $"Período {De:dd/MM/yyyy} a {Ate:dd/MM/yyyy}", _ => $"Anteriores a {Antes:dd/MM/yyyy}" });
        Console.WriteLine($"[InsiMAX] {UsuarioAtual} apagou {nc} chamados e {nd} desvios ({Modo} {de:yyyy-MM-dd}..{ate:yyyy-MM-dd})");
        Avisar($"Apagados {Formatos.Numero(nc)} chamados e {Formatos.Numero(nd)} desvios.");
        return RedirectToPage();
    }
}
