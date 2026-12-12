using System.Globalization;
using System.Reflection;
using InsiMAX.Data;
using InsiMAX.Models;

namespace InsiMAX.Services;

/// <summary>Grava o histórico de atividades. Nunca derruba a ação principal se falhar.</summary>
public static class Auditoria
{
    public static class Acoes
    {
        public const string Login = "Login";
        public const string LoginFalhou = "Login recusado";
        public const string Logout = "Logout";
        public const string ChamadoCriado = "Chamado criado";
        public const string ChamadoEditado = "Chamado editado";
        public const string ChamadoExcluido = "Chamado excluído";
        public const string DesvioCriado = "Desvio criado";
        public const string DesvioEditado = "Desvio editado";
        public const string DesvioExcluido = "Desvio excluído";
        public const string Exportacao = "Exportação";
        public const string Importacao = "Colaboradores importados";
        public const string EquipeAlterada = "Equipe alterada";
        public const string UsuarioCriado = "Usuário criado";
        public const string UsuarioAlterado = "Usuário alterado";
        public const string SenhaAlterada = "Senha alterada";
        public const string ExclusaoMassa = "Exclusão em massa";
        public const string Relatorio = "Relatório emitido";
    }

    public static async Task RegistrarAsync(HttpContext ctx, string acao, string entidade, string referencia = "", string detalhe = "", string? usuario = null)
    {
        try
        {
            var db = ctx.RequestServices.GetRequiredService<IDataStore>();
            await db.RegistrarAuditoriaAsync(new AuditoriaEvento
            {
                Quando = DateTime.UtcNow,
                Usuario = usuario ?? ctx.User.Identity?.Name ?? "",
                Acao = acao,
                Entidade = entidade,
                Referencia = Cortar(referencia, 120),
                Detalhe = Cortar(detalhe, 1500),
                Ip = ctx.Connection.RemoteIpAddress?.ToString() ?? ""
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[InsiMAX] Falha ao gravar auditoria ({acao}): {ex.Message}");
        }
    }

    /// <summary>Junta as partes não vazias com " · ".</summary>
    public static string Juntar(params object?[] partes) =>
        string.Join(" · ", partes.Select(p => p switch { DateTime d => d.ToString("dd/MM/yyyy"), _ => p?.ToString()?.Trim() ?? "" }).Where(p => p.Length > 0));

    private static readonly HashSet<string> Ignorar = new() { "Id", "CriadoEm", "CriadoPor", "AtualizadoEm", "ChaveImportacao", "TemDesvio", "TemAct" };

    /// <summary>Lista os campos alterados: "Status: Aberto → Concluído; Coop: — → 3054_01".</summary>
    public static string Diferencas<T>(T antes, T depois)
    {
        var mudancas = new List<string>();
        foreach (var p in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (Ignorar.Contains(p.Name) || !p.CanWrite) continue;
            var a = Fmt(p.GetValue(antes)); var d = Fmt(p.GetValue(depois));
            if (a != d) mudancas.Add($"{Rotulo(p.Name)}: {(a.Length == 0 ? "—" : a)} → {(d.Length == 0 ? "—" : d)}");
        }
        return mudancas.Count == 0 ? "Sem alterações nos campos" : string.Join("; ", mudancas);
    }

    private static string Fmt(object? v) => v switch
    {
        null => "",
        DateTime dt => dt.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
        bool b => b ? "Sim" : "Não",
        string s => s.Length > 120 ? s[..117] + "…" : s,
        _ => v.ToString() ?? ""
    };

    private static string Rotulo(string prop) => prop switch
    {
        "Protocolo" => "ID", "CpfCnpj" => "CPF/CNPJ", "TipoFluxo" => "Fluxo", "ChamadoDesvio" => "Chamado c/ desvio",
        "ChamadoAct" => "ACT", "Anotacoes" => "Anotações", "DataInspecao" => "Data inspeção", "DataExecucao" => "Data execução",
        "TipoAutorizacao" => "Autorização", "TipoErro" => "Erro", "Descricao" => "Descrição", "InspetorTime" => "Inspetor",
        "Coordenacao" => "Coordenação", "Lideranca" => "Liderança", "ChamadoProtocolo" => "Chamado", _ => prop
    };

    private static string Cortar(string? s, int max) => string.IsNullOrEmpty(s) ? "" : s.Length > max ? s[..(max - 1)] + "…" : s;
}
