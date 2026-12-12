namespace InsiMAX.Models;

/// <summary>Chamado externo registrado pela operação (planilha "Chamados").</summary>
public class Chamado
{
    public int Id { get; set; }
    public DateTime Data { get; set; } = DateTime.Today;
    /// <summary>ID do chamado (ex.: S-2503345622).</summary>
    public string Protocolo { get; set; } = "";
    public string CpfCnpj { get; set; } = "";
    /// <summary>COOP_PA (ex.: 3054_01).</summary>
    public string Coop { get; set; } = "";
    public string TipoFluxo { get; set; } = "";
    public string Operador { get; set; } = "";
    /// <summary>Categoria da anotação (texto antes do "&gt;").</summary>
    public string Categoria { get; set; } = "";
    /// <summary>Para quem foi encaminhado / detalhe (texto depois do "&gt;").</summary>
    public string Encaminhado { get; set; } = "";
    public string Anotacoes { get; set; } = "";
    /// <summary>Chamado aberto para o desvio (coluna "CHAMADOS COM DESVIOS").</summary>
    public string ChamadoDesvio { get; set; } = "";
    /// <summary>Chamado encaminhado ao ACT (coluna "CHAMADOS &gt; ACT").</summary>
    public string ChamadoAct { get; set; } = "";
    public string Status { get; set; } = Catalogos.StatusPadrao;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public string CriadoPor { get; set; } = "";
    public DateTime? AtualizadoEm { get; set; }

    public bool TemDesvio => !string.IsNullOrWhiteSpace(ChamadoDesvio);
    public bool TemAct => !string.IsNullOrWhiteSpace(ChamadoAct);
}

/// <summary>Desvio apontado em inspeção (planilha "Inspeções").</summary>
public class Desvio
{
    public int Id { get; set; }
    public DateTime DataInspecao { get; set; } = DateTime.Today;
    /// <summary>Operador externo que encontrou o desvio (2ª coluna INSPETOR).</summary>
    public string Operador { get; set; } = "";
    public string CpfCnpj { get; set; } = "";
    public string Coop { get; set; } = "";
    public string Tipo { get; set; } = "Cooperativa";
    public DateTime? DataExecucao { get; set; }
    /// <summary>INTERNO OU EXTERNO: "Chamados" ou "Externo".</summary>
    public string Origem { get; set; } = "Chamados";
    public string TipoAutorizacao { get; set; } = "";
    public string Colaborador { get; set; } = "";
    public string TipoErro { get; set; } = "";
    public string Descricao { get; set; } = "";
    public bool Desconsiderado { get; set; }
    public string Ajustes { get; set; } = "";
    /// <summary>Inspetor do time do colaborador (1ª coluna INSPETOR).</summary>
    public string InspetorTime { get; set; } = "";
    public string Coordenacao { get; set; } = "";
    public string Lideranca { get; set; } = "";
    public string ChamadoProtocolo { get; set; } = "";
    public string ChaveImportacao { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public string CriadoPor { get; set; } = "";
}

/// <summary>Estrutura de times (aba "Times").</summary>
public class MembroTime
{
    public int Id { get; set; }
    public string Colaborador { get; set; } = "";
    public string Inspetor { get; set; } = "";
    public string Lideranca { get; set; } = "";
    public string Coordenacao { get; set; } = "";
    public string Observacoes { get; set; } = "";
    public bool Ativo { get; set; } = true;
}

public class Usuario
{
    public int Id { get; set; }
    public string Login { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Perfil { get; set; } = Perfis.Operador;
    public string SenhaHash { get; set; } = "";
    public bool Ativo { get; set; } = true;
}

public static class Perfis
{
    public const string Admin = "Admin";
    public const string Operador = "Operador";
    public const string Leitura = "Leitura";
    public static readonly string[] Todos = { Admin, Operador, Leitura };
}

public static class Catalogos
{
    public const string StatusPadrao = "Concluído";

    public static readonly string[] Status = { "Aberto", "Em análise", "Aguardando retorno", "Concluído", "Cancelado" };

    public static readonly string[] TiposFluxo =
    {
        "FONTE_RENDA", "PESSOA", "BEM_NOVO", "RELACIONAMENTO", "ENDERECO",
        "PRODUTOR", "CERTIDAO", "TRIBUTACAO", "PRODUTIVIDADE"
    };

    public static readonly string[] TiposErro = { "Reprovação incorreta", "Aprovação incorreta" };

    public static readonly string[] Origens = { "Chamados", "Externo" };

    public static readonly string[] TiposDesvio = { "Cooperativa", "Central" };

    public static readonly string[] CategoriasSugeridas =
    {
        "Cancelamento", "Devolução correta", "Selo ouro", "Fluxo com erro", "Troca de documento/dados",
        "Data de nascimento", "Fluxo reprovado", "Erro ao aprovar", "Aprovação correta", "Análise de fluxo",
        "Dúvida", "Erro ao encaminhar", "Exclusão bureau", "Instabilidade do sistema", "Aprovação de fluxo",
        "Exclusão de ficha", "Sem CPF", "Aprovação incorreta", "Exclusão de selo", "Selfie", "Erro endereço",
        "Erro plataforma 3.0", "TI"
    };

    public static readonly string[] Meses =
    {
        "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho",
        "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro"
    };

    public static readonly string[] MesesCurtos =
        { "Jan", "Fev", "Mar", "Abr", "Mai", "Jun", "Jul", "Ago", "Set", "Out", "Nov", "Dez" };
}

/// <summary>Evento do histórico de atividades (auditoria).</summary>
public class AuditoriaEvento
{
    public long Id { get; set; }
    public DateTime Quando { get; set; } = DateTime.UtcNow;
    public string Usuario { get; set; } = "";
    public string Acao { get; set; } = "";
    public string Entidade { get; set; } = "";
    public string Referencia { get; set; } = "";
    public string Detalhe { get; set; } = "";
    public string Ip { get; set; } = "";
}

public class FiltroAuditoria
{
    public DateTime? De { get; set; }
    public DateTime? Ate { get; set; }
    public string? Usuario { get; set; }
    public string? Acao { get; set; }
    public string? Busca { get; set; }

    /// <summary>Início (UTC, inclusivo) e fim (UTC, exclusivo) a partir das datas locais.</summary>
    public (DateTime? ini, DateTime? fim) IntervaloUtc() =>
        (De is null ? null : DateTime.SpecifyKind(De.Value.Date, DateTimeKind.Local).ToUniversalTime(),
         Ate is null ? null : DateTime.SpecifyKind(Ate.Value.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime());

    public bool Combina(AuditoriaEvento e)
    {
        var (ini, fim) = IntervaloUtc();
        var q = e.Quando.Kind == DateTimeKind.Utc ? e.Quando : DateTime.SpecifyKind(e.Quando, DateTimeKind.Utc);
        if (ini is not null && q < ini) return false;
        if (fim is not null && q >= fim) return false;
        if (!string.IsNullOrWhiteSpace(Usuario) && !e.Usuario.Equals(Usuario, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrWhiteSpace(Acao) && e.Acao != Acao) return false;
        if (!string.IsNullOrWhiteSpace(Busca))
        {
            var b = Busca.Trim();
            if (!(e.Detalhe.Contains(b, StringComparison.OrdinalIgnoreCase) || e.Referencia.Contains(b, StringComparison.OrdinalIgnoreCase)
                  || e.Entidade.Contains(b, StringComparison.OrdinalIgnoreCase) || e.Usuario.Contains(b, StringComparison.OrdinalIgnoreCase))) return false;
        }
        return true;
    }
}

public record TabelaArmazenamento(string Nome, string Rotulo, long Registros, long Bytes);

public class InfoArmazenamento
{
    public string Provedor { get; set; } = "";
    public long BytesTotal { get; set; }
    public List<TabelaArmazenamento> Tabelas { get; set; } = new();
}
