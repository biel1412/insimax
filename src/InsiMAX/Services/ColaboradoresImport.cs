using System.Text.RegularExpressions;
using InsiMAX.Data;
using InsiMAX.Models;
using E = InsiMAX.Services.XlsxWriter.Estilo;

namespace InsiMAX.Services;

/// <summary>
/// Importa a lista de colaboradores (pessoas avaliadas nos desvios).
/// Aceita: planilha só com a coluna de usuários (ex.: gabriel.militz), planilha com cabeçalho
/// Colaborador | Inspetor | Liderança | Coordenação | Observações, ou texto colado (um por linha).
/// </summary>
public class ColaboradoresImport
{
    private readonly IDataStore _db;
    public ColaboradoresImport(IDataStore db) => _db = db;

    public class Resultado
    {
        public int Lidos, Novos, Atualizados, SemMudanca;
        public List<string> Invalidos = new();
        public List<string> NovosNomes = new();
        public List<string> Avisos = new();
    }

    private static readonly Regex Login = new(@"^[a-z0-9][a-z0-9._-]*[a-z0-9]$", RegexOptions.Compiled);
    private static readonly string[] ChavesColab = { "COLABORADOR", "COLABORADORES", "USUARIO", "USUARIOS", "LOGIN", "NOME", "USER", "ANALISTA" };

    public record Linha(string Colaborador, string Inspetor, string Lideranca, string Coordenacao, string Observacoes);

    public static string Normalizar(string? s)
    {
        var t = ImportService.SemAcento((s ?? "").Trim().Trim('"', '\'')).ToLowerInvariant();
        var arroba = t.IndexOf('@');
        if (arroba > 0) t = t[..arroba]; // e-mail → usuário
        return Regex.Replace(t, @"\s+", ".");
    }

    public static List<Linha> LerPlanilha(Stream arquivo)
    {
        var linhas = new List<Linha>();
        foreach (var aba in XlsxReader.Ler(arquivo))
        {
            var (hdr, map) = Cabecalho(aba.Linhas);
            if (map is not null)
            {
                for (var i = hdr + 1; i < aba.Linhas.Count; i++)
                {
                    var r = aba.Linhas[i];
                    string C(string k) => map.TryGetValue(k, out var c) && c < r.Length ? Txt(r[c]) : "";
                    var colab = C("COLAB");
                    if (colab.Length == 0) continue;
                    linhas.Add(new Linha(colab, C("INSPETOR"), C("LIDERANCA"), C("COORDENACAO"), C("OBSERVACOES")));
                }
            }
            else
            {
                // Sem cabeçalho: pega a coluna com mais valores no formato nome.sobrenome
                var max = aba.Linhas.Count == 0 ? 0 : aba.Linhas.Max(l => l.Length);
                var melhor = -1; var melhorQtd = 0;
                for (var c = 0; c < max; c++)
                {
                    var qtd = aba.Linhas.Count(l => c < l.Length && Normalizar(Txt(l[c])).Contains('.') && Login.IsMatch(Normalizar(Txt(l[c]))));
                    if (qtd > melhorQtd) { melhor = c; melhorQtd = qtd; }
                }
                if (melhor < 0) continue;
                foreach (var l in aba.Linhas)
                    if (melhor < l.Length && Txt(l[melhor]) is { Length: > 0 } v) linhas.Add(new Linha(v, "", "", "", ""));
            }
        }
        return linhas;
    }

    public static List<Linha> LerTexto(string texto) =>
        Regex.Split(texto ?? "", @"[\r\n,;\t]+").Select(s => s.Trim()).Where(s => s.Length > 0)
            .Select(s => new Linha(s, "", "", "", "")).ToList();

    public async Task<Resultado> SalvarAsync(List<Linha> linhas)
    {
        var res = new Resultado();
        var existentes = (await _db.ListarTimeAsync())
            .GroupBy(m => m.Colaborador.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
        var vistos = new HashSet<string>();

        foreach (var l in linhas)
        {
            var login = Normalizar(l.Colaborador);
            if (ChavesColab.Contains(login.ToUpperInvariant())) continue; // linha de cabeçalho
            if (!Login.IsMatch(login) || login.Length < 3 || !login.Any(char.IsLetter)) { if (res.Invalidos.Count < 30) res.Invalidos.Add(l.Colaborador); continue; }
            if (!vistos.Add(login)) continue;
            res.Lidos++;

            var insp = Normalizar(l.Inspetor); var lid = Normalizar(l.Lideranca); var coord = Normalizar(l.Coordenacao);
            var obs = (l.Observacoes ?? "").Trim();
            var desligado = ImportService.SemAcento(obs).ToLowerInvariant().Contains("deslig");

            if (existentes.TryGetValue(login, out var m))
            {
                // Só sobrescreve o que veio preenchido na planilha
                var antes = $"{m.Inspetor}|{m.Lideranca}|{m.Coordenacao}|{m.Observacoes}|{m.Ativo}";
                if (insp.Length > 0) m.Inspetor = insp;
                if (lid.Length > 0) m.Lideranca = lid;
                if (coord.Length > 0) m.Coordenacao = coord;
                if (obs.Length > 0) m.Observacoes = obs;
                m.Ativo = !desligado;
                if (antes == $"{m.Inspetor}|{m.Lideranca}|{m.Coordenacao}|{m.Observacoes}|{m.Ativo}") { res.SemMudanca++; continue; }
                await _db.SalvarMembroAsync(m);
                res.Atualizados++;
            }
            else
            {
                var novo = new MembroTime { Colaborador = login, Inspetor = insp, Lideranca = lid, Coordenacao = coord, Observacoes = obs, Ativo = !desligado };
                await _db.SalvarMembroAsync(novo);
                existentes[login] = novo;
                res.Novos++;
                if (res.NovosNomes.Count < 40) res.NovosNomes.Add(login);
            }
        }
        if (res.Lidos == 0 && res.Invalidos.Count == 0)
            res.Avisos.Add("Nenhum colaborador encontrado. Use uma coluna com os usuários (ex.: gabriel.militz) ou baixe o modelo.");
        return res;
    }

    public static byte[] Modelo(IReadOnlyList<MembroTime>? atuais = null)
    {
        var x = new XlsxWriter();
        var a = x.NovaAba("Colaboradores");
        a.Largura(1, 26).Largura(2, 22).Largura(3, 22).Largura(4, 22).Largura(5, 30);
        IEnumerable<object?[]> dados = atuais is { Count: > 0 }
            ? atuais.OrderBy(m => m.Coordenacao).ThenBy(m => m.Lideranca).ThenBy(m => m.Colaborador)
                .Select(m => new object?[] { m.Colaborador, m.Inspetor, m.Lideranca, m.Coordenacao, m.Ativo ? m.Observacoes : (string.IsNullOrWhiteSpace(m.Observacoes) ? "Desligado" : m.Observacoes) })
            : new[]
            {
                new object?[] { "gabriel.militz", "", "", "", "" },
                new object?[] { "nome.sobrenome", "inspetor.time", "lider.time", "coordenador.time", "" },
            };
        a.Tabela(1, 1, new[] { "Colaborador", "Inspetor", "Liderança", "Coordenação", "Observações" }, dados, filtro: true);
        a.CongelarLinhas = 1;
        var i = x.NovaAba("Como preencher");
        i.Grade = false; i.Largura(1, 3).Largura(2, 100);
        i.Set(2, 2, "InsiMAX · Lista de colaboradores", E.Titulo);
        i.Set(4, 2, "• Só a coluna Colaborador é obrigatória: um usuário por linha, no formato nome.sobrenome.");
        i.Set(5, 2, "• Inspetor, Liderança e Coordenação são opcionais. Se preenchidos, aparecem automaticamente ao registrar um desvio.");
        i.Set(6, 2, "• Para marcar quem saiu do time, escreva \"Desligado\" em Observações.");
        i.Set(7, 2, "• Pode reenviar a lista quando quiser: quem já existe é atualizado, ninguém é duplicado e campos em branco não apagam o que já está salvo.");
        return x.Gerar();
    }

    private static (int, Dictionary<string, int>?) Cabecalho(List<object?[]> linhas)
    {
        for (var i = 0; i < Math.Min(5, linhas.Count); i++)
        {
            var map = new Dictionary<string, int>();
            for (var c = 0; c < linhas[i].Length; c++)
            {
                var k = ImportService.SemAcento(Txt(linhas[i][c])).ToUpperInvariant();
                if (ChavesColab.Contains(k) && !map.ContainsKey("COLAB")) map["COLAB"] = c;
                else if (k.StartsWith("INSPETOR") && !map.ContainsKey("INSPETOR")) map["INSPETOR"] = c;
                else if (k.StartsWith("LIDER")) map["LIDERANCA"] = c;
                else if (k.StartsWith("COORDENA")) map["COORDENACAO"] = c;
                else if (k.StartsWith("OBSERVA")) map["OBSERVACOES"] = c;
            }
            if (map.ContainsKey("COLAB")) return (i, map);
        }
        return (-1, null);
    }

    private static string Txt(object? v) => v switch
    {
        null => "",
        string s => s.Replace(' ', ' ').Trim(),
        _ => v.ToString()?.Trim() ?? ""
    };
}
