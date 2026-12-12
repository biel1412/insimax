using System.Globalization;
using System.Xml.Linq;
using InsiMAX.Data;
using InsiMAX.Models;
using InsiMAX.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

// Render injeta a porta na variável PORT
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port)) builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// ---------- Armazenamento: PostgreSQL (DATABASE_URL) ou arquivo JSON local
var dbUrl = Environment.GetEnvironmentVariable("DATABASE_URL") ?? builder.Configuration.GetConnectionString("Postgres");
IDataStore store = string.IsNullOrWhiteSpace(dbUrl)
    ? new JsonDataStore(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "insimax.json"))
    : new PostgresDataStore(PgConnectionFactory.Create(PgConnectionFactory.FromUrl(dbUrl)));

for (var tentativa = 1; ; tentativa++)
{
    try { await store.InitAsync(); break; }
    catch (Exception ex) when (tentativa < 6)
    {
        Console.WriteLine($"[InsiMAX] Banco indisponível ({ex.Message}). Nova tentativa em {tentativa * 3}s...");
        await Task.Delay(TimeSpan.FromSeconds(tentativa * 3));
    }
}

builder.Services.AddSingleton(store);
builder.Services.AddSingleton<ImportService>();
builder.Services.AddSingleton<ColaboradoresImport>();
builder.Services.AddSingleton<DashboardService>();
builder.Services.AddSingleton<RelatorioService>();

// Chaves de criptografia dos cookies guardadas no próprio banco (login não cai a cada deploy)
builder.Services.AddDataProtection().SetApplicationName("InsiMAX");
builder.Services.Configure<KeyManagementOptions>(o => o.XmlRepository = new StoreXmlRepository(store));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Login";
        o.LogoutPath = "/Logout";
        o.AccessDeniedPath = "/Login";
        o.ExpireTimeSpan = TimeSpan.FromHours(12);
        o.SlidingExpiration = true;
        o.Cookie.Name = "insimax.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
    });
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("Admin", p => p.RequireRole(Perfis.Admin));
    o.AddPolicy("Escrita", p => p.RequireRole(Perfis.Admin, Perfis.Operador));
});

builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizeFolder("/");
    o.Conventions.AllowAnonymousToPage("/Login");
    o.Conventions.AllowAnonymousToPage("/Error");
    o.Conventions.AuthorizeFolder("/Usuarios", "Admin");
    o.Conventions.AuthorizeFolder("/Importar", "Admin");
    o.Conventions.AuthorizeFolder("/Configuracoes", "Admin");
}).AddMvcOptions(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = 60 * 1024 * 1024);

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

// ---------- Usuário administrador inicial
if ((await store.ListarUsuariosAsync()).Count == 0)
{
    var login = Environment.GetEnvironmentVariable("ADMIN_USER") ?? "admin";
    var senha = Environment.GetEnvironmentVariable("ADMIN_PASSWORD") ?? "insimax123";
    await store.SalvarUsuarioAsync(new Usuario { Login = login, Nome = "Administrador", Perfil = Perfis.Admin, SenhaHash = Senha.Hash(senha) });
    Console.WriteLine($"[InsiMAX] Usuário administrador criado: {login}");
}

var ptBr = new CultureInfo("pt-BR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(ptBr),
    SupportedCultures = new[] { ptBr },
    SupportedUICultures = new[] { ptBr }
});

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
app.MapGet("/healthz", () => Results.Ok(new { status = "ok", app = "InsiMAX" })).AllowAnonymous();

app.Run();

/// <summary>Repositório de chaves do Data Protection usando o armazenamento da aplicação.</summary>
public class StoreXmlRepository : IXmlRepository
{
    private readonly IDataStore _store;
    public StoreXmlRepository(IDataStore store) => _store = store;

    public IReadOnlyCollection<XElement> GetAllElements() =>
        _store.ListarChavesProtecao().Select(x => XElement.Parse(x)).ToList();

    public void StoreElement(XElement element, string friendlyName) =>
        _store.SalvarChaveProtecao(friendlyName, element.ToString(SaveOptions.DisableFormatting));
}
