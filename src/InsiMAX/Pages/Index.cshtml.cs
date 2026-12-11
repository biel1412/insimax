using InsiMAX.Data;
using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages;

public class IndexModel : PaginaBase
{
    private readonly DashboardService _dash;
    private readonly IDataStore _db;
    public IndexModel(DashboardService dash, IDataStore db) { _dash = dash; _db = db; }

    [BindProperty(SupportsGet = true)] public DateTime? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Ate { get; set; }
    [BindProperty(SupportsGet = true)] public string? Operador { get; set; }
    [BindProperty(SupportsGet = true)] public string? Fluxo { get; set; }
    [BindProperty(SupportsGet = true)] public string? Periodo { get; set; }

    public DashboardData D { get; set; } = new();
    public List<string> Operadores { get; set; } = new();
    public bool SemDados { get; set; }

    public async Task OnGetAsync()
    {
        var hoje = DateTime.Today;
        if (De is null || Ate is null)
        {
            (De, Ate) = (Periodo ?? "ano") switch
            {
                "mes" => (new DateTime(hoje.Year, hoje.Month, 1), hoje),
                "mesant" => (new DateTime(hoje.Year, hoje.Month, 1).AddMonths(-1), new DateTime(hoje.Year, hoje.Month, 1).AddDays(-1)),
                "tri" => (new DateTime(hoje.Year, hoje.Month, 1).AddMonths(-2), hoje),
                "12m" => (new DateTime(hoje.Year, hoje.Month, 1).AddMonths(-11), hoje),
                _ => (new DateTime(hoje.Year, 1, 1), hoje)
            };
            Periodo ??= "ano";
        }
        else Periodo = "custom";
        if (Ate < De) (De, Ate) = (Ate, De);

        D = await _dash.MontarAsync(De!.Value, Ate!.Value, Operador, Fluxo);
        Operadores = (await _db.ListarChamadosAsync(hoje.AddYears(-1), null)).Select(c => c.Operador)
            .Where(o => o.Length > 0).Distinct().Order().ToList();
        SemDados = D.Chamados == 0 && D.Desvios == 0;
    }
}
