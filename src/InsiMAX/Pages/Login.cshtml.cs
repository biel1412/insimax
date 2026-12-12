using System.Security.Claims;
using InsiMAX.Data;
using InsiMAX.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InsiMAX.Pages;

public class LoginModel : PageModel
{
    private readonly IDataStore _db;
    public LoginModel(IDataStore db) => _db = db;

    [BindProperty] public string Usuario { get; set; } = "";
    [BindProperty] public string SenhaDigitada { get; set; } = "";
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }
    public string? Erro { get; set; }

    public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? Redirect("/") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        var u = await _db.ObterUsuarioPorLoginAsync(Usuario ?? "");
        if (u is null || !u.Ativo || !Senha.Verificar(SenhaDigitada ?? "", u.SenhaHash))
        {
            await Auditoria.RegistrarAsync(HttpContext, Auditoria.Acoes.LoginFalhou, "Sistema", Usuario ?? "",
                u is null ? "Usuário inexistente" : !u.Ativo ? "Usuário inativo" : "Senha incorreta", usuario: (Usuario ?? "").Trim().ToLowerInvariant());
            await Task.Delay(400);
            Erro = "Usuário ou senha inválidos.";
            return Page();
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, u.Login),
            new(ClaimTypes.Role, u.Perfil),
            new("nome", string.IsNullOrWhiteSpace(u.Nome) ? Formatos.Nome(u.Login) : u.Nome),
            new("uid", u.Id.ToString())
        };
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = true });

        await Auditoria.RegistrarAsync(HttpContext, Auditoria.Acoes.Login, "Sistema", u.Login, $"Perfil {u.Perfil}", usuario: u.Login);
        return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl! : "/");
    }
}
