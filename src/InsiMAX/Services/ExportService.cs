using InsiMAX.Models;
using E = InsiMAX.Services.XlsxWriter.Estilo;

namespace InsiMAX.Services;

/// <summary>Monta os arquivos Excel organizados: Resumo + base completa + uma aba por mês.</summary>
public static class ExportService
{
    private const string Azul = "257DE0";
    private const string Marinho = "0F1B33";

    public static byte[] Chamados(IReadOnlyList<Chamado> itens, string filtro, string usuario)
    {
        var x = new XlsxWriter();
        var lista = itens.OrderBy(c => c.Data).ThenBy(c => c.Id).ToList();

        // ---------------- Resumo
        var r = x.NovaAba("Resumo");
        r.Grade = false; r.CorAba = Marinho;
        r.Largura(1, 2).Largura(2, 30).Largura(3, 14).Largura(4, 12).Largura(5, 4).Largura(6, 30).Largura(7, 14).Largura(8, 12);
        Cabecalho(r, "Relatório de Chamados", filtro, usuario);

        var total = lista.Count;
        var comDesvio = lista.Count(c => c.TemDesvio);
        var act = lista.Count(c => c.TemAct);
        var dias = lista.Select(c => c.Data.Date).Distinct().Count();
        Kpi(r, 6, 2, "Chamados", total);
        Kpi(r, 6, 3, "Dias com registro", dias);
        Kpi(r, 6, 4, "Média / dia", dias == 0 ? 0 : Math.Round((double)total / dias, 1));
        Kpi(r, 6, 6, "Com desvio", comDesvio);
        Kpi(r, 6, 7, "Encaminhados ACT", act);
        Kpi(r, 6, 8, "% com desvio", total == 0 ? 0 : (double)comDesvio / total, pct: true);

        var linha = 10;
        r.Set(linha, 2, "Chamados por mês", E.Secao); r.Set(linha, 3, null, E.Secao); r.Set(linha, 4, null, E.Secao);
        r.Set(linha, 6, "Chamados por tipo de fluxo", E.Secao); r.Set(linha, 7, null, E.Secao); r.Set(linha, 8, null, E.Secao);
        var porMes = lista.GroupBy(c => new DateTime(c.Data.Year, c.Data.Month, 1)).OrderBy(g => g.Key)
            .Select(g => new object?[] { $"{Catalogos.Meses[g.Key.Month - 1]}/{g.Key.Year}", g.Count(), new XlsxWriter.Percent(total == 0 ? 0 : (double)g.Count() / total) });
        var fimA = r.Tabela(linha + 1, 2, new[] { "Mês", "Chamados", "% do total" }, porMes);
        var porFluxo = Agrupar(lista, c => c.TipoFluxo, total);
        var fimB = r.Tabela(linha + 1, 6, new[] { "Tipo de fluxo", "Chamados", "% do total" }, porFluxo);

        linha = Math.Max(fimA, fimB) + 2;
        r.Set(linha, 2, "Chamados por operador", E.Secao); r.Set(linha, 3, null, E.Secao); r.Set(linha, 4, null, E.Secao);
        r.Set(linha, 6, "Principais anotações", E.Secao); r.Set(linha, 7, null, E.Secao); r.Set(linha, 8, null, E.Secao);
        fimA = r.Tabela(linha + 1, 2, new[] { "Operador", "Chamados", "% do total" }, Agrupar(lista, c => c.Operador, total));
        fimB = r.Tabela(linha + 1, 6, new[] { "Categoria", "Chamados", "% do total" },
            Agrupar(lista.Where(c => c.Categoria.Length > 0), c => c.Categoria, total).Take(15));

        linha = Math.Max(fimA, fimB) + 2;
        r.Set(linha, 2, "Status", E.Secao); r.Set(linha, 3, null, E.Secao); r.Set(linha, 4, null, E.Secao);
        r.Tabela(linha + 1, 2, new[] { "Status", "Chamados", "% do total" }, Agrupar(lista, c => c.Status, total));

        // ---------------- Base completa
        var cols = new[] { "Data", "ID do chamado", "CPF/CNPJ", "COOP_PA", "Tipo de fluxo", "Operador", "Categoria", "Encaminhado / detalhe", "Anotações", "Chamado com desvio", "Chamado > ACT", "Status", "Registrado por" };
        double[] larg = { 12, 17, 20, 11, 17, 20, 26, 22, 40, 20, 18, 14, 18 };
        object?[] Row(Chamado c) => new object?[] { c.Data, c.Protocolo, c.CpfCnpj, c.Coop, c.TipoFluxo, c.Operador, c.Categoria, c.Encaminhado, c.Anotacoes, c.ChamadoDesvio, c.ChamadoAct, c.Status, c.CriadoPor };

        var b = x.NovaAba("Chamados");
        b.CorAba = Azul;
        for (var i = 0; i < larg.Length; i++) b.Largura(i + 1, larg[i]);
        b.Altura(1, 22);
        b.Tabela(1, 1, cols, lista.Select(Row), filtro: true, quebra: new HashSet<int> { 8 });
        b.CongelarLinhas = 1;

        // ---------------- Uma aba por mês (como na planilha original)
        foreach (var g in lista.GroupBy(c => new DateTime(c.Data.Year, c.Data.Month, 1)).OrderBy(g => g.Key))
        {
            var multiAno = lista.Select(c => c.Data.Year).Distinct().Count() > 1;
            var m = x.NovaAba(multiAno ? $"{Catalogos.Meses[g.Key.Month - 1]} {g.Key.Year}" : Catalogos.Meses[g.Key.Month - 1]);
            for (var i = 0; i < larg.Length; i++) m.Largura(i + 1, larg[i]);
            m.Altura(1, 22);
            m.Tabela(1, 1, cols, g.Select(Row), filtro: true, quebra: new HashSet<int> { 8 });
            m.CongelarLinhas = 1;
        }
        return x.Gerar();
    }

    public static byte[] Desvios(IReadOnlyList<Desvio> itens, string filtro, string usuario)
    {
        var x = new XlsxWriter();
        var lista = itens.OrderBy(d => d.DataInspecao).ThenBy(d => d.Id).ToList();
        var validos = lista.Where(d => !d.Desconsiderado).ToList();

        var r = x.NovaAba("Resumo");
        r.Grade = false; r.CorAba = Marinho;
        r.Largura(1, 2).Largura(2, 30).Largura(3, 14).Largura(4, 12).Largura(5, 4).Largura(6, 30).Largura(7, 14).Largura(8, 12);
        Cabecalho(r, "Relatório de Desvios (Inspeções)", filtro, usuario);

        var total = lista.Count;
        var repr = validos.Count(d => d.TipoErro.StartsWith("Reprov"));
        Kpi(r, 6, 2, "Desvios apontados", total);
        Kpi(r, 6, 3, "Válidos", validos.Count);
        Kpi(r, 6, 4, "Desconsiderados", total - validos.Count);
        Kpi(r, 6, 6, "Reprovação incorreta", repr);
        Kpi(r, 6, 7, "Aprovação incorreta", validos.Count - repr);
        Kpi(r, 6, 8, "Colaboradores", validos.Select(d => d.Colaborador).Distinct().Count());

        var linha = 10;
        var tv = validos.Count;
        Secao(r, linha, 2, "Desvios válidos por mês"); Secao(r, linha, 6, "Por tipo de autorização");
        var porMes = validos.GroupBy(d => new DateTime(d.DataInspecao.Year, d.DataInspecao.Month, 1)).OrderBy(g => g.Key)
            .Select(g => new object?[] { $"{Catalogos.Meses[g.Key.Month - 1]}/{g.Key.Year}", g.Count(), new XlsxWriter.Percent(tv == 0 ? 0 : (double)g.Count() / tv) });
        var fimA = r.Tabela(linha + 1, 2, new[] { "Mês", "Desvios", "% do total" }, porMes);
        var fimB = r.Tabela(linha + 1, 6, new[] { "Autorização", "Desvios", "% do total" }, Agrupar(validos, d => d.TipoAutorizacao, tv));

        linha = Math.Max(fimA, fimB) + 2;
        Secao(r, linha, 2, "Por coordenação"); Secao(r, linha, 6, "Por liderança");
        fimA = r.Tabela(linha + 1, 2, new[] { "Coordenação", "Desvios", "% do total" }, Agrupar(validos, d => d.Coordenacao, tv));
        fimB = r.Tabela(linha + 1, 6, new[] { "Liderança", "Desvios", "% do total" }, Agrupar(validos, d => d.Lideranca, tv));

        linha = Math.Max(fimA, fimB) + 2;
        Secao(r, linha, 2, "Colaboradores com mais desvios"); Secao(r, linha, 6, "Desvios por operador (inspetor)");
        fimA = r.Tabela(linha + 1, 2, new[] { "Colaborador", "Desvios", "% do total" }, Agrupar(validos, d => d.Colaborador, tv).Take(20));
        fimB = r.Tabela(linha + 1, 6, new[] { "Operador", "Desvios", "% do total" }, Agrupar(validos, d => d.Operador, tv));

        var cols = new[] { "Data inspeção", "Operador", "CPF/CNPJ", "COOP", "Tipo", "Data execução", "Origem", "Tipo de autorização", "Colaborador", "Inspetor do time", "Liderança", "Coordenação", "Tipo de erro", "Descrição", "Desconsiderado", "Ajustes", "Chamado" };
        double[] larg = { 13, 20, 20, 10, 13, 13, 11, 20, 22, 20, 18, 18, 20, 60, 14, 18, 17 };
        object?[] Row(Desvio d) => new object?[] { d.DataInspecao, d.Operador, d.CpfCnpj, d.Coop, d.Tipo, d.DataExecucao, d.Origem, d.TipoAutorizacao, d.Colaborador, d.InspetorTime, d.Lideranca, d.Coordenacao, d.TipoErro, d.Descricao, d.Desconsiderado, d.Ajustes, d.ChamadoProtocolo };

        var b = x.NovaAba("Desvios");
        b.CorAba = Azul;
        for (var i = 0; i < larg.Length; i++) b.Largura(i + 1, larg[i]);
        b.Altura(1, 22);
        b.Tabela(1, 1, cols, lista.Select(Row), filtro: true, quebra: new HashSet<int> { 13 });
        b.CongelarLinhas = 1;

        var multiAno = lista.Select(d => d.DataInspecao.Year).Distinct().Count() > 1;
        foreach (var g in lista.GroupBy(d => new DateTime(d.DataInspecao.Year, d.DataInspecao.Month, 1)).OrderBy(g => g.Key))
        {
            var m = x.NovaAba(multiAno ? $"{Catalogos.Meses[g.Key.Month - 1]} {g.Key.Year}" : Catalogos.Meses[g.Key.Month - 1]);
            for (var i = 0; i < larg.Length; i++) m.Largura(i + 1, larg[i]);
            m.Altura(1, 22);
            m.Tabela(1, 1, cols, g.Select(Row), filtro: true, quebra: new HashSet<int> { 13 });
            m.CongelarLinhas = 1;
        }

        return x.Gerar();
    }

    public static byte[] Time(IReadOnlyList<MembroTime> membros)
    {
        var x = new XlsxWriter();
        var t = x.NovaAba("Times");
        t.Largura(1, 24).Largura(2, 22).Largura(3, 22).Largura(4, 22).Largura(5, 12).Largura(6, 30);
        t.Tabela(1, 1, new[] { "Colaborador", "Inspetor", "Liderança", "Coordenação", "Ativo", "Observações" },
            membros.OrderBy(m => m.Coordenacao).ThenBy(m => m.Lideranca).ThenBy(m => m.Colaborador)
                .Select(m => new object?[] { m.Colaborador, m.Inspetor, m.Lideranca, m.Coordenacao, m.Ativo, m.Observacoes }), filtro: true);
        t.CongelarLinhas = 1;
        return x.Gerar();
    }

    // ------------------------------------------------------------------ helpers
    private static void Cabecalho(XlsxWriter.Planilha r, string titulo, string filtro, string usuario)
    {
        r.Altura(2, 30);
        r.Set(2, 2, "InsiMAX · " + titulo, E.Titulo);
        r.Set(3, 2, $"Filtro: {filtro}", E.Subtitulo);
        r.Set(4, 2, $"Gerado em {DateTime.UtcNow.AddHours(-3):dd/MM/yyyy HH:mm} por {usuario}", E.Subtitulo);
    }

    private static void Kpi(XlsxWriter.Planilha r, int linha, int col, string rotulo, double valor, bool pct = false)
    {
        r.Set(linha, col, rotulo, E.KpiRotulo);
        r.Set(linha + 1, col, valor, pct ? E.Percentual : E.Kpi);
        r.Altura(linha + 1, 30);
    }

    private static void Secao(XlsxWriter.Planilha r, int linha, int col, string titulo)
    {
        r.Set(linha, col, titulo, E.Secao); r.Set(linha, col + 1, null, E.Secao); r.Set(linha, col + 2, null, E.Secao);
    }

    private static IEnumerable<object?[]> Agrupar<T>(IEnumerable<T> itens, Func<T, string> chave, int total) =>
        itens.GroupBy(i => string.IsNullOrWhiteSpace(chave(i)) ? "(não informado)" : chave(i), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => new object?[] { g.Key, g.Count(), new XlsxWriter.Percent(total == 0 ? 0 : (double)g.Count() / total) });
}
