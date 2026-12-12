using System.Text.RegularExpressions;
using InsiMAX.Data;
using InsiMAX.Models;
using InsiMAX.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Chamados;

[Authorize(Policy = "Escrita")]
public class EditarModel : PaginaBase
{
    private readonly IDataStore _db;
    public EditarModel(IDataStore db) => _db = db;

    [BindProperty] public Chamado Input { get; set; } = new();
    public List<string> Operadores { get; set; } = new();
    public List<string> Categorias { get; set; } = new();
    public List<Chamado> RecentesHoje { get; set; } = new();
    public string? Duplicado { get; set; }

    private async Task Carregar()
    {
        var ultimos = await _db.ListarChamadosAsync(DateTime.Today.AddMonths(-6), null);
        var usuarios = (await _db.ListarUsuariosAsync()).Where(u => u.Ativo && u.Perfil != Perfis.Leitura).Select(u => u.Login);
        Operadores = ultimos.Select(c => c.Operador).Concat(usuarios).Where(o => o.Length > 0)
            .Select(o => o.ToLowerInvariant()).Distinct().Order().ToList();
        Categorias = ultimos.Where(c => c.Categoria.Length > 0).Select(c => c.Categoria).Concat(Catalogos.CategoriasSugeridas)
            .GroupBy(c => c, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(60).ToList();
        RecentesHoje = ultimos.Where(c => c.Data == DateTime.Today && c.CriadoPor.Equals(UsuarioAtual, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.Id).Take(8).ToList();
    }

    public async Task<IActionResult> OnGetAsync(int? id, string? data, string? operador)
    {
        if (id is > 0)
        {
            var c = await _db.ObterChamadoAsync(id.Value);
            if (c is null) return NotFound();
            Input = c;
        }
        else
        {
            Input = new Chamado
            {
                Data = DateTime.TryParse(data, out var d) ? d : DateTime.Today,
                Operador = string.IsNullOrWhiteSpace(operador) ? UsuarioAtual : operador
            };
        }
        await Carregar();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string acao)
    {
        var c = Input;
        c.Protocolo = (c.Protocolo ?? "").Trim().ToUpperInvariant();
        c.CpfCnpj = Formatos.Documento(c.CpfCnpj);
        c.Coop = Formatos.Coop(c.Coop);
        c.Operador = (c.Operador ?? "").Trim().ToLowerInvariant();
        c.TipoFluxo = (c.TipoFluxo ?? "").Trim().ToUpperInvariant();
        c.Categoria = (c.Categoria ?? "").Trim();
        c.Encaminhado = (c.Encaminhado ?? "").Trim();
        c.Anotacoes = (c.Anotacoes ?? "").Trim();
        c.ChamadoDesvio = (c.ChamadoDesvio ?? "").Trim().ToUpperInvariant();
        c.ChamadoAct = (c.ChamadoAct ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(c.Anotacoes) && c.Categoria.Length > 0)
            c.Anotacoes = c.Encaminhado.Length > 0 ? $"{c.Categoria} > {c.Encaminhado}" : c.Categoria;

        if (c.Protocolo.Length == 0) ModelState.AddModelError("Input.Protocolo", "Informe o ID do chamado.");
        else if (!Regex.IsMatch(c.Protocolo, @"^[A-Z]-?\d{6,}$")) ModelState.AddModelError("Input.Protocolo", "Formato esperado: S-2503345622.");
        if (c.Operador.Length == 0) ModelState.AddModelError("Input.Operador", "Informe o operador.");
        if (c.TipoFluxo.Length == 0) ModelState.AddModelError("Input.TipoFluxo", "Selecione o tipo de fluxo.");
        var digitos = c.CpfCnpj.Count(char.IsDigit);
        if (c.CpfCnpj.Length > 0 && digitos != 11 && digitos != 14) ModelState.AddModelError("Input.CpfCnpj", "CPF deve ter 11 dígitos e CNPJ 14.");
        if (c.Coop.Length > 0 && !Regex.IsMatch(c.Coop, @"^\d{3,4}_\d{2}$")) ModelState.AddModelError("Input.Coop", "Formato esperado: 3054_01.");

        var mesmoDia = (await _db.ListarChamadosAsync(c.Data, c.Data))
            .FirstOrDefault(x => x.Id != c.Id && x.Protocolo.Equals(c.Protocolo, StringComparison.OrdinalIgnoreCase));
        if (mesmoDia is not null) ModelState.AddModelError("Input.Protocolo", $"Este chamado já foi registrado em {mesmoDia.Data:dd/MM/yyyy} por {mesmoDia.Operador}.");

        if (!ModelState.IsValid)
        {
            await Carregar();
            return Page();
        }

        Chamado? anterior = null;
        if (c.Id == 0)
        {
            c.CriadoEm = DateTime.UtcNow;
            c.CriadoPor = UsuarioAtual;
        }
        else
        {
            var antigo = await _db.ObterChamadoAsync(c.Id);
            if (antigo is null) return NotFound();
            anterior = antigo;
            c.CriadoEm = antigo.CriadoEm;
            c.CriadoPor = antigo.CriadoPor;
            c.AtualizadoEm = DateTime.UtcNow;
        }
        if (string.IsNullOrWhiteSpace(c.Status)) c.Status = Catalogos.StatusPadrao;
        var novo = c.Id == 0;
        await _db.SalvarChamadoAsync(c);
        if (novo) await Auditar(Auditoria.Acoes.ChamadoCriado, "Chamado", c.Protocolo, Auditoria.Juntar(c.Data, c.TipoFluxo, c.Operador, c.Coop, c.Anotacoes));
        else await Auditar(Auditoria.Acoes.ChamadoEditado, "Chamado", c.Protocolo, Auditoria.Diferencas(anterior!, c));
        Avisar(novo ? $"Chamado {c.Protocolo} registrado." : $"Chamado {c.Protocolo} atualizado.");

        if (acao == "novo") return RedirectToPage(new { data = c.Data.ToString("yyyy-MM-dd"), operador = c.Operador });
        return RedirectToPage("Index");
    }
}
