using InsiMAX.Data;
using InsiMAX.Models;
using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Configuracoes;

public class AuditoriaModel : PaginaBase
{
    private readonly IDataStore _db;
    public AuditoriaModel(IDataStore db) => _db = db;

    public const int PorPagina = 50;
    public FiltroAuditoria F { get; set; } = new();
    public List<AuditoriaEvento> Itens { get; set; } = new();
    public int Total, Pagina = 1, Paginas = 1;
    public int Hoje, UsuariosHoje, Exclusoes30, LoginsRecusados7;
    public List<string> Usuarios { get; set; } = new();
    public List<string> Acoes { get; set; } = new();

    public Dictionary<string, string?> Rota() => new()
    {
        ["De"] = F.De?.ToString("yyyy-MM-dd"), ["Ate"] = F.Ate?.ToString("yyyy-MM-dd"),
        ["Usuario"] = F.Usuario, ["Acao"] = F.Acao, ["Busca"] = F.Busca
    };

    public async Task OnGetAsync([FromQuery] FiltroAuditoria f, int pagina = 1)
    {
        f.De ??= DateTime.Today.AddDays(-30);
        f.Ate ??= DateTime.Today;
        F = f;
        var (_, total) = await _db.ConsultarAuditoriaAsync(f, 0, 0);
        Total = total;
        Paginas = Math.Max(1, (int)Math.Ceiling(Total / (double)PorPagina));
        Pagina = Math.Clamp(pagina, 1, Paginas);
        Itens = (await _db.ConsultarAuditoriaAsync(f, (Pagina - 1) * PorPagina, PorPagina)).Itens;

        var hoje = (await _db.ConsultarAuditoriaAsync(new FiltroAuditoria { De = DateTime.Today, Ate = DateTime.Today }, 0, 5000)).Itens;
        Hoje = hoje.Count;
        UsuariosHoje = hoje.Select(e => e.Usuario).Where(u => u.Length > 0).Distinct().Count();
        foreach (var a in new[] { Auditoria.Acoes.ChamadoExcluido, Auditoria.Acoes.DesvioExcluido, Auditoria.Acoes.ExclusaoMassa })
            Exclusoes30 += (await _db.ConsultarAuditoriaAsync(new FiltroAuditoria { De = DateTime.Today.AddDays(-30), Acao = a }, 0, 0)).Total;
        LoginsRecusados7 = (await _db.ConsultarAuditoriaAsync(new FiltroAuditoria { De = DateTime.Today.AddDays(-7), Acao = Auditoria.Acoes.LoginFalhou }, 0, 0)).Total;
        (Usuarios, Acoes) = await _db.OpcoesAuditoriaAsync();
    }

    public async Task<IActionResult> OnGetExportarAsync([FromQuery] FiltroAuditoria f)
    {
        f.De ??= DateTime.Today.AddDays(-30);
        f.Ate ??= DateTime.Today;
        var (itens, _) = await _db.ConsultarAuditoriaAsync(f, 0, 100_000);
        await Auditar(Auditoria.Acoes.Exportacao, "Auditoria", $"{itens.Count} eventos", $"Período {f.De:dd/MM/yyyy} a {f.Ate:dd/MM/yyyy}");
        var x = new XlsxWriter();
        var a = x.NovaAba("Auditoria");
        a.Largura(1, 20).Largura(2, 20).Largura(3, 22).Largura(4, 14).Largura(5, 24).Largura(6, 70).Largura(7, 16);
        a.Altura(1, 22);
        a.Tabela(1, 1, new[] { "Data/hora", "Usuário", "Ação", "Área", "Referência", "Detalhe", "IP" },
            itens.Select(e => new object?[] { e.Quando.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"), e.Usuario, e.Acao, e.Entidade, e.Referencia, e.Detalhe, e.Ip }),
            filtro: true, quebra: new HashSet<int> { 5 });
        a.CongelarLinhas = 1;
        return File(x.Gerar(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"InsiMAX_Auditoria_{f.De:yyyyMMdd}-{f.Ate:yyyyMMdd}.xlsx");
    }

    public static string Classe(string acao) => acao switch
    {
        _ when acao.Contains("excluído") || acao.Contains("Exclusão") => "ev-del",
        _ when acao.Contains("recusado") => "ev-warn",
        _ when acao.Contains("criado") || acao.Contains("importados") => "ev-new",
        _ when acao.Contains("editado") || acao.Contains("alterad") => "ev-edit",
        _ when acao.StartsWith("Exporta") => "ev-exp",
        _ => "ev-sys"
    };
}
