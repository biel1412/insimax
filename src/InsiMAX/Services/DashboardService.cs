using InsiMAX.Data;
using InsiMAX.Models;

namespace InsiMAX.Services;

public record Ponto(string Rotulo, double Valor);

public record Ranking(string Nome, string Detalhe, int Total, int A, int B);

public class DashboardData
{
    public DateTime De { get; set; }
    public DateTime Ate { get; set; }

    public int Chamados { get; set; }
    public int ChamadosAnterior { get; set; }
    public double MediaDiaUtil { get; set; }
    public int ChamadosComDesvio { get; set; }
    public int ChamadosAct { get; set; }
    public int Desvios { get; set; }
    public int DesviosAnterior { get; set; }
    public int DesviosDesconsiderados { get; set; }
    public int Reprovacoes { get; set; }
    public int Aprovacoes { get; set; }
    public int Operadores { get; set; }
    public int Cooperativas { get; set; }

    public List<Ponto> ChamadosMes { get; set; } = new();
    public List<Ponto> ChamadosDia { get; set; } = new();
    public List<Ponto> PorFluxo { get; set; } = new();
    public List<Ponto> PorOperador { get; set; } = new();
    public List<Ponto> Categorias { get; set; } = new();
    public List<string> DesviosMesRotulos { get; set; } = new();
    public List<int> DesviosMesReprovacao { get; set; } = new();
    public List<int> DesviosMesAprovacao { get; set; } = new();
    public List<Ponto> DesviosCoordenacao { get; set; } = new();
    public List<Ponto> DesviosAutorizacao { get; set; } = new();
    public List<Ranking> TopColaboradores { get; set; } = new();
    public List<Ranking> TopCoops { get; set; } = new();
    public List<Ranking> Operacao { get; set; } = new();

    public double Variacao(int atual, int anterior) => anterior == 0 ? 0 : (double)(atual - anterior) / anterior;
}

public class DashboardService
{
    private readonly IDataStore _db;
    public DashboardService(IDataStore db) => _db = db;

    public async Task<DashboardData> MontarAsync(DateTime de, DateTime ate, string? operador, string? fluxo)
    {
        de = de.Date; ate = ate.Date;
        var dias = (ate - de).Days + 1;
        var deAnt = de.AddDays(-dias); var ateAnt = de.AddDays(-1);

        var todosCh = await _db.ListarChamadosAsync(deAnt, ate);
        var todosDv = await _db.ListarDesviosAsync(deAnt, ate);

        bool Op(string v) => string.IsNullOrWhiteSpace(operador) || v.Equals(operador, StringComparison.OrdinalIgnoreCase);
        bool Fl(string v) => string.IsNullOrWhiteSpace(fluxo) || v.Equals(fluxo, StringComparison.OrdinalIgnoreCase);

        var ch = todosCh.Where(c => c.Data >= de && c.Data <= ate && Op(c.Operador) && Fl(c.TipoFluxo)).ToList();
        var chAnt = todosCh.Where(c => c.Data >= deAnt && c.Data <= ateAnt && Op(c.Operador) && Fl(c.TipoFluxo)).ToList();
        var dvTodos = todosDv.Where(d => d.DataInspecao >= de && d.DataInspecao <= ate && Op(d.Operador) && Fl(d.TipoAutorizacao)).ToList();
        var dv = dvTodos.Where(d => !d.Desconsiderado).ToList();
        var dvAnt = todosDv.Where(d => d.DataInspecao >= deAnt && d.DataInspecao <= ateAnt && !d.Desconsiderado && Op(d.Operador) && Fl(d.TipoAutorizacao)).ToList();

        var hoje = DateTime.Today;
        var fimUtil = ate > hoje ? hoje : ate;
        var r = new DashboardData
        {
            De = de, Ate = ate,
            Chamados = ch.Count,
            ChamadosAnterior = chAnt.Count,
            MediaDiaUtil = Math.Round((double)ch.Count / Formatos.DiasUteis(de, fimUtil < de ? de : fimUtil), 1),
            ChamadosComDesvio = ch.Count(c => c.TemDesvio),
            ChamadosAct = ch.Count(c => c.TemAct),
            Desvios = dv.Count,
            DesviosAnterior = dvAnt.Count,
            DesviosDesconsiderados = dvTodos.Count - dv.Count,
            Reprovacoes = dv.Count(d => d.TipoErro.StartsWith("Reprov")),
            Aprovacoes = dv.Count(d => d.TipoErro.StartsWith("Aprov")),
            Operadores = ch.Select(c => c.Operador).Where(o => o.Length > 0).Distinct().Count(),
            Cooperativas = ch.Select(c => c.Coop).Where(o => o.Length > 0).Distinct().Count(),
        };

        // Meses do período (inclui meses sem registro para não "pular" barras)
        var meses = new List<DateTime>();
        for (var m = new DateTime(de.Year, de.Month, 1); m <= ate; m = m.AddMonths(1)) meses.Add(m);
        var multiAno = meses.Select(m => m.Year).Distinct().Count() > 1;
        string Rot(DateTime m) => multiAno ? $"{Catalogos.MesesCurtos[m.Month - 1]}/{m:yy}" : Catalogos.MesesCurtos[m.Month - 1];

        var chMes = ch.GroupBy(c => new DateTime(c.Data.Year, c.Data.Month, 1)).ToDictionary(g => g.Key, g => g.Count());
        r.ChamadosMes = meses.Select(m => new Ponto(Rot(m), chMes.GetValueOrDefault(m))).ToList();

        // Ritmo diário: últimos 45 dias corridos do período (só dias úteis ou com registro)
        var inicioDia = ate.AddDays(-44) < de ? de : ate.AddDays(-44);
        var chDia = ch.Where(c => c.Data >= inicioDia).GroupBy(c => c.Data.Date).ToDictionary(g => g.Key, g => g.Count());
        for (var d = inicioDia; d <= ate && d <= hoje; d = d.AddDays(1))
            if (d.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday || chDia.ContainsKey(d))
                r.ChamadosDia.Add(new Ponto(d.ToString("dd/MM"), chDia.GetValueOrDefault(d)));

        r.PorFluxo = Top(ch, c => c.TipoFluxo, 9);
        r.PorOperador = Top(ch, c => c.Operador, 10);
        r.Categorias = Top(ch.Where(c => c.Categoria.Length > 0), c => c.Categoria, 10, normalizar: true).Where(p => p.Rotulo != "Outros").ToList();

        var dvMes = dv.GroupBy(d => new DateTime(d.DataInspecao.Year, d.DataInspecao.Month, 1)).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var m in meses)
        {
            r.DesviosMesRotulos.Add(Rot(m));
            var l = dvMes.GetValueOrDefault(m) ?? new List<Desvio>();
            r.DesviosMesReprovacao.Add(l.Count(d => d.TipoErro.StartsWith("Reprov")));
            r.DesviosMesAprovacao.Add(l.Count(d => d.TipoErro.StartsWith("Aprov")));
        }

        r.DesviosCoordenacao = Top(dv, d => d.Coordenacao, 8);
        r.DesviosAutorizacao = Top(dv, d => d.TipoAutorizacao, 9);

        r.TopColaboradores = dv.Where(d => d.Colaborador.Length > 0)
            .GroupBy(d => d.Colaborador.ToLowerInvariant())
            .Select(g => new Ranking(g.Key, g.First().Lideranca, g.Count(), g.Count(d => d.TipoErro.StartsWith("Reprov")), g.Count(d => d.TipoErro.StartsWith("Aprov"))))
            .OrderByDescending(x => x.Total).Take(8).ToList();

        var dvPorCoop = dv.GroupBy(d => d.Coop.Trim()).ToDictionary(g => g.Key, g => g.Count());
        r.TopCoops = ch.Where(c => c.Coop.Length > 0).GroupBy(c => c.Coop.Trim())
            .Select(g => new Ranking(g.Key, "", g.Count(), dvPorCoop.GetValueOrDefault(g.Key), g.Count(c => c.TemDesvio)))
            .OrderByDescending(x => x.Total).Take(8).ToList();

        var dvPorOp = dv.GroupBy(d => d.Operador.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.Count());
        r.Operacao = ch.Where(c => c.Operador.Length > 0).GroupBy(c => c.Operador.ToLowerInvariant())
            .Select(g => new Ranking(g.Key, "", g.Count(), dvPorOp.GetValueOrDefault(g.Key), g.Select(c => c.Data.Date).Distinct().Count()))
            .OrderByDescending(x => x.Total).ToList();

        return r;
    }

    private static List<Ponto> Top<T>(IEnumerable<T> itens, Func<T, string> chave, int n, bool normalizar = false)
    {
        var grupos = itens
            .GroupBy(i => { var k = chave(i).Trim(); return normalizar ? System.Text.RegularExpressions.Regex.Replace(ImportService.SemAcento(k).ToLowerInvariant(), @"s\b|[^a-z0-9 ]", "") : k.ToLowerInvariant(); })
            .Select(g => (Rotulo: chave(g.First()).Trim(), Total: g.Count()))
            .Select(g => (Rotulo: g.Rotulo.Length == 0 ? "(não informado)" : g.Rotulo, g.Total))
            .OrderByDescending(g => g.Total).ToList();
        var top = grupos.Take(n).Select(g => new Ponto(g.Rotulo, g.Total)).ToList();
        var resto = grupos.Skip(n).Sum(g => g.Total);
        if (resto > 0) top.Add(new Ponto("Outros", resto));
        return top;
    }
}
