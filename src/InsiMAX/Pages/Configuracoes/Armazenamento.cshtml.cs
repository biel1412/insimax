using InsiMAX.Data;
using InsiMAX.Models;

namespace InsiMAX.Pages.Configuracoes;

public class ArmazenamentoModel : PaginaBase
{
    private readonly IDataStore _db;
    public ArmazenamentoModel(IDataStore db) => _db = db;

    public InfoArmazenamento Info { get; set; } = new();
    public long Limite { get; set; }
    public double Pct => Limite == 0 ? 0 : Math.Min(1, (double)Info.BytesTotal / Limite);
    public long BytesDados => Info.Tabelas.Sum(t => t.Bytes);
    public double CrescimentoMes { get; set; }      // bytes por mês
    public double? MesesRestantes { get; set; }
    public double ChamadosMes, DesviosMes, EventosMes;
    public string? Erro { get; set; }

    public async Task OnGetAsync()
    {
        var mb = long.TryParse(Environment.GetEnvironmentVariable("STORAGE_LIMIT_MB"), out var v) && v > 0 ? v : 1024;
        Limite = mb * 1024 * 1024;
        try { Info = await _db.ObterArmazenamentoAsync(); }
        catch (Exception ex) { Erro = ex.Message; return; }

        double PorRegistro(string tabela)
        {
            var t = Info.Tabelas.FirstOrDefault(x => x.Nome == tabela);
            return t is null || t.Registros == 0 ? (tabela == "auditoria" ? 400 : 1200) : (double)t.Bytes / t.Registros;
        }

        ChamadosMes = (await _db.ListarChamadosAsync(DateTime.Today.AddDays(-90), null)).Count / 3.0;
        DesviosMes = (await _db.ListarDesviosAsync(DateTime.Today.AddDays(-90), null)).Count / 3.0;
        EventosMes = (await _db.ConsultarAuditoriaAsync(new FiltroAuditoria { De = DateTime.Today.AddDays(-30) }, 0, 0)).Total;
        CrescimentoMes = ChamadosMes * PorRegistro("chamados") + DesviosMes * PorRegistro("desvios") + EventosMes * PorRegistro("auditoria");
        if (CrescimentoMes > 0) MesesRestantes = Math.Max(0, (Limite - Info.BytesTotal) / CrescimentoMes);
    }

    public static string Tam(double bytes) => bytes switch
    {
        >= 1024L * 1024 * 1024 => (bytes / 1024 / 1024 / 1024).ToString("0.00") + " GB",
        >= 1024 * 1024 => (bytes / 1024 / 1024).ToString("0.0") + " MB",
        >= 1024 => (bytes / 1024).ToString("0") + " KB",
        _ => bytes.ToString("0") + " B"
    };
}
