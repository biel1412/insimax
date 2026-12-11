using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Importar;

[RequestSizeLimit(60 * 1024 * 1024)]
public class IndexModel : PaginaBase
{
    private readonly ImportService _imp;
    public IndexModel(ImportService imp) => _imp = imp;

    public List<(string Arquivo, ImportService.Resultado R)> Resultados { get; set; } = new();

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync(List<IFormFile> arquivos)
    {
        if (arquivos is null || arquivos.Count == 0)
        {
            Avisar("Selecione ao menos um arquivo .xlsx.", true);
            return RedirectToPage();
        }
        foreach (var a in arquivos)
        {
            if (!a.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                var r = new ImportService.Resultado();
                r.Avisos.Add("Apenas arquivos .xlsx são aceitos.");
                Resultados.Add((a.FileName, r));
                continue;
            }
            using var ms = new MemoryStream();
            await a.CopyToAsync(ms);
            ms.Position = 0;
            Resultados.Add((a.FileName, await _imp.ImportarAsync(ms, UsuarioAtual)));
        }
        return Page();
    }
}
