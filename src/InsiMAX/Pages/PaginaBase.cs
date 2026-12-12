using InsiMAX.Models;
using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InsiMAX.Pages;

public abstract class PaginaBase : PageModel
{
    public string UsuarioAtual => User.Identity?.Name ?? "";
    public bool PodeEditar => User.IsInRole(Perfis.Admin) || User.IsInRole(Perfis.Operador);
    public bool EhAdmin => User.IsInRole(Perfis.Admin);

    protected Task Auditar(string acao, string entidade, string referencia = "", string detalhe = "") =>
        Auditoria.RegistrarAsync(HttpContext, acao, entidade, referencia, detalhe);

    protected void Avisar(string msg, bool erro = false)
    {
        TempData["Msg"] = msg;
        TempData["MsgTipo"] = erro ? "erro" : "ok";
    }

    public static Dictionary<string, string?> ComPagina(Dictionary<string, string?> rota, int pagina)
    {
        var d = new Dictionary<string, string?>(rota.Where(kv => !string.IsNullOrEmpty(kv.Value))) { ["pagina"] = pagina.ToString() };
        return d;
    }

    public static string FluxoCss(string fluxo) => fluxo.ToUpperInvariant() switch
    {
        "FONTE_RENDA" => "c1",
        "PESSOA" => "c2",
        "BEM_NOVO" => "c3",
        "RELACIONAMENTO" => "c4",
        "ENDERECO" => "c5",
        "PRODUTOR" => "c6",
        "CERTIDAO" => "c7",
        _ => "c0"
    };

    public static string StatusCss(string status) => status switch
    {
        "Aberto" => "st-aberto",
        "Em análise" => "st-analise",
        "Aguardando retorno" => "st-aguard",
        "Cancelado" => "st-cancel",
        _ => "st-ok"
    };
}
