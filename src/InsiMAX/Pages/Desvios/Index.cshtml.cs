using InsiMAX.Data;
using InsiMAX.Models;
using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Desvios;

public class IndexModel : PaginaBase
{
    private readonly IDataStore _db;
    public IndexModel(IDataStore db) => _db = db;

    public FiltroDesvios F { get; set; } = new();
    public List<Desvio> Itens { get; set; } = new();
    public int Total, Validos, Reprov, Aprov, Descons;
    public int Pagina { get; set; } = 1;
    public int Paginas { get; set; } = 1;
    public List<string> Operadores { get; set; } = new();
    public List<string> Colaboradores { get; set; } = new();
    public List<string> Coordenacoes { get; set; } = new();

    private async Task<List<Desvio>> Filtrar(FiltroDesvios f)
    {
        if (f.De is null && f.Ate is null) { f.De = new DateTime(DateTime.Today.Year, 1, 1); f.Ate = DateTime.Today; }
        return f.Aplicar(await _db.ListarDesviosAsync(f.De, f.Ate)).ToList();
    }

    public async Task OnGetAsync([FromQuery] FiltroDesvios f, int pagina = 1)
    {
        F = f;
        var lista = await Filtrar(f);
        Total = lista.Count;
        Descons = lista.Count(d => d.Desconsiderado);
        Validos = Total - Descons;
        Reprov = lista.Count(d => !d.Desconsiderado && d.TipoErro.StartsWith("Reprov"));
        Aprov = lista.Count(d => !d.Desconsiderado && d.TipoErro.StartsWith("Aprov"));
        Paginas = Math.Max(1, (int)Math.Ceiling(Total / 40.0));
        Pagina = Math.Clamp(pagina, 1, Paginas);
        Itens = lista.OrderByDescending(d => d.DataInspecao).ThenByDescending(d => d.Id).Skip((Pagina - 1) * 40).Take(40).ToList();

        var base12 = await _db.ListarDesviosAsync(DateTime.Today.AddYears(-1), null);
        Operadores = base12.Select(d => d.Operador).Where(x => x.Length > 0).Distinct().Order().ToList();
        Colaboradores = base12.Select(d => d.Colaborador).Where(x => x.Length > 0).Distinct().Order().ToList();
        Coordenacoes = base12.Select(d => d.Coordenacao).Where(x => x.Length > 0).Distinct().Order().ToList();
    }

    public async Task<IActionResult> OnGetExportarAsync([FromQuery] FiltroDesvios f)
    {
        var lista = await Filtrar(f);
        var bytes = ExportService.Desvios(lista, f.Descricao(), UsuarioAtual);
        await Auditar(Auditoria.Acoes.Exportacao, "Desvio", $"{lista.Count} desvios", f.Descricao());
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"InsiMAX_Desvios_{f.De:yyyyMMdd}-{f.Ate:yyyyMMdd}.xlsx");
    }

    public async Task<IActionResult> OnPostExcluirAsync(int id)
    {
        if (!EhAdmin) return Forbid();
        var d = await _db.ObterDesvioAsync(id);
        if (d is null) return RedirectToPage(new { });
        await _db.ExcluirDesvioAsync(id);
        await Auditar(Auditoria.Acoes.DesvioExcluido, "Desvio", d.Colaborador, Auditoria.Juntar(d.DataInspecao, d.TipoErro, d.TipoAutorizacao, d.CpfCnpj, d.Descricao));
        Avisar("Desvio excluído.");
        return RedirectToPage(new { });
    }
}
