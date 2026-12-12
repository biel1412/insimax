using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace InsiMAX.Services;

/// <summary>
/// Gerador .xlsx sem dependências, com estilos prontos (cabeçalho, datas, títulos, %),
/// filtros automáticos, painéis congelados e larguras de coluna.
/// </summary>
public class XlsxWriter
{
    public enum Estilo
    {
        Normal = 0, Cabecalho = 1, Data = 2, Titulo = 3, Subtitulo = 4, Kpi = 5, Percentual = 6,
        Quebra = 7, Secao = 8, Inteiro = 9, Destaque = 10, KpiRotulo = 11, LinhaZebra = 12, DataZebra = 13
    }

    public record Celula(object? Valor, Estilo Estilo = Estilo.Normal);

    public class Planilha
    {
        public string Nome { get; }
        internal readonly SortedDictionary<int, SortedDictionary<int, Celula>> Linhas = new();
        internal readonly Dictionary<int, double> Larguras = new();
        internal readonly List<string> Mescladas = new();
        internal readonly Dictionary<int, double> Alturas = new();
        public string? AutoFiltro { get; set; }
        public int CongelarLinhas { get; set; }
        public bool Grade { get; set; } = true;
        public string? CorAba { get; set; }

        public Planilha(string nome) => Nome = nome;

        public Planilha Set(int linha, int coluna, object? valor, Estilo estilo = Estilo.Normal)
        {
            if (!Linhas.TryGetValue(linha, out var row)) Linhas[linha] = row = new();
            row[coluna] = new Celula(valor, estilo);
            return this;
        }

        public Planilha Largura(int coluna, double largura) { Larguras[coluna] = largura; return this; }
        public Planilha Altura(int linha, double altura) { Alturas[linha] = altura; return this; }
        public Planilha Mesclar(int l1, int c1, int l2, int c2) { Mescladas.Add($"{Ref(l1, c1)}:{Ref(l2, c2)}"); return this; }

        /// <summary>Escreve uma tabela formatada (cabeçalho + linhas zebradas) e devolve a próxima linha livre.</summary>
        public int Tabela(int linha, int coluna, string[] cabecalho, IEnumerable<object?[]> dados, bool filtro = false, bool zebra = true, ISet<int>? quebra = null)
        {
            for (var i = 0; i < cabecalho.Length; i++) Set(linha, coluna + i, cabecalho[i], Estilo.Cabecalho);
            var l = linha + 1;
            foreach (var row in dados)
            {
                var z = zebra && (l - linha) % 2 == 0;
                for (var i = 0; i < row.Length; i++)
                {
                    var v = row[i];
                    var e = v switch
                    {
                        DateTime => z ? Estilo.DataZebra : Estilo.Data,
                        Percent => Estilo.Percentual,
                        _ when quebra?.Contains(i) == true => Estilo.Quebra,
                        _ => z ? Estilo.LinhaZebra : Estilo.Normal
                    };
                    Set(l, coluna + i, v is Percent p ? p.Valor : v, e);
                }
                l++;
            }
            if (filtro) AutoFiltro = $"{Ref(linha, coluna)}:{Ref(Math.Max(l - 1, linha), coluna + cabecalho.Length - 1)}";
            return l;
        }
    }

    /// <summary>Marca um valor numérico para ser formatado como percentual.</summary>
    public readonly record struct Percent(double Valor);

    private readonly List<Planilha> _abas = new();

    public Planilha NovaAba(string nome)
    {
        var limpo = new string(nome.Where(ch => !"[]:*?/\\".Contains(ch)).ToArray());
        if (limpo.Length > 31) limpo = limpo[..31];
        var final = limpo; var n = 2;
        while (_abas.Any(a => a.Nome.Equals(final, StringComparison.OrdinalIgnoreCase))) final = $"{limpo[..Math.Min(limpo.Length, 28)]} {n++}";
        var p = new Planilha(final);
        _abas.Add(p);
        return p;
    }

    public static string Ref(int linha, int coluna) => ColName(coluna) + linha.ToString(CultureInfo.InvariantCulture);

    public static string ColName(int coluna)
    {
        var s = "";
        while (coluna > 0) { var m = (coluna - 1) % 26; s = (char)('A' + m) + s; coluna = (coluna - 1) / 26; }
        return s;
    }

    public byte[] Gerar()
    {
        if (_abas.Count == 0) NovaAba("Planilha1");
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            void Put(string path, string content)
            {
                var e = zip.CreateEntry(path, CompressionLevel.Optimal);
                using var w = new StreamWriter(e.Open(), new UTF8Encoding(false));
                w.Write(content);
            }

            var ct = new StringBuilder();
            ct.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/><Override PartName="/docProps/core.xml" ContentType="application/vnd.openxmlformats-package.core-properties+xml"/>""");
            for (var i = 1; i <= _abas.Count; i++)
                ct.Append($"""<Override PartName="/xl/worksheets/sheet{i}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>""");
            ct.Append("</Types>");
            Put("[Content_Types].xml", ct.ToString());

            Put("_rels/.rels", """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties" Target="docProps/core.xml"/></Relationships>""");

            var now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            Put("docProps/core.xml", $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><cp:coreProperties xmlns:cp="http://schemas.openxmlformats.org/package/2006/metadata/core-properties" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:dcterms="http://purl.org/dc/terms/" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><dc:title>InsiMAX</dc:title><dc:creator>InsiMAX</dc:creator><dcterms:created xsi:type="dcterms:W3CDTF">{now}</dcterms:created></cp:coreProperties>""");

            var wb = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><bookViews><workbookView activeTab="0"/></bookViews><sheets>""");
            var rels = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">""");
            var defined = new StringBuilder();
            for (var i = 0; i < _abas.Count; i++)
            {
                wb.Append($"""<sheet name="{Esc(_abas[i].Nome)}" sheetId="{i + 1}" r:id="rId{i + 1}"/>""");
                rels.Append($"""<Relationship Id="rId{i + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet{i + 1}.xml"/>""");
                if (_abas[i].AutoFiltro is { } af)
                {
                    var parts = af.Split(':');
                    defined.Append($"""<definedName name="_xlnm._FilterDatabase" localSheetId="{i}" hidden="1">'{Esc(_abas[i].Nome.Replace("'", "''"))}'!{Abs(parts[0])}:{Abs(parts[1])}</definedName>""");
                }
            }
            wb.Append("</sheets>");
            if (defined.Length > 0) wb.Append("<definedNames>").Append(defined).Append("</definedNames>");
            wb.Append("</workbook>");
            rels.Append($"""<Relationship Id="rId{_abas.Count + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>""");
            Put("xl/workbook.xml", wb.ToString());
            Put("xl/_rels/workbook.xml.rels", rels.ToString());
            Put("xl/styles.xml", Styles);

            for (var i = 0; i < _abas.Count; i++) Put($"xl/worksheets/sheet{i + 1}.xml", SheetXml(_abas[i], i == 0));
        }
        return ms.ToArray();
    }

    private static string Abs(string r)
    {
        var letters = new string(r.TakeWhile(char.IsLetter).ToArray());
        return $"${letters}${r[letters.Length..]}";
    }

    private static string SheetXml(Planilha p, bool selecionada)
    {
        var sb = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">""");
        if (p.CorAba is not null) sb.Append($"""<sheetPr><tabColor rgb="FF{p.CorAba}"/></sheetPr>""");
        sb.Append($"""<sheetViews><sheetView workbookViewId="0"{(selecionada ? " tabSelected=\"1\"" : "")}{(p.Grade ? "" : " showGridLines=\"0\"")}>""");
        if (p.CongelarLinhas > 0)
            sb.Append($"""<pane ySplit="{p.CongelarLinhas}" topLeftCell="A{p.CongelarLinhas + 1}" activePane="bottomLeft" state="frozen"/><selection pane="bottomLeft"/>""");
        sb.Append("</sheetView></sheetViews><sheetFormatPr defaultRowHeight=\"15\"/>");
        if (p.Larguras.Count > 0)
        {
            sb.Append("<cols>");
            foreach (var kv in p.Larguras.OrderBy(k => k.Key))
                sb.Append($"""<col min="{kv.Key}" max="{kv.Key}" width="{kv.Value.ToString(CultureInfo.InvariantCulture)}" customWidth="1"/>""");
            sb.Append("</cols>");
        }
        sb.Append("<sheetData>");
        foreach (var (linha, cells) in p.Linhas)
        {
            sb.Append($"<row r=\"{linha}\"");
            if (p.Alturas.TryGetValue(linha, out var h)) sb.Append($" ht=\"{h.ToString(CultureInfo.InvariantCulture)}\" customHeight=\"1\"");
            sb.Append('>');
            foreach (var (col, cel) in cells)
            {
                var r = Ref(linha, col);
                var s = (int)cel.Estilo;
                switch (cel.Valor)
                {
                    case null:
                        sb.Append($"<c r=\"{r}\" s=\"{s}\"/>");
                        break;
                    case DateTime dt:
                        sb.Append($"<c r=\"{r}\" s=\"{s}\"><v>{dt.ToOADate().ToString(CultureInfo.InvariantCulture)}</v></c>");
                        break;
                    case bool b:
                        sb.Append($"<c r=\"{r}\" s=\"{s}\" t=\"inlineStr\"><is><t>{(b ? "Sim" : "Não")}</t></is></c>");
                        break;
                    case int or long or double or decimal or float:
                        sb.Append($"<c r=\"{r}\" s=\"{s}\"><v>{Convert.ToDouble(cel.Valor).ToString(CultureInfo.InvariantCulture)}</v></c>");
                        break;
                    default:
                        var txt = Limpar(cel.Valor.ToString() ?? "");
                        sb.Append($"<c r=\"{r}\" s=\"{s}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Esc(txt)}</t></is></c>");
                        break;
                }
            }
            sb.Append("</row>");
        }
        sb.Append("</sheetData>");
        if (p.AutoFiltro is not null) sb.Append($"<autoFilter ref=\"{p.AutoFiltro}\"/>");
        if (p.Mescladas.Count > 0)
        {
            sb.Append($"<mergeCells count=\"{p.Mescladas.Count}\">");
            foreach (var m in p.Mescladas) sb.Append($"<mergeCell ref=\"{m}\"/>");
            sb.Append("</mergeCells>");
        }
        sb.Append("""<pageMargins left="0.5" right="0.5" top="0.6" bottom="0.6" header="0.3" footer="0.3"/><pageSetup orientation="landscape" fitToWidth="1" fitToHeight="0"/>""");
        sb.Append("</worksheet>");
        return sb.ToString();
    }

    private static string Limpar(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
            if (ch == '\t' || ch == '\n' || ch == '\r' || ch >= 0x20 && ch != 0xFFFE && ch != 0xFFFF) sb.Append(ch);
        var r = sb.ToString();
        return r.Length > 32000 ? r[..32000] : r;
    }

    private static string Esc(string s) => SecurityElement.Escape(s) ?? "";

    // Paleta: marinho #15120F, azul #E04A1F, azul claro #FDEDE6, zebra #FAF8F5, texto #1A1612
    private const string Styles = """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
<numFmts count="2"><numFmt numFmtId="164" formatCode="dd/mm/yyyy"/><numFmt numFmtId="165" formatCode="0.0%"/></numFmts>
<fonts count="7">
<font><sz val="10"/><color rgb="FF1A1612"/><name val="Calibri"/><family val="2"/></font>
<font><b/><sz val="10"/><color rgb="FFFFFFFF"/><name val="Calibri"/><family val="2"/></font>
<font><b/><sz val="18"/><color rgb="FF15120F"/><name val="Calibri"/><family val="2"/></font>
<font><i/><sz val="10"/><color rgb="FF6B6259"/><name val="Calibri"/><family val="2"/></font>
<font><b/><sz val="20"/><color rgb="FFE04A1F"/><name val="Calibri"/><family val="2"/></font>
<font><b/><sz val="11"/><color rgb="FF15120F"/><name val="Calibri"/><family val="2"/></font>
<font><sz val="9"/><color rgb="FF6B6259"/><name val="Calibri"/><family val="2"/></font>
</fonts>
<fills count="6">
<fill><patternFill patternType="none"/></fill>
<fill><patternFill patternType="gray125"/></fill>
<fill><patternFill patternType="solid"><fgColor rgb="FF15120F"/><bgColor indexed="64"/></patternFill></fill>
<fill><patternFill patternType="solid"><fgColor rgb="FFFDEDE6"/><bgColor indexed="64"/></patternFill></fill>
<fill><patternFill patternType="solid"><fgColor rgb="FFFAF8F5"/><bgColor indexed="64"/></patternFill></fill>
<fill><patternFill patternType="solid"><fgColor rgb="FFFFFFFF"/><bgColor indexed="64"/></patternFill></fill>
</fills>
<borders count="3">
<border><left/><right/><top/><bottom/><diagonal/></border>
<border><left/><right/><top/><bottom style="thin"><color rgb="FFE8E2D9"/></bottom><diagonal/></border>
<border><left/><right/><top/><bottom style="medium"><color rgb="FFE04A1F"/></bottom><diagonal/></border>
</borders>
<cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
<cellXfs count="14">
<xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1"><alignment vertical="center"/></xf>
<xf numFmtId="0" fontId="1" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1"><alignment horizontal="left" vertical="center" wrapText="1"/></xf>
<xf numFmtId="164" fontId="0" fillId="0" borderId="1" xfId="0" applyNumberFormat="1" applyBorder="1"><alignment horizontal="center" vertical="center"/></xf>
<xf numFmtId="0" fontId="2" fillId="0" borderId="0" xfId="0" applyFont="1"/>
<xf numFmtId="0" fontId="3" fillId="0" borderId="0" xfId="0" applyFont="1"/>
<xf numFmtId="3" fontId="4" fillId="3" borderId="0" xfId="0" applyFont="1" applyFill="1" applyNumberFormat="1"><alignment horizontal="left" vertical="center"/></xf>
<xf numFmtId="165" fontId="0" fillId="0" borderId="1" xfId="0" applyNumberFormat="1" applyBorder="1"><alignment horizontal="right" vertical="center"/></xf>
<xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1"><alignment vertical="top" wrapText="1"/></xf>
<xf numFmtId="0" fontId="5" fillId="0" borderId="2" xfId="0" applyFont="1" applyBorder="1"><alignment vertical="center"/></xf>
<xf numFmtId="3" fontId="0" fillId="0" borderId="1" xfId="0" applyNumberFormat="1" applyBorder="1"/>
<xf numFmtId="0" fontId="5" fillId="3" borderId="0" xfId="0" applyFont="1" applyFill="1"><alignment vertical="center"/></xf>
<xf numFmtId="0" fontId="6" fillId="3" borderId="0" xfId="0" applyFont="1" applyFill="1"><alignment horizontal="left" vertical="center" wrapText="1"/></xf>
<xf numFmtId="0" fontId="0" fillId="4" borderId="1" xfId="0" applyFill="1" applyBorder="1"><alignment vertical="center"/></xf>
<xf numFmtId="164" fontId="0" fillId="4" borderId="1" xfId="0" applyNumberFormat="1" applyFill="1" applyBorder="1"><alignment horizontal="center" vertical="center"/></xf>
</cellXfs>
<cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
</styleSheet>
""";
}
