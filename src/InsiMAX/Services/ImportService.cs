using System.Globalization;
using System.Text;
using InsiMAX.Data;
using InsiMAX.Models;

namespace InsiMAX.Services;

/// <summary>
/// Importa as planilhas atuais da operação:
///  • "Chamados" — abas mensais com DATA | ID DO CHAMADO | CPF/CNPJ | COOP_PA | TIPO DE FLUXO | OPERADOR | ANOTAÇÕES | CHAMADOS COM DESVIOS | CHAMADOS &gt; ACT
///  • "Inspeções" — abas mensais com INSPETOR | COORDENACAO | LIDERANCA | DATA DA INSPECAO | INSPETOR | CPF/CNPJ | COOP | TIPO | ... e a aba "Times"
/// O formato é detectado pelo cabeçalho, então o mesmo arquivo pode conter os dois.
/// </summary>
public class ImportService
{
    private readonly IDataStore _db;
    public ImportService(IDataStore db) => _db = db;

    public class Resultado
    {
        public int ChamadosLidos, ChamadosNovos, ChamadosDuplicados;
        public int DesviosLidos, DesviosNovos, DesviosDuplicados;
        public int MembrosTime;
        public List<string> Abas = new();
        public List<string> Avisos = new();
        public bool Vazio => ChamadosLidos + DesviosLidos + MembrosTime == 0;
    }

    public async Task<Resultado> ImportarAsync(Stream arquivo, string usuario)
    {
        var res = new Resultado();
        List<XlsxReader.Aba> abas;
        try { abas = XlsxReader.Ler(arquivo); }
        catch (Exception ex) { res.Avisos.Add("Não foi possível ler o arquivo: " + ex.Message); return res; }

        var chamados = new List<Chamado>();
        var desvios = new List<Desvio>();
        var time = new List<MembroTime>();

        foreach (var aba in abas)
        {
            var (hdrIdx, hdr) = AcharCabecalho(aba.Linhas);
            if (hdr is null) continue;

            if (hdr.ContainsKey("ID DO CHAMADO"))
            {
                var antes = chamados.Count;
                LerChamados(aba, hdrIdx, hdr, chamados, usuario);
                res.Abas.Add($"{aba.Nome}: {chamados.Count - antes} chamados");
            }
            else if (hdr.ContainsKey("TIPO DE ERRO"))
            {
                var antes = desvios.Count;
                LerDesvios(aba, hdrIdx, hdr, desvios, usuario);
                res.Abas.Add($"{aba.Nome}: {desvios.Count - antes} desvios");
            }
            else if (hdr.ContainsKey("COLABORADOR") && hdr.ContainsKey("LIDERANCA") && hdr.ContainsKey("COORDENACAO"))
            {
                LerTime(aba, hdrIdx, hdr, time);
                res.Abas.Add($"{aba.Nome}: {time.Count} membros de time");
            }
        }

        // Time primeiro: completa a hierarquia dos desvios
        if (time.Count > 0)
        {
            foreach (var m in time.GroupBy(t => t.Colaborador, StringComparer.OrdinalIgnoreCase).Select(g => g.Last()))
                await _db.SalvarMembroAsync(m);
            res.MembrosTime = time.Count;
        }

        res.ChamadosLidos = chamados.Count;
        if (chamados.Count > 0)
        {
            var existentes = await _db.ChavesChamadosAsync();
            var novos = new List<Chamado>();
            foreach (var c in chamados)
                if (existentes.Add(ChavesDuplicidade.Chamado(c))) novos.Add(c);
            res.ChamadosDuplicados = chamados.Count - novos.Count;
            if (novos.Count > 0) res.ChamadosNovos = await _db.InserirChamadosAsync(novos);
        }

        res.DesviosLidos = desvios.Count;
        if (desvios.Count > 0)
        {
            var mapa = (await _db.ListarTimeAsync()).GroupBy(m => m.Colaborador.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
            var existentes = await _db.ChavesDesviosAsync();
            var novos = new List<Desvio>();
            foreach (var d in desvios)
            {
                if (mapa.TryGetValue(d.Colaborador.ToLowerInvariant(), out var m))
                {
                    if (string.IsNullOrWhiteSpace(d.InspetorTime)) d.InspetorTime = m.Inspetor;
                    if (string.IsNullOrWhiteSpace(d.Lideranca)) d.Lideranca = m.Lideranca;
                    if (string.IsNullOrWhiteSpace(d.Coordenacao)) d.Coordenacao = m.Coordenacao;
                }
                d.ChaveImportacao = ChavesDuplicidade.Desvio(d);
                if (existentes.Add(d.ChaveImportacao)) novos.Add(d);
            }
            res.DesviosDuplicados = desvios.Count - novos.Count;
            if (novos.Count > 0) res.DesviosNovos = await _db.InserirDesviosAsync(novos);
        }

        if (res.Vazio) res.Avisos.Add("Nenhuma aba reconhecida. O arquivo precisa ter o cabeçalho de Chamados (ID DO CHAMADO) ou de Inspeções (TIPO DE ERRO).");
        return res;
    }

    // ------------------------------------------------------------------ parsers

    private static void LerChamados(XlsxReader.Aba aba, int hdrIdx, Dictionary<string, int> h, List<Chamado> destino, string usuario)
    {
        DateTime? dataAtual = null;
        for (var i = hdrIdx + 1; i < aba.Linhas.Count; i++)
        {
            var r = aba.Linhas[i];
            var data = Data(Cel(r, h, "DATA"));
            if (data is not null) dataAtual = data;
            var protocolo = Txt(Cel(r, h, "ID DO CHAMADO"));
            if (string.IsNullOrEmpty(protocolo) || dataAtual is null) continue;

            var anot = Txt(Cel(r, h, "ANOTACOES"));
            var (cat, enc) = DividirAnotacao(anot);
            destino.Add(new Chamado
            {
                Data = dataAtual.Value.Date,
                Protocolo = protocolo.ToUpperInvariant(),
                CpfCnpj = Formatos.Documento(Txt(Cel(r, h, "CPF/CNPJ"))),
                Coop = Txt(Cel(r, h, "COOP_PA")),
                TipoFluxo = Txt(Cel(r, h, "TIPO DE FLUXO")).ToUpperInvariant(),
                Operador = Txt(Cel(r, h, "OPERADOR")).ToLowerInvariant(),
                Anotacoes = anot,
                Categoria = cat,
                Encaminhado = enc,
                ChamadoDesvio = Txt(Cel(r, h, "CHAMADOS COM DESVIOS")),
                ChamadoAct = Txt(Cel(r, h, "CHAMADOS > ACT")),
                Status = Catalogos.StatusPadrao,
                CriadoPor = usuario,
                CriadoEm = DateTime.UtcNow
            });
        }
    }

    private static void LerDesvios(XlsxReader.Aba aba, int hdrIdx, Dictionary<string, int> h, List<Desvio> destino, string usuario)
    {
        // Há duas colunas "INSPETOR": a 1ª é o inspetor do time, a 2ª é o operador que apontou o desvio.
        for (var i = hdrIdx + 1; i < aba.Linhas.Count; i++)
        {
            var r = aba.Linhas[i];
            var dataInsp = Data(Cel(r, h, "DATA DA INSPECAO"));
            var colaborador = Txt(Cel(r, h, "COLABORADOR"));
            var operador = Txt(Cel(r, h, "INSPETOR#2"));
            if (dataInsp is null || (string.IsNullOrEmpty(colaborador) && string.IsNullOrEmpty(operador))) continue;

            var descons = Txt(Cel(r, h, "DESVIO DESCONSIDERADO"));
            destino.Add(new Desvio
            {
                InspetorTime = Txt(Cel(r, h, "INSPETOR")).ToLowerInvariant(),
                Coordenacao = Txt(Cel(r, h, "COORDENACAO")).ToLowerInvariant(),
                Lideranca = Txt(Cel(r, h, "LIDERANCA")).ToLowerInvariant(),
                DataInspecao = dataInsp.Value.Date,
                Operador = operador.ToLowerInvariant(),
                CpfCnpj = Formatos.Documento(Txt(Cel(r, h, "CPF/CNPJ"))),
                Coop = Txt(Cel(r, h, "COOP")),
                Tipo = Txt(Cel(r, h, "TIPO")) is { Length: > 0 } t ? t : "Cooperativa",
                DataExecucao = Data(Cel(r, h, "DATA DE EXECUCAO"))?.Date,
                Origem = NormalizarOrigem(Txt(Cel(r, h, "INTERNO OU EXTERNO"))),
                TipoAutorizacao = Txt(Cel(r, h, "TIPO DE AUTORIZACAO")).ToUpperInvariant(),
                Colaborador = colaborador.ToLowerInvariant(),
                TipoErro = NormalizarErro(Txt(Cel(r, h, "TIPO DE ERRO"))),
                Descricao = Txt(Cel(r, h, "DESCRICAO")),
                Desconsiderado = SemAcento(descons).StartsWith("SIM", StringComparison.OrdinalIgnoreCase),
                Ajustes = Txt(Cel(r, h, "AJUSTES / SEM AJUSTES")),
                CriadoPor = usuario,
                CriadoEm = DateTime.UtcNow
            });
        }
    }

    private static void LerTime(XlsxReader.Aba aba, int hdrIdx, Dictionary<string, int> h, List<MembroTime> destino)
    {
        for (var i = hdrIdx + 1; i < aba.Linhas.Count; i++)
        {
            var r = aba.Linhas[i];
            var colab = Txt(Cel(r, h, "COLABORADOR"));
            if (string.IsNullOrEmpty(colab)) continue;
            var obs = Txt(Cel(r, h, "OBSERVACOES"));
            destino.Add(new MembroTime
            {
                Colaborador = colab.ToLowerInvariant(),
                Inspetor = Txt(Cel(r, h, "INSPETOR")).ToLowerInvariant(),
                Lideranca = Txt(Cel(r, h, "LIDERANCA")).ToLowerInvariant(),
                Coordenacao = Txt(Cel(r, h, "COORDENACAO")).ToLowerInvariant(),
                Observacoes = obs,
                Ativo = !SemAcento(obs).ToLowerInvariant().Contains("deslig")
            });
        }
    }

    // ------------------------------------------------------------------ helpers

    private static (int, Dictionary<string, int>?) AcharCabecalho(List<object?[]> linhas)
    {
        for (var i = 0; i < Math.Min(6, linhas.Count); i++)
        {
            var map = new Dictionary<string, int>();
            for (var c = 0; c < linhas[i].Length; c++)
            {
                var k = SemAcento(Txt(linhas[i][c])).ToUpperInvariant();
                if (k.Length == 0) continue;
                if (map.ContainsKey(k)) { var n = 2; while (map.ContainsKey($"{k}#{n}")) n++; map[$"{k}#{n}"] = c; }
                else map[k] = c;
            }
            if (map.ContainsKey("ID DO CHAMADO") || map.ContainsKey("TIPO DE ERRO") || (map.ContainsKey("COLABORADOR") && map.ContainsKey("LIDERANCA")))
                return (i, map);
        }
        return (-1, null);
    }

    private static object? Cel(object?[] r, Dictionary<string, int> h, string col) =>
        h.TryGetValue(col, out var i) && i < r.Length ? r[i] : null;

    private static string Txt(object? v) => v switch
    {
        null => "",
        string s => s.Replace('\t', ' ').Replace(' ', ' ').Trim(),
        double d => d == Math.Floor(d) ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString(CultureInfo.InvariantCulture),
        DateTime dt => dt.ToString("dd/MM/yyyy"),
        _ => v.ToString()?.Trim() ?? ""
    };

    private static DateTime? Data(object? v)
    {
        switch (v)
        {
            case DateTime dt: return dt;
            case double d when d > 30000 && d < 80000: return DateTime.FromOADate(d);
            case string s when DateTime.TryParse(s.Trim(), new CultureInfo("pt-BR"), DateTimeStyles.None, out var p): return p;
            default: return null;
        }
    }

    private static int? MesDaAba(string nome)
    {
        var n = SemAcento(nome).ToLowerInvariant();
        for (var i = 0; i < 12; i++)
            if (n.StartsWith(SemAcento(Catalogos.Meses[i]).ToLowerInvariant()[..3])) return i + 1;
        return null;
    }

    public static (string categoria, string encaminhado) DividirAnotacao(string anot)
    {
        if (string.IsNullOrWhiteSpace(anot)) return ("", "");
        var partes = anot.Split('>', 2);
        var cat = partes[0].Trim();
        if (cat.Length > 0) cat = char.ToUpper(cat[0], new CultureInfo("pt-BR")) + cat[1..];
        if (cat.Length > 80) cat = cat[..80];
        return (cat, partes.Length > 1 ? partes[1].Trim() : "");
    }

    private static string NormalizarErro(string s)
    {
        var n = SemAcento(s).ToLowerInvariant();
        if (n.StartsWith("reprov")) return "Reprovação incorreta";
        if (n.StartsWith("aprov")) return "Aprovação incorreta";
        return s;
    }

    private static string NormalizarOrigem(string s)
    {
        var n = SemAcento(s).ToLowerInvariant();
        if (n.StartsWith("extern")) return "Externo";
        if (n.StartsWith("chamad") || n.StartsWith("intern")) return "Chamados";
        return s;
    }

    public static string SemAcento(string s)
    {
        var norm = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(norm.Length);
        foreach (var ch in norm)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
