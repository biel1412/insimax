using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Importar;

[RequestSizeLimit(20 * 1024 * 1024)]
public class IndexModel : PaginaBase
{
    private readonly ColaboradoresImport _imp;
    private readonly InsiMAX.Data.IDataStore _db;
    public IndexModel(ColaboradoresImport imp, InsiMAX.Data.IDataStore db) { _imp = imp; _db = db; }
    public int TotalCadastrados { get; set; }

    public ColaboradoresImport.Resultado? Res { get; set; }
    [BindProperty] public string? Lista { get; set; }

    public async Task OnGetAsync() => TotalCadastrados = (await _db.ListarTimeAsync()).Count;

    public async Task<IActionResult> OnGetListaAtualAsync()
    {
        var membros = await _db.ListarTimeAsync();
        await Auditar(Auditoria.Acoes.Exportacao, "Equipe", $"{membros.Count} colaboradores", "Lista atual de colaboradores");
        return File(ColaboradoresImport.Modelo(membros), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"InsiMAX_Colaboradores_{DateTime.Today:yyyyMMdd}.xlsx");
    }

    public IActionResult OnGetModelo() =>
        File(ColaboradoresImport.Modelo(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "InsiMAX_Modelo_Colaboradores.xlsx");

    public async Task<IActionResult> OnPostAsync(IFormFile? arquivo)
    {
        var linhas = new List<ColaboradoresImport.Linha>();
        if (arquivo is { Length: > 0 })
        {
            var nome = arquivo.FileName.ToLowerInvariant();
            using var ms = new MemoryStream();
            await arquivo.CopyToAsync(ms);
            ms.Position = 0;
            try
            {
                if (nome.EndsWith(".xlsx")) linhas.AddRange(ColaboradoresImport.LerPlanilha(ms));
                else if (nome.EndsWith(".csv") || nome.EndsWith(".txt")) linhas.AddRange(ColaboradoresImport.LerTexto(new StreamReader(ms).ReadToEnd()));
                else { Avisar("Envie um arquivo .xlsx, .csv ou .txt.", true); return RedirectToPage(); }
            }
            catch (Exception ex)
            {
                Avisar("Não foi possível ler a planilha: " + ex.Message, true);
                return RedirectToPage();
            }
        }
        if (!string.IsNullOrWhiteSpace(Lista)) linhas.AddRange(ColaboradoresImport.LerTexto(Lista));
        if (linhas.Count == 0) { Avisar("Escolha a planilha ou cole a lista de colaboradores.", true); return RedirectToPage(); }

        Res = await _imp.SalvarAsync(linhas);
        await Auditar(Auditoria.Acoes.Importacao, "Equipe", arquivo?.FileName ?? "lista colada",
            $"{Res.Novos} novos, {Res.Atualizados} atualizados, {Res.Invalidos.Count} ignorados" + (Res.NovosNomes.Count > 0 ? ": " + string.Join(", ", Res.NovosNomes.Take(15)) : ""));
        TotalCadastrados = (await _db.ListarTimeAsync()).Count;
        Lista = null;
        return Page();
    }
}
