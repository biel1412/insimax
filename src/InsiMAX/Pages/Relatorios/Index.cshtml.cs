using InsiMAX.Data;
using InsiMAX.Models;
using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Relatorios;

public class IndexModel : PaginaBase
{
    private readonly RelatorioService _rel;
    private readonly IDataStore _db;
    public IndexModel(RelatorioService rel, IDataStore db) { _rel = rel; _db = db; }

    [BindProperty(SupportsGet = true)] public string Tipo { get; set; } = "geral";
    [BindProperty(SupportsGet = true)] public string? Periodo { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Ate { get; set; }
    [BindProperty(SupportsGet = true)] public string? Operador { get; set; }
    [BindProperty(SupportsGet = true)] public string? Fluxo { get; set; }

    public RelatorioData R { get; set; } = new();
    public List<string> Operadores { get; set; } = new();

    public async Task OnGetAsync()
    {
        var hoje = DateTime.Today;
        var ini = new DateTime(hoje.Year, hoje.Month, 1);
        if (De is null || Ate is null)
        {
            Periodo ??= "mesant";
            (De, Ate) = Periodo switch
            {
                "mes" => (ini, hoje),
                "tri" => (ini.AddMonths(-3), ini.AddDays(-1)),
                "ano" => (new DateTime(hoje.Year, 1, 1), hoje),
                "12m" => (ini.AddMonths(-12), ini.AddDays(-1)),
                _ => (ini.AddMonths(-1), ini.AddDays(-1)),
            };
        }
        else Periodo = "custom";
        if (Ate < De) (De, Ate) = (Ate, De);

        var nome = User.FindFirst("nome")?.Value ?? UsuarioAtual;
        R = await _rel.MontarAsync(Tipo, De!.Value, Ate!.Value, Operador, Fluxo, nome);
        Tipo = R.Tipo;
        Operadores = (await _db.ListarChamadosAsync(hoje.AddYears(-1), null)).Select(c => c.Operador)
            .Where(o => o.Length > 0).Distinct().Order().ToList();
    }

    public async Task<IActionResult> OnPostRegistrarAsync(string formato, string tipo, string periodo, string filtros)
    {
        await Auditar(Auditoria.Acoes.Relatorio, "Relatório", $"{formato} · {tipo}", $"Período {periodo} · {filtros}");
        return new JsonResult(new { ok = true });
    }
}
