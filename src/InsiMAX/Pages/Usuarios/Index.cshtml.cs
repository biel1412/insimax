using InsiMAX.Data;
using InsiMAX.Models;
using InsiMAX.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsiMAX.Pages.Usuarios;

public class IndexModel : PaginaBase
{
    private readonly IDataStore _db;
    public IndexModel(IDataStore db) => _db = db;

    public List<Usuario> Lista { get; set; } = new();

    public async Task OnGetAsync() => Lista = (await _db.ListarUsuariosAsync()).OrderBy(u => u.Login).ToList();

    public async Task<IActionResult> OnPostCriarAsync(string login, string? nome, string perfil, string senha)
    {
        login = (login ?? "").Trim().ToLowerInvariant();
        if (login.Length < 3 || (senha ?? "").Length < 6)
        {
            Avisar("Login precisa de 3+ caracteres e senha de 6+.", true);
            return RedirectToPage();
        }
        if (await _db.ObterUsuarioPorLoginAsync(login) is not null)
        {
            Avisar($"O usuário {login} já existe.", true);
            return RedirectToPage();
        }
        await _db.SalvarUsuarioAsync(new Usuario
        {
            Login = login, Nome = string.IsNullOrWhiteSpace(nome) ? Formatos.Nome(login) : nome.Trim(),
            Perfil = Perfis.Todos.Contains(perfil) ? perfil : Perfis.Operador, SenhaHash = Senha.Hash(senha!)
        });
        await Auditar(Auditoria.Acoes.UsuarioCriado, "Usuário", login, $"Perfil {(Perfis.Todos.Contains(perfil) ? perfil : Perfis.Operador)}");
        Avisar($"Usuário {login} criado.");
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostSenhaAsync(int id, string senha)
    {
        var u = (await _db.ListarUsuariosAsync()).FirstOrDefault(x => x.Id == id);
        if (u is null || (senha ?? "").Length < 6) { Avisar("Senha precisa ter 6+ caracteres.", true); return RedirectToPage(); }
        u.SenhaHash = Senha.Hash(senha!);
        await _db.SalvarUsuarioAsync(u);
        await Auditar(Auditoria.Acoes.SenhaAlterada, "Usuário", u.Login, "Senha redefinida pelo administrador");
        Avisar($"Senha de {u.Login} alterada.");
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostPerfilAsync(int id, string perfil)
    {
        var u = (await _db.ListarUsuariosAsync()).FirstOrDefault(x => x.Id == id);
        if (u is not null && Perfis.Todos.Contains(perfil))
        {
            if (u.Login == UsuarioAtual && perfil != Perfis.Admin) { Avisar("Você não pode remover seu próprio acesso de administrador.", true); return RedirectToPage(); }
            var antes = u.Perfil;
            u.Perfil = perfil;
            await _db.SalvarUsuarioAsync(u);
            await Auditar(Auditoria.Acoes.UsuarioAlterado, "Usuário", u.Login, $"Perfil: {antes} → {perfil}");
            Avisar($"Perfil de {u.Login} alterado para {perfil}.");
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAlternarAsync(int id)
    {
        var u = (await _db.ListarUsuariosAsync()).FirstOrDefault(x => x.Id == id);
        if (u is not null)
        {
            if (u.Login == UsuarioAtual) { Avisar("Você não pode desativar o próprio usuário.", true); return RedirectToPage(); }
            u.Ativo = !u.Ativo;
            await _db.SalvarUsuarioAsync(u);
            await Auditar(Auditoria.Acoes.UsuarioAlterado, "Usuário", u.Login, u.Ativo ? "Reativado" : "Desativado");
            Avisar(u.Ativo ? $"{u.Login} reativado." : $"{u.Login} desativado.");
        }
        return RedirectToPage();
    }
}
