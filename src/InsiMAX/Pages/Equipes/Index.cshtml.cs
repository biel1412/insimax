using InsiMAX.Data;
using InsiMAX.Models;
using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Equipes;

public class IndexModel : PaginaBase
{
    private readonly IDataStore _db;
    public IndexModel(IDataStore db) => _db = db;

    public List<MembroTime> Membros { get; set; } = new();
    public Dictionary<string, int> DesviosPorColaborador { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public bool Inativos { get; set; }
    [BindProperty] public MembroTime Novo { get; set; } = new();

    public async Task OnGetAsync()
    {
        var todos = await _db.ListarTimeAsync();
        Membros = todos.Where(m => Inativos || m.Ativo)
            .Where(m => string.IsNullOrWhiteSpace(Busca) || $"{m.Colaborador} {m.Inspetor} {m.Lideranca} {m.Coordenacao}".Contains(Busca.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        DesviosPorColaborador = (await _db.ListarDesviosAsync(new DateTime(DateTime.Today.Year, 1, 1), null))
            .Where(d => !d.Desconsiderado).GroupBy(d => d.Colaborador.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<IActionResult> OnGetExportarAsync()
    {
        var membros = await _db.ListarTimeAsync();
        await Auditar(Auditoria.Acoes.Exportacao, "Equipe", $"{membros.Count} colaboradores", "Equipes");
        return File(ExportService.Time(membros), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "InsiMAX_Equipes.xlsx");
    }

    public async Task<IActionResult> OnPostSalvarAsync()
    {
        if (!PodeEditar) return Forbid();
        Novo.Colaborador = (Novo.Colaborador ?? "").Trim().ToLowerInvariant();
        if (Novo.Colaborador.Length == 0) { Avisar("Informe o colaborador.", true); return RedirectToPage(); }
        Novo.Inspetor = (Novo.Inspetor ?? "").Trim().ToLowerInvariant();
        Novo.Lideranca = (Novo.Lideranca ?? "").Trim().ToLowerInvariant();
        Novo.Coordenacao = (Novo.Coordenacao ?? "").Trim().ToLowerInvariant();
        Novo.Observacoes = (Novo.Observacoes ?? "").Trim();
        await _db.SalvarMembroAsync(Novo);
        await Auditar(Auditoria.Acoes.EquipeAlterada, "Equipe", Novo.Colaborador, $"Inspetor {Novo.Inspetor} · Liderança {Novo.Lideranca} · Coordenação {Novo.Coordenacao}");
        Avisar($"{Novo.Colaborador} salvo na equipe.");
        return RedirectToPage(new { Busca, Inativos });
    }

    public async Task<IActionResult> OnPostAlternarAsync(int id)
    {
        if (!PodeEditar) return Forbid();
        var m = (await _db.ListarTimeAsync()).FirstOrDefault(x => x.Id == id);
        if (m is not null)
        {
            m.Ativo = !m.Ativo;
            if (!m.Ativo && !m.Observacoes.Contains("Deslig", StringComparison.OrdinalIgnoreCase)) m.Observacoes = "Desligado(a)";
            if (m.Ativo && m.Observacoes.StartsWith("Deslig", StringComparison.OrdinalIgnoreCase)) m.Observacoes = "";
            await _db.SalvarMembroAsync(m);
            await Auditar(Auditoria.Acoes.EquipeAlterada, "Equipe", m.Colaborador, m.Ativo ? "Reativado" : "Marcado como desligado");
            Avisar(m.Ativo ? $"{m.Colaborador} reativado(a)." : $"{m.Colaborador} marcado(a) como desligado(a).");
        }
        return RedirectToPage(new { Busca, Inativos });
    }
}
