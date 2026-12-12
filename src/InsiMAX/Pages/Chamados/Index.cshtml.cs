using InsiMAX.Data;
using InsiMAX.Models;
using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Chamados;

public class IndexModel : PaginaBase
{
    private readonly IDataStore _db;
    public IndexModel(IDataStore db) => _db = db;

    public const int PorPagina = 50;

    public FiltroChamados F { get; set; } = new();
    public List<Chamado> Itens { get; set; } = new();
    public int Total { get; set; }
    public int ComDesvio { get; set; }
    public int ComAct { get; set; }
    public int Abertos { get; set; }
    public int Pagina { get; set; } = 1;
    public int Paginas { get; set; } = 1;
    public List<string> Operadores { get; set; } = new();
    public List<string> Categorias { get; set; } = new();

    private async Task<List<Chamado>> Filtrar(FiltroChamados f)
    {
        if (f.De is null && f.Ate is null) { f.De = new DateTime(DateTime.Today.Year, 1, 1); f.Ate = DateTime.Today; }
        return f.Aplicar(await _db.ListarChamadosAsync(f.De, f.Ate)).ToList();
    }

    public async Task OnGetAsync([FromQuery] FiltroChamados f, int pagina = 1)
    {
        F = f;
        var lista = await Filtrar(f);
        Total = lista.Count;
        ComDesvio = lista.Count(c => c.TemDesvio);
        ComAct = lista.Count(c => c.TemAct);
        Abertos = lista.Count(c => c.Status is not "Concluído" and not "Cancelado");
        Paginas = Math.Max(1, (int)Math.Ceiling(Total / (double)PorPagina));
        Pagina = Math.Clamp(pagina, 1, Paginas);
        Itens = lista.OrderByDescending(c => c.Data).ThenByDescending(c => c.Id)
            .Skip((Pagina - 1) * PorPagina).Take(PorPagina).ToList();

        var ano = await _db.ListarChamadosAsync(DateTime.Today.AddYears(-1), null);
        Operadores = ano.Select(c => c.Operador).Where(o => o.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToList();
        Categorias = ano.Where(c => c.Categoria.Length > 0).GroupBy(c => c.Categoria, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count()).Take(40).Select(g => g.Key).Order().ToList();
    }

    public async Task<IActionResult> OnGetExportarAsync([FromQuery] FiltroChamados f)
    {
        var lista = await Filtrar(f);
        var bytes = ExportService.Chamados(lista, f.Descricao(), UsuarioAtual);
        await Auditar(Auditoria.Acoes.Exportacao, "Chamado", $"{lista.Count} chamados", f.Descricao());
        var nome = $"InsiMAX_Chamados_{f.De:yyyyMMdd}-{f.Ate:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", nome);
    }

    public async Task<IActionResult> OnPostExcluirAsync(int id)
    {
        if (!EhAdmin) return Forbid();
        var c = await _db.ObterChamadoAsync(id);
        if (c is not null)
        {
            await _db.ExcluirChamadoAsync(id);
            await Auditar(Auditoria.Acoes.ChamadoExcluido, "Chamado", c.Protocolo, Auditoria.Juntar(c.Data, c.TipoFluxo, c.Operador, c.CpfCnpj, c.Coop, c.Anotacoes));
            Avisar($"Chamado {c.Protocolo} excluído.");
        }
        return RedirectToPage(new { });
    }
}
