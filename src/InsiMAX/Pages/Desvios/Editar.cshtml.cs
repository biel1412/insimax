using InsiMAX.Data;
using InsiMAX.Models;
using InsiMAX.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Desvios;

[Authorize(Policy = "Escrita")]
public class EditarModel : PaginaBase
{
    private readonly IDataStore _db;
    public EditarModel(IDataStore db) => _db = db;

    [BindProperty] public Desvio Input { get; set; } = new();
    public List<MembroTime> Time { get; set; } = new();
    public List<string> Operadores { get; set; } = new();

    private async Task Carregar()
    {
        Time = (await _db.ListarTimeAsync()).OrderBy(m => m.Colaborador).ToList();
        var ops = (await _db.ListarChamadosAsync(DateTime.Today.AddMonths(-3), null)).Select(c => c.Operador);
        Operadores = ops.Append(UsuarioAtual).Where(o => o.Length > 0).Select(o => o.ToLowerInvariant()).Distinct().Order().ToList();
    }

    public async Task<IActionResult> OnGetAsync(int? id, string? protocolo)
    {
        if (id is > 0)
        {
            var d = await _db.ObterDesvioAsync(id.Value);
            if (d is null) return NotFound();
            Input = d;
        }
        else
        {
            Input = new Desvio { DataInspecao = DateTime.Today, DataExecucao = DateTime.Today, Operador = UsuarioAtual, ChamadoProtocolo = protocolo ?? "" };
        }
        await Carregar();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string acao)
    {
        var d = Input;
        d.Colaborador = (d.Colaborador ?? "").Trim().ToLowerInvariant();
        d.Operador = (d.Operador ?? "").Trim().ToLowerInvariant();
        d.CpfCnpj = Formatos.Documento(d.CpfCnpj);
        d.Coop = Formatos.Coop(d.Coop);
        d.TipoAutorizacao = (d.TipoAutorizacao ?? "").Trim().ToUpperInvariant();
        d.Descricao = (d.Descricao ?? "").Trim();
        d.Ajustes = (d.Ajustes ?? "").Trim();
        d.ChamadoProtocolo = (d.ChamadoProtocolo ?? "").Trim().ToUpperInvariant();
        d.InspetorTime = (d.InspetorTime ?? "").Trim().ToLowerInvariant();
        d.Lideranca = (d.Lideranca ?? "").Trim().ToLowerInvariant();
        d.Coordenacao = (d.Coordenacao ?? "").Trim().ToLowerInvariant();
        d.Tipo ??= "Cooperativa"; d.Origem ??= "Chamados"; d.TipoErro ??= "";

        if (d.Colaborador.Length == 0) ModelState.AddModelError("Input.Colaborador", "Informe o colaborador.");
        if (d.TipoErro.Length == 0) ModelState.AddModelError("Input.TipoErro", "Selecione o tipo de erro.");
        if (d.TipoAutorizacao.Length == 0) ModelState.AddModelError("Input.TipoAutorizacao", "Selecione o tipo de autorização.");
        if (d.Descricao.Length < 5) ModelState.AddModelError("Input.Descricao", "Descreva o desvio.");

        // Completa a hierarquia pelo cadastro de equipes
        var membro = (await _db.ListarTimeAsync()).FirstOrDefault(m => m.Colaborador.Equals(d.Colaborador, StringComparison.OrdinalIgnoreCase));
        if (membro is not null)
        {
            if (d.InspetorTime.Length == 0) d.InspetorTime = membro.Inspetor;
            if (d.Lideranca.Length == 0) d.Lideranca = membro.Lideranca;
            if (d.Coordenacao.Length == 0) d.Coordenacao = membro.Coordenacao;
        }

        if (!ModelState.IsValid) { await Carregar(); return Page(); }

        // Colaborador novo digitado no desvio entra automaticamente em Equipes
        if (membro is null)
        {
            await _db.SalvarMembroAsync(new MembroTime { Colaborador = d.Colaborador, Inspetor = d.InspetorTime, Lideranca = d.Lideranca, Coordenacao = d.Coordenacao });
            await Auditar(Auditoria.Acoes.EquipeAlterada, "Equipe", d.Colaborador, "Adicionado automaticamente ao registrar desvio");
        }

        Desvio? anterior = null;
        if (d.Id == 0) { d.CriadoEm = DateTime.UtcNow; d.CriadoPor = UsuarioAtual; }
        else
        {
            var antigo = await _db.ObterDesvioAsync(d.Id);
            if (antigo is null) return NotFound();
            anterior = antigo;
            d.CriadoEm = antigo.CriadoEm; d.CriadoPor = antigo.CriadoPor;
        }
        d.ChaveImportacao = ChavesDuplicidade.Desvio(d);
        var novo = d.Id == 0;
        await _db.SalvarDesvioAsync(d);
        if (novo) await Auditar(Auditoria.Acoes.DesvioCriado, "Desvio", d.Colaborador, Auditoria.Juntar(d.DataInspecao, d.TipoErro, d.TipoAutorizacao, d.Descricao));
        else await Auditar(Auditoria.Acoes.DesvioEditado, "Desvio", d.Colaborador, Auditoria.Diferencas(anterior!, d));
        Avisar(novo ? $"Desvio de {d.Colaborador} registrado." : "Desvio atualizado.");
        return acao == "novo" ? RedirectToPage() : RedirectToPage("Index");
    }
}
