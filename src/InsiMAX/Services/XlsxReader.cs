using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace InsiMAX.Services;

/// <summary>Leitor .xlsx enxuto (sem dependências): devolve as abas como linhas de células.</summary>
public static class XlsxReader
{
    private static readonly XNamespace M = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PR = "http://schemas.openxmlformats.org/package/2006/relationships";

    public record Aba(string Nome, List<object?[]> Linhas);

    public static List<Aba> Ler(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        XDocument Load(string path)
        {
            var e = zip.GetEntry(path) ?? zip.Entries.FirstOrDefault(x => x.FullName.Equals(path, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException($"Arquivo interno não encontrado: {path}");
            using var s = e.Open();
            return XDocument.Load(s);
        }

        // Strings compartilhadas
        var shared = new List<string>();
        if (zip.GetEntry("xl/sharedStrings.xml") is not null)
        {
            foreach (var si in Load("xl/sharedStrings.xml").Root!.Elements(M + "si"))
                shared.Add(string.Concat(si.Descendants(M + "t").Select(t => t.Value)));
        }

        // Estilos de data (para converter números em datas)
        var dateStyles = new HashSet<int>();
        if (zip.GetEntry("xl/styles.xml") is not null)
        {
            var st = Load("xl/styles.xml").Root!;
            var customDate = st.Element(M + "numFmts")?.Elements(M + "numFmt")
                .Where(n => LooksLikeDate((string?)n.Attribute("formatCode") ?? ""))
                .Select(n => (int)n.Attribute("numFmtId")!).ToHashSet() ?? new HashSet<int>();
            var xfs = st.Element(M + "cellXfs")?.Elements(M + "xf").ToList() ?? new();
            for (var i = 0; i < xfs.Count; i++)
            {
                var id = (int?)xfs[i].Attribute("numFmtId") ?? 0;
                if (id is >= 14 and <= 22 or >= 45 and <= 47 || customDate.Contains(id)) dateStyles.Add(i);
            }
        }

        var rels = Load("xl/_rels/workbook.xml.rels").Root!.Elements(PR + "Relationship")
            .ToDictionary(r => (string)r.Attribute("Id")!, r => (string)r.Attribute("Target")!);

        var abas = new List<Aba>();
        foreach (var sheet in Load("xl/workbook.xml").Root!.Element(M + "sheets")!.Elements(M + "sheet"))
        {
            var nome = (string)sheet.Attribute("name")!;
            var rid = (string)sheet.Attribute(R + "id")!;
            if (!rels.TryGetValue(rid, out var target)) continue;
            var path = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
            var linhas = new List<object?[]>();
            var doc = Load(path);
            foreach (var row in doc.Root!.Element(M + "sheetData")!.Elements(M + "row"))
            {
                var rowIdx = (int?)row.Attribute("r") ?? linhas.Count + 1;
                while (linhas.Count < rowIdx - 1) linhas.Add(Array.Empty<object?>());
                var cells = new SortedDictionary<int, object?>();
                var col = 0;
                foreach (var c in row.Elements(M + "c"))
                {
                    var refAttr = (string?)c.Attribute("r");
                    col = refAttr is null ? col + 1 : ColIndex(refAttr);
                    cells[col - 1] = Valor(c, shared, dateStyles);
                }
                var arr = new object?[cells.Count == 0 ? 0 : cells.Keys.Max() + 1];
                foreach (var kv in cells) arr[kv.Key] = kv.Value;
                linhas.Add(arr);
            }
            abas.Add(new Aba(nome, linhas));
        }
        return abas;
    }

    private static bool LooksLikeDate(string fmt)
    {
        var f = fmt.ToLowerInvariant();
        var clean = System.Text.RegularExpressions.Regex.Replace(f, "\"[^\"]*\"|\\[[^\\]]*\\]", "");
        return (clean.Contains('d') || clean.Contains('y')) && (clean.Contains('m') || clean.Contains('y'));
    }

    private static object? Valor(XElement c, List<string> shared, HashSet<int> dateStyles)
    {
        var t = (string?)c.Attribute("t");
        var v = c.Element(M + "v")?.Value;
        switch (t)
        {
            case "s":
                return v is not null && int.TryParse(v, out var i) && i < shared.Count ? shared[i] : null;
            case "inlineStr":
                return string.Concat(c.Descendants(M + "t").Select(x => x.Value));
            case "str":
                return v;
            case "b":
                return v == "1";
            case "e":
                return null;
            default:
                if (v is null) return null;
                if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return v;
                var s = (int?)c.Attribute("s") ?? 0;
                if (dateStyles.Contains(s) && d > 0 && d < 2958465) return DateTime.FromOADate(d);
                return d;
        }
    }

    private static int ColIndex(string cellRef)
    {
        var n = 0;
        foreach (var ch in cellRef)
        {
            if (!char.IsLetter(ch)) break;
            n = n * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
        }
        return n;
    }
}
