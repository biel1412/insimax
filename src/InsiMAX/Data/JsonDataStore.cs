using System.Text.Json;
using InsiMAX.Models;

namespace InsiMAX.Data;

/// <summary>
/// Armazenamento em arquivo JSON — usado para rodar localmente sem banco de dados.
/// Em produção (Render) use PostgreSQL definindo DATABASE_URL.
/// </summary>
public class JsonDataStore : IDataStore
{
    private class Snapshot
    {
        public List<Chamado> Chamados { get; set; } = new();
        public List<Desvio> Desvios { get; set; } = new();
        public List<MembroTime> Time { get; set; } = new();
        public List<Usuario> Usuarios { get; set; } = new();
        public Dictionary<string, string> Chaves { get; set; } = new();
        public List<AuditoriaEvento> Auditoria { get; set; } = new();
    }

    private readonly string _path;
    private readonly object _lock = new();
    private Snapshot _db = new();
    private static readonly JsonSerializerOptions Opts = new() { WriteIndented = false };

    public JsonDataStore(string path) => _path = path;

    public Task InitAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        if (File.Exists(_path))
            _db = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(_path), Opts) ?? new();
        return Task.CompletedTask;
    }

    private void Persist()
    {
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_db, Opts));
        File.Move(tmp, _path, true);
    }

    private static int NextId<T>(List<T> l, Func<T, int> id) => l.Count == 0 ? 1 : l.Max(id) + 1;

    private static T Clone<T>(T o) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(o, Opts), Opts)!;

    private static bool InRange(DateTime d, DateTime? de, DateTime? ate) =>
        (de is null || d.Date >= de.Value.Date) && (ate is null || d.Date <= ate.Value.Date);

    // ---------- Chamados
    public Task<List<Chamado>> ListarChamadosAsync(DateTime? de = null, DateTime? ate = null)
    {
        lock (_lock) return Task.FromResult(_db.Chamados.Where(c => InRange(c.Data, de, ate)).Select(Clone).ToList());
    }

    public Task<Chamado?> ObterChamadoAsync(int id)
    {
        lock (_lock) { var c = _db.Chamados.FirstOrDefault(x => x.Id == id); return Task.FromResult(c is null ? null : Clone(c)); }
    }

    public Task<int> SalvarChamadoAsync(Chamado c)
    {
        lock (_lock)
        {
            if (c.Id == 0) { c.Id = NextId(_db.Chamados, x => x.Id); _db.Chamados.Add(Clone(c)); }
            else
            {
                var i = _db.Chamados.FindIndex(x => x.Id == c.Id);
                if (i >= 0) _db.Chamados[i] = Clone(c);
            }
            Persist();
            return Task.FromResult(c.Id);
        }
    }

    public Task ExcluirChamadoAsync(int id)
    {
        lock (_lock) { _db.Chamados.RemoveAll(x => x.Id == id); Persist(); }
        return Task.CompletedTask;
    }

    public Task<int> InserirChamadosAsync(IReadOnlyList<Chamado> itens)
    {
        lock (_lock)
        {
            var id = NextId(_db.Chamados, x => x.Id);
            foreach (var c in itens) { c.Id = id++; _db.Chamados.Add(Clone(c)); }
            Persist();
            return Task.FromResult(itens.Count);
        }
    }

    public Task<HashSet<string>> ChavesChamadosAsync()
    {
        lock (_lock) return Task.FromResult(_db.Chamados.Select(ChavesDuplicidade.Chamado).ToHashSet());
    }

    public Task<int> ExcluirChamadosPeriodoAsync(DateTime? de, DateTime? ate)
    {
        lock (_lock) { var n = _db.Chamados.RemoveAll(c => InRange(c.Data, de, ate)); Persist(); return Task.FromResult(n); }
    }

    // ---------- Desvios
    public Task<List<Desvio>> ListarDesviosAsync(DateTime? de = null, DateTime? ate = null)
    {
        lock (_lock) return Task.FromResult(_db.Desvios.Where(d => InRange(d.DataInspecao, de, ate)).Select(Clone).ToList());
    }

    public Task<Desvio?> ObterDesvioAsync(int id)
    {
        lock (_lock) { var d = _db.Desvios.FirstOrDefault(x => x.Id == id); return Task.FromResult(d is null ? null : Clone(d)); }
    }

    public Task<int> SalvarDesvioAsync(Desvio d)
    {
        lock (_lock)
        {
            if (d.Id == 0) { d.Id = NextId(_db.Desvios, x => x.Id); _db.Desvios.Add(Clone(d)); }
            else
            {
                var i = _db.Desvios.FindIndex(x => x.Id == d.Id);
                if (i >= 0) _db.Desvios[i] = Clone(d);
            }
            Persist();
            return Task.FromResult(d.Id);
        }
    }

    public Task ExcluirDesvioAsync(int id)
    {
        lock (_lock) { _db.Desvios.RemoveAll(x => x.Id == id); Persist(); }
        return Task.CompletedTask;
    }

    public Task<int> InserirDesviosAsync(IReadOnlyList<Desvio> itens)
    {
        lock (_lock)
        {
            var id = NextId(_db.Desvios, x => x.Id);
            foreach (var d in itens) { d.Id = id++; _db.Desvios.Add(Clone(d)); }
            Persist();
            return Task.FromResult(itens.Count);
        }
    }

    public Task<HashSet<string>> ChavesDesviosAsync()
    {
        lock (_lock) return Task.FromResult(_db.Desvios.Select(d => string.IsNullOrEmpty(d.ChaveImportacao) ? ChavesDuplicidade.Desvio(d) : d.ChaveImportacao).ToHashSet());
    }

    public Task<int> ExcluirDesviosPeriodoAsync(DateTime? de, DateTime? ate)
    {
        lock (_lock) { var n = _db.Desvios.RemoveAll(d => InRange(d.DataInspecao, de, ate)); Persist(); return Task.FromResult(n); }
    }

    // ---------- Time
    public Task<List<MembroTime>> ListarTimeAsync()
    {
        lock (_lock) return Task.FromResult(_db.Time.Select(Clone).ToList());
    }

    public Task<int> SalvarMembroAsync(MembroTime m)
    {
        lock (_lock)
        {
            if (m.Id == 0)
            {
                var existente = _db.Time.FindIndex(x => x.Colaborador.Equals(m.Colaborador, StringComparison.OrdinalIgnoreCase));
                if (existente >= 0) m.Id = _db.Time[existente].Id;
            }
            if (m.Id == 0) { m.Id = NextId(_db.Time, x => x.Id); _db.Time.Add(Clone(m)); }
            else
            {
                var i = _db.Time.FindIndex(x => x.Id == m.Id);
                if (i >= 0) _db.Time[i] = Clone(m);
            }
            Persist();
            return Task.FromResult(m.Id);
        }
    }

    public Task ExcluirMembroAsync(int id)
    {
        lock (_lock) { _db.Time.RemoveAll(x => x.Id == id); Persist(); }
        return Task.CompletedTask;
    }

    // ---------- Usuários
    public Task<List<Usuario>> ListarUsuariosAsync()
    {
        lock (_lock) return Task.FromResult(_db.Usuarios.Select(Clone).ToList());
    }

    public Task<Usuario?> ObterUsuarioPorLoginAsync(string login)
    {
        lock (_lock)
        {
            var u = _db.Usuarios.FirstOrDefault(x => x.Login.Equals(login.Trim(), StringComparison.OrdinalIgnoreCase));
            return Task.FromResult(u is null ? null : Clone(u));
        }
    }

    public Task<int> SalvarUsuarioAsync(Usuario u)
    {
        lock (_lock)
        {
            if (u.Id == 0) { u.Id = NextId(_db.Usuarios, x => x.Id); _db.Usuarios.Add(Clone(u)); }
            else
            {
                var i = _db.Usuarios.FindIndex(x => x.Id == u.Id);
                if (i >= 0) _db.Usuarios[i] = Clone(u);
            }
            Persist();
            return Task.FromResult(u.Id);
        }
    }

    public Task ExcluirUsuarioAsync(int id)
    {
        lock (_lock) { _db.Usuarios.RemoveAll(x => x.Id == id); Persist(); }
        return Task.CompletedTask;
    }

    // ---------- Auditoria
    public Task RegistrarAuditoriaAsync(AuditoriaEvento e)
    {
        lock (_lock)
        {
            e.Id = _db.Auditoria.Count == 0 ? 1 : _db.Auditoria.Max(x => x.Id) + 1;
            _db.Auditoria.Add(Clone(e));
            Persist();
        }
        return Task.CompletedTask;
    }

    public Task<(List<AuditoriaEvento> Itens, int Total)> ConsultarAuditoriaAsync(FiltroAuditoria f, int skip, int take)
    {
        lock (_lock)
        {
            var q = _db.Auditoria.Where(f.Combina).OrderByDescending(e => e.Quando).ThenByDescending(e => e.Id).ToList();
            return Task.FromResult((q.Skip(skip).Take(take).Select(Clone).ToList(), q.Count));
        }
    }

    public Task<(List<string> Usuarios, List<string> Acoes)> OpcoesAuditoriaAsync()
    {
        lock (_lock)
            return Task.FromResult((_db.Auditoria.Select(e => e.Usuario).Where(u => u.Length > 0).Distinct().Order().ToList(),
                                    _db.Auditoria.Select(e => e.Acao).Distinct().Order().ToList()));
    }

    // ---------- Armazenamento
    public Task<InfoArmazenamento> ObterArmazenamentoAsync()
    {
        lock (_lock)
        {
            long Tam<T>(List<T> l) => JsonSerializer.SerializeToUtf8Bytes(l, Opts).LongLength;
            var info = new InfoArmazenamento
            {
                Provedor = "Arquivo local (JSON)",
                BytesTotal = File.Exists(_path) ? new FileInfo(_path).Length : 0,
                Tabelas =
                {
                    new("chamados", "Chamados", _db.Chamados.Count, Tam(_db.Chamados)),
                    new("desvios", "Desvios", _db.Desvios.Count, Tam(_db.Desvios)),
                    new("auditoria", "Auditoria", _db.Auditoria.Count, Tam(_db.Auditoria)),
                    new("time_membros", "Colaboradores", _db.Time.Count, Tam(_db.Time)),
                    new("usuarios", "Usuários", _db.Usuarios.Count, Tam(_db.Usuarios)),
                }
            };
            return Task.FromResult(info);
        }
    }

    // ---------- Data protection
    public IReadOnlyList<string> ListarChavesProtecao()
    {
        lock (_lock) return _db.Chaves.Values.ToList();
    }

    public void SalvarChaveProtecao(string nome, string xml)
    {
        lock (_lock) { _db.Chaves[nome] = xml; Persist(); }
    }
}
