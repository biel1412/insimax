using System.Globalization;
using InsiMAX.Data;
using InsiMAX.Models;

namespace InsiMAX.Services;

public class RelatorioData
{
    public string Tipo { get; set; } = "geral";
    public string Titulo { get; set; } = "";
    public string Periodo { get; set; } = "";
    public string Filtros { get; set; } = "";
    public string GeradoEm { get; set; } = "";
    public string GeradoPor { get; set; } = "";
    public string NomeArquivo { get; set; } = "";
    public bool MostrarChamados => Tipo is "geral" or "chamados";
    public bool MostrarQualidade => Tipo is "geral" or "qualidade";
    public DashboardData D { get; set; } = new();
    public List<string> Insights { get; set; } = new();
    public List<string> Atencao { get; set; } = new();
    public List<Ponto> ChamadosSemana { get; set; } = new();
}

/// <summary>Transforma os números do período em conhecimento: textos de leitura e pontos de atenção.</summary>
public class RelatorioService
{
    private readonly DashboardService _dash;
    private readonly IDataStore _db;
    private static readonly CultureInfo Br = new("pt-BR");

    public RelatorioService(DashboardService dash, IDataStore db) { _dash = dash; _db = db; }

    public static readonly (string Id, string Nome, string Descricao)[] Tipos =
    {
        ("geral", "Visão geral da operação", "Chamados e qualidade em um só relatório"),
        ("chamados", "Chamados", "Volume, fluxos, anotações, operadores e cooperativas"),
        ("qualidade", "Qualidade (desvios)", "Desvios de inspeção, tipos de erro e colaboradores"),
    };

    public async Task<RelatorioData> MontarAsync(string tipo, DateTime de, DateTime ate, string? operador, string? fluxo, string usuario)
    {
        tipo = Tipos.Any(t => t.Id == tipo) ? tipo : "geral";
        var d = await _dash.MontarAsync(de, ate, operador, fluxo);
        var r = new RelatorioData
        {
            Tipo = tipo,
            D = d,
            Titulo = Tipos.First(t => t.Id == tipo).Nome,
            Periodo = $"{de:dd/MM/yyyy} a {ate:dd/MM/yyyy}",
            GeradoEm = DateTime.Now.ToString("dd/MM/yyyy 'às' HH:mm", Br),
            GeradoPor = usuario,
            NomeArquivo = $"InsiMAX_{tipo}_{de:yyyyMMdd}-{ate:yyyyMMdd}",
        };
        var filtros = new List<string>();
        if (!string.IsNullOrWhiteSpace(operador)) filtros.Add($"Operador: {operador}");
        if (!string.IsNullOrWhiteSpace(fluxo)) filtros.Add($"Fluxo: {fluxo}");
        r.Filtros = filtros.Count == 0 ? "Toda a operação" : string.Join(" · ", filtros);

        // Volume semanal (para o slide de tendência)
        var chamados = (await _db.ListarChamadosAsync(de, ate))
            .Where(c => (string.IsNullOrWhiteSpace(operador) || c.Operador.Equals(operador, StringComparison.OrdinalIgnoreCase))
                     && (string.IsNullOrWhiteSpace(fluxo) || c.TipoFluxo.Equals(fluxo, StringComparison.OrdinalIgnoreCase))).ToList();
        r.ChamadosSemana = chamados.GroupBy(c => c.Data.Date.AddDays(-(((int)c.Data.DayOfWeek + 6) % 7)))
            .OrderBy(g => g.Key).Select(g => new Ponto(g.Key.ToString("dd/MM"), g.Count())).ToList();

        if (r.MostrarChamados) InsightsChamados(r, chamados);
        if (r.MostrarQualidade) InsightsQualidade(r);
        if (r.Atencao.Count == 0) r.Atencao.Add("Nenhum ponto crítico identificado no período com as regras de alerta atuais.");
        return r;
    }

    private static string N(double v) => v.ToString("N0", Br);
    private static string P(double v) => (v * 100).ToString(v * 100 < 10 ? "0.0" : "0", Br) + "%";
    private static double Share(double parte, double total) => total <= 0 ? 0 : parte / total;

    private static void InsightsChamados(RelatorioData r, List<Chamado> chamados)
    {
        var d = r.D;
        if (d.Chamados == 0) { r.Insights.Add("Nenhum chamado registrado no período selecionado."); return; }

        var txt = $"Foram registrados {N(d.Chamados)} chamados no período, média de {d.MediaDiaUtil.ToString("0.0", Br)} por dia útil.";
        if (d.ChamadosAnterior > 0)
        {
            var v = d.Variacao(d.Chamados, d.ChamadosAnterior);
            txt += $" O volume {(v >= 0 ? "subiu" : "caiu")} {P(Math.Abs(v))} em relação ao período anterior ({N(d.ChamadosAnterior)}).";
            if (v > .2) r.Atencao.Add($"O volume de chamados subiu {P(v)} — avaliar a capacidade da equipe e as causas do aumento.");
            if (v < -.2) r.Atencao.Add($"O volume de chamados caiu {P(-v)} — verificar se há registros pendentes ou mudança na demanda.");
        }
        r.Insights.Add(txt);

        var pico = chamados.GroupBy(c => c.Data.Date).OrderByDescending(g => g.Count()).FirstOrDefault();
        if (pico is not null)
            r.Insights.Add($"O dia de maior volume foi {pico.Key.ToString("dd/MM (dddd)", Br)}, com {N(pico.Count())} chamados.");

        var fluxos = d.PorFluxo.Where(p => p.Rotulo != "Outros").ToList();
        if (fluxos.Count > 0)
        {
            var s1 = Share(fluxos[0].Valor, d.Chamados);
            var s3 = Share(fluxos.Take(3).Sum(p => p.Valor), d.Chamados);
            r.Insights.Add($"{fluxos[0].Rotulo} é o fluxo com mais chamados ({P(s1)} do total); os três principais fluxos somam {P(s3)}.");
            if (s1 > .4) r.Atencao.Add($"{fluxos[0].Rotulo} concentra {P(s1)} dos chamados — padronizar orientações desse fluxo pode reduzir a demanda.");
        }

        var cat = d.Categorias.FirstOrDefault();
        if (cat is not null)
            r.Insights.Add($"A anotação mais frequente foi “{cat.Rotulo}”, com {N(cat.Valor)} chamados ({P(Share(cat.Valor, d.Chamados))}).");

        var pDesvio = Share(d.ChamadosComDesvio, d.Chamados);
        r.Insights.Add($"{P(pDesvio)} dos chamados tiveram desvio vinculado e {P(Share(d.ChamadosAct, d.Chamados))} foram encaminhados ao ACT.");
        if (pDesvio > .1) r.Atencao.Add($"{P(pDesvio)} dos chamados tiveram desvio — acima de 10%, vale revisar os casos mais recorrentes.");

        var op = d.Operacao.FirstOrDefault();
        if (op is not null)
            r.Insights.Add($"{d.Operadores} operadores registraram chamados; {op.Nome} respondeu pela maior parte ({P(Share(op.Total, d.Chamados))}).");

        var coop = d.TopCoops.FirstOrDefault();
        if (coop is not null)
            r.Insights.Add($"A cooperativa {coop.Nome} foi a que mais gerou chamados ({N(coop.Total)}), entre {N(d.Cooperativas)} cooperativas atendidas.");
    }

    private static void InsightsQualidade(RelatorioData r)
    {
        var d = r.D;
        if (d.Desvios == 0) { r.Insights.Add("Nenhum desvio de inspeção válido no período."); return; }

        var txt = $"Foram apontados {N(d.Desvios)} desvios válidos nas inspeções" + (d.DesviosDesconsiderados > 0 ? $" ({N(d.DesviosDesconsiderados)} desconsiderados)." : ".");
        if (d.DesviosAnterior > 0)
        {
            var v = d.Variacao(d.Desvios, d.DesviosAnterior);
            txt += $" Em relação ao período anterior, {(v >= 0 ? "um aumento" : "uma redução")} de {P(Math.Abs(v))}.";
            if (v > .2) r.Atencao.Add($"Os desvios aumentaram {P(v)} em relação ao período anterior.");
        }
        r.Insights.Add(txt);

        var rep = Share(d.Reprovacoes, d.Desvios); var apr = Share(d.Aprovacoes, d.Desvios);
        r.Insights.Add($"Reprovação incorreta responde por {P(rep)} dos desvios e aprovação incorreta por {P(apr)}.");
        if (rep > .6) r.Atencao.Add($"Predomínio de reprovações incorretas ({P(rep)}) — revisar com a equipe os critérios de reprovação.");
        if (apr > .5) r.Atencao.Add($"Aprovações incorretas em alta ({P(apr)}) — reforçar as checagens antes de aprovar.");

        var aut = d.DesviosAutorizacao.Where(p => p.Rotulo != "Outros").FirstOrDefault();
        if (aut is not null)
        {
            var s = Share(aut.Valor, d.Desvios);
            r.Insights.Add($"{aut.Rotulo} é a autorização com mais desvios ({N(aut.Valor)}, {P(s)}).");
            if (s > .35) r.Atencao.Add($"Erros concentrados em {aut.Rotulo} ({P(s)}) — considerar orientação ou treinamento específico.");
        }

        var top = d.TopColaboradores.Take(3).ToList();
        if (top.Count > 0)
        {
            r.Insights.Add($"Os colaboradores com mais desvios foram {string.Join(", ", top.Select(t => $"{t.Nome} ({t.Total})"))}, somando {P(Share(top.Sum(t => t.Total), d.Desvios))} do total.");
            var t1 = top[0];
            if (t1.Total >= 5 && Share(t1.Total, d.Desvios) >= .1)
                r.Atencao.Add($"{t1.Nome} concentra {P(Share(t1.Total, d.Desvios))} dos desvios — recomenda-se acompanhamento individual.");
        }

        var coord = d.DesviosCoordenacao.Where(p => p.Rotulo != "Outros" && p.Rotulo != "(não informado)").FirstOrDefault();
        if (coord is not null)
            r.Insights.Add($"A coordenação de {coord.Rotulo} teve o maior número de desvios ({N(coord.Valor)}).");
    }
}
