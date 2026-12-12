using System.Data;
using System.Data.Common;
using InsiMAX.Models;

namespace InsiMAX.Data;

/// <summary>
/// Armazenamento em PostgreSQL (Render). Escrito sobre System.Data.Common;
/// a conexão concreta (Npgsql) é criada em <see cref="PgConnectionFactory"/>.
/// </summary>
public class PostgresDataStore : IDataStore
{
    private readonly Func<DbConnection> _factory;

    public PostgresDataStore(Func<DbConnection> factory) => _factory = factory;

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS chamados (
            id SERIAL PRIMARY KEY,
            data DATE NOT NULL,
            protocolo TEXT NOT NULL DEFAULT '',
            cpf_cnpj TEXT NOT NULL DEFAULT '',
            coop TEXT NOT NULL DEFAULT '',
            tipo_fluxo TEXT NOT NULL DEFAULT '',
            operador TEXT NOT NULL DEFAULT '',
            categoria TEXT NOT NULL DEFAULT '',
            encaminhado TEXT NOT NULL DEFAULT '',
            anotacoes TEXT NOT NULL DEFAULT '',
            chamado_desvio TEXT NOT NULL DEFAULT '',
            chamado_act TEXT NOT NULL DEFAULT '',
            status TEXT NOT NULL DEFAULT '',
            criado_em TIMESTAMPTZ NOT NULL DEFAULT now(),
            criado_por TEXT NOT NULL DEFAULT '',
            atualizado_em TIMESTAMPTZ NULL
        );
        CREATE INDEX IF NOT EXISTS ix_chamados_data ON chamados (data);
        CREATE INDEX IF NOT EXISTS ix_chamados_protocolo ON chamados (protocolo);

        CREATE TABLE IF NOT EXISTS desvios (
            id SERIAL PRIMARY KEY,
            data_inspecao DATE NOT NULL,
            operador TEXT NOT NULL DEFAULT '',
            cpf_cnpj TEXT NOT NULL DEFAULT '',
            coop TEXT NOT NULL DEFAULT '',
            tipo TEXT NOT NULL DEFAULT '',
            data_execucao DATE NULL,
            origem TEXT NOT NULL DEFAULT '',
            tipo_autorizacao TEXT NOT NULL DEFAULT '',
            colaborador TEXT NOT NULL DEFAULT '',
            tipo_erro TEXT NOT NULL DEFAULT '',
            descricao TEXT NOT NULL DEFAULT '',
            desconsiderado BOOLEAN NOT NULL DEFAULT false,
            ajustes TEXT NOT NULL DEFAULT '',
            inspetor_time TEXT NOT NULL DEFAULT '',
            coordenacao TEXT NOT NULL DEFAULT '',
            lideranca TEXT NOT NULL DEFAULT '',
            chamado_protocolo TEXT NOT NULL DEFAULT '',
            chave_importacao TEXT NOT NULL DEFAULT '',
            criado_em TIMESTAMPTZ NOT NULL DEFAULT now(),
            criado_por TEXT NOT NULL DEFAULT ''
        );
        CREATE INDEX IF NOT EXISTS ix_desvios_data ON desvios (data_inspecao);

        CREATE TABLE IF NOT EXISTS time_membros (
            id SERIAL PRIMARY KEY,
            colaborador TEXT NOT NULL UNIQUE,
            inspetor TEXT NOT NULL DEFAULT '',
            lideranca TEXT NOT NULL DEFAULT '',
            coordenacao TEXT NOT NULL DEFAULT '',
            observacoes TEXT NOT NULL DEFAULT '',
            ativo BOOLEAN NOT NULL DEFAULT true
        );

        CREATE TABLE IF NOT EXISTS usuarios (
            id SERIAL PRIMARY KEY,
            login TEXT NOT NULL UNIQUE,
            nome TEXT NOT NULL DEFAULT '',
            perfil TEXT NOT NULL DEFAULT 'Operador',
            senha_hash TEXT NOT NULL DEFAULT '',
            ativo BOOLEAN NOT NULL DEFAULT true
        );

        CREATE TABLE IF NOT EXISTS auditoria (
            id BIGSERIAL PRIMARY KEY,
            quando TIMESTAMPTZ NOT NULL DEFAULT now(),
            usuario TEXT NOT NULL DEFAULT '',
            acao TEXT NOT NULL DEFAULT '',
            entidade TEXT NOT NULL DEFAULT '',
            referencia TEXT NOT NULL DEFAULT '',
            detalhe TEXT NOT NULL DEFAULT '',
            ip TEXT NOT NULL DEFAULT ''
        );
        CREATE INDEX IF NOT EXISTS ix_auditoria_quando ON auditoria (quando DESC);

        CREATE TABLE IF NOT EXISTS dp_keys (
            nome TEXT PRIMARY KEY,
            xml TEXT NOT NULL
        );
        """;

    public async Task InitAsync()
    {
        await using var cn = await Open();
        await using var cmd = cn.CreateCommand();
        cmd.CommandText = Schema;
        await cmd.ExecuteNonQueryAsync();
    }

    // ---------------------------------------------------------------- helpers
    private async Task<DbConnection> Open()
    {
        var cn = _factory();
        await cn.OpenAsync();
        return cn;
    }

    private static void P(DbCommand cmd, string name, object? value, DbType? type = null)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        if (value is DateTime dt && type is null)
            value = dt.Kind == DateTimeKind.Utc ? dt : DateTime.SpecifyKind(dt.Kind == DateTimeKind.Local ? dt.ToUniversalTime() : dt, DateTimeKind.Utc);
        p.Value = value ?? DBNull.Value;
        if (type is not null) p.DbType = type.Value;
        cmd.Parameters.Add(p);
    }

    private static void PDate(DbCommand cmd, string name, DateTime? value) =>
        P(cmd, name, value?.Date, DbType.Date);

    private static string S(DbDataReader r, string col) { var i = r.GetOrdinal(col); return r.IsDBNull(i) ? "" : r.GetString(i); }
    private static DateTime D(DbDataReader r, string col) => r.GetDateTime(r.GetOrdinal(col));
    private static DateTime? DN(DbDataReader r, string col) { var i = r.GetOrdinal(col); return r.IsDBNull(i) ? null : r.GetDateTime(i); }
    private static bool B(DbDataReader r, string col) => r.GetBoolean(r.GetOrdinal(col));
    private static int I(DbDataReader r, string col) => r.GetInt32(r.GetOrdinal(col));

    private async Task<List<T>> Query<T>(string sql, Func<DbDataReader, T> map, Action<DbCommand>? bind = null)
    {
        await using var cn = await Open();
        await using var cmd = cn.CreateCommand();
        cmd.CommandText = sql;
        bind?.Invoke(cmd);
        var list = new List<T>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(map(r));
        return list;
    }

    private async Task<object?> Scalar(string sql, Action<DbCommand> bind)
    {
        await using var cn = await Open();
        await using var cmd = cn.CreateCommand();
        cmd.CommandText = sql;
        bind(cmd);
        return await cmd.ExecuteScalarAsync();
    }

    private Task Exec(string sql, Action<DbCommand> bind) => Scalar(sql, bind);

    private static string Range(string col, DateTime? de, DateTime? ate, DbCommand cmd)
    {
        var w = new List<string>();
        if (de is not null) { w.Add($"{col} >= @de"); PDate(cmd, "de", de); }
        if (ate is not null) { w.Add($"{col} <= @ate"); PDate(cmd, "ate", ate); }
        return w.Count == 0 ? "" : " WHERE " + string.Join(" AND ", w);
    }

    // ---------------------------------------------------------------- chamados
    private const string ColsChamado =
        "data, protocolo, cpf_cnpj, coop, tipo_fluxo, operador, categoria, encaminhado, anotacoes, chamado_desvio, chamado_act, status, criado_em, criado_por, atualizado_em";

    private static Chamado MapChamado(DbDataReader r) => new()
    {
        Id = I(r, "id"), Data = D(r, "data"), Protocolo = S(r, "protocolo"), CpfCnpj = S(r, "cpf_cnpj"),
        Coop = S(r, "coop"), TipoFluxo = S(r, "tipo_fluxo"), Operador = S(r, "operador"), Categoria = S(r, "categoria"),
        Encaminhado = S(r, "encaminhado"), Anotacoes = S(r, "anotacoes"), ChamadoDesvio = S(r, "chamado_desvio"),
        ChamadoAct = S(r, "chamado_act"), Status = S(r, "status"), CriadoEm = D(r, "criado_em"),
        CriadoPor = S(r, "criado_por"), AtualizadoEm = DN(r, "atualizado_em")
    };

    private static void BindChamado(DbCommand cmd, Chamado c, string sfx = "")
    {
        PDate(cmd, "data" + sfx, c.Data);
        P(cmd, "protocolo" + sfx, c.Protocolo ?? "");
        P(cmd, "cpf" + sfx, c.CpfCnpj ?? "");
        P(cmd, "coop" + sfx, c.Coop ?? "");
        P(cmd, "fluxo" + sfx, c.TipoFluxo ?? "");
        P(cmd, "operador" + sfx, c.Operador ?? "");
        P(cmd, "categoria" + sfx, c.Categoria ?? "");
        P(cmd, "encaminhado" + sfx, c.Encaminhado ?? "");
        P(cmd, "anotacoes" + sfx, c.Anotacoes ?? "");
        P(cmd, "desvio" + sfx, c.ChamadoDesvio ?? "");
        P(cmd, "act" + sfx, c.ChamadoAct ?? "");
        P(cmd, "status" + sfx, c.Status ?? "");
        P(cmd, "criado_em" + sfx, c.CriadoEm);
        P(cmd, "criado_por" + sfx, c.CriadoPor ?? "");
        P(cmd, "atualizado_em" + sfx, c.AtualizadoEm);
    }

    private static string ValsChamado(string s) =>
        $"(@data{s}, @protocolo{s}, @cpf{s}, @coop{s}, @fluxo{s}, @operador{s}, @categoria{s}, @encaminhado{s}, @anotacoes{s}, @desvio{s}, @act{s}, @status{s}, @criado_em{s}, @criado_por{s}, @atualizado_em{s})";

    public async Task<List<Chamado>> ListarChamadosAsync(DateTime? de = null, DateTime? ate = null)
    {
        await using var cn = await Open();
        await using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT id, " + ColsChamado + " FROM chamados" + Range("data", de, ate, cmd) + " ORDER BY data DESC, id DESC";
        var list = new List<Chamado>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(MapChamado(r));
        return list;
    }

    public async Task<Chamado?> ObterChamadoAsync(int id) =>
        (await Query("SELECT id, " + ColsChamado + " FROM chamados WHERE id = @id", MapChamado, c => P(c, "id", id))).FirstOrDefault();

    public async Task<int> SalvarChamadoAsync(Chamado c)
    {
        if (c.Id == 0)
        {
            var id = await Scalar($"INSERT INTO chamados ({ColsChamado}) VALUES {ValsChamado("")} RETURNING id", cmd => BindChamado(cmd, c));
            c.Id = Convert.ToInt32(id);
        }
        else
        {
            await Exec("""
                UPDATE chamados SET data=@data, protocolo=@protocolo, cpf_cnpj=@cpf, coop=@coop, tipo_fluxo=@fluxo,
                  operador=@operador, categoria=@categoria, encaminhado=@encaminhado, anotacoes=@anotacoes,
                  chamado_desvio=@desvio, chamado_act=@act, status=@status, criado_em=@criado_em, criado_por=@criado_por,
                  atualizado_em=@atualizado_em
                WHERE id=@id
                """, cmd => { BindChamado(cmd, c); P(cmd, "id", c.Id); });
        }
        return c.Id;
    }

    public Task ExcluirChamadoAsync(int id) => Exec("DELETE FROM chamados WHERE id=@id", c => P(c, "id", id));

    public async Task<int> InserirChamadosAsync(IReadOnlyList<Chamado> itens)
    {
        await using var cn = await Open();
        await using var tx = await cn.BeginTransactionAsync();
        foreach (var lote in itens.Chunk(250))
        {
            await using var cmd = cn.CreateCommand();
            cmd.Transaction = tx;
            var vals = new List<string>();
            for (var i = 0; i < lote.Length; i++) { BindChamado(cmd, lote[i], "_" + i); vals.Add(ValsChamado("_" + i)); }
            cmd.CommandText = $"INSERT INTO chamados ({ColsChamado}) VALUES {string.Join(",", vals)}";
            await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return itens.Count;
    }

    public async Task<HashSet<string>> ChavesChamadosAsync() =>
        (await Query("SELECT protocolo, data FROM chamados",
            r => ChavesDuplicidade.Chamado(new Chamado { Protocolo = S(r, "protocolo"), Data = D(r, "data") }))).ToHashSet();

    private async Task<int> ExcluirPeriodo(string tabela, string col, DateTime? de, DateTime? ate)
    {
        await using var cn = await Open();
        await using var cmd = cn.CreateCommand();
        cmd.CommandText = $"DELETE FROM {tabela}" + Range(col, de, ate, cmd);
        return await cmd.ExecuteNonQueryAsync();
    }

    public Task<int> ExcluirChamadosPeriodoAsync(DateTime? de, DateTime? ate) => ExcluirPeriodo("chamados", "data", de, ate);
    public Task<int> ExcluirDesviosPeriodoAsync(DateTime? de, DateTime? ate) => ExcluirPeriodo("desvios", "data_inspecao", de, ate);

    // ---------------------------------------------------------------- desvios
    private const string ColsDesvio =
        "data_inspecao, operador, cpf_cnpj, coop, tipo, data_execucao, origem, tipo_autorizacao, colaborador, tipo_erro, descricao, desconsiderado, ajustes, inspetor_time, coordenacao, lideranca, chamado_protocolo, chave_importacao, criado_em, criado_por";

    private static Desvio MapDesvio(DbDataReader r) => new()
    {
        Id = I(r, "id"), DataInspecao = D(r, "data_inspecao"), Operador = S(r, "operador"), CpfCnpj = S(r, "cpf_cnpj"),
        Coop = S(r, "coop"), Tipo = S(r, "tipo"), DataExecucao = DN(r, "data_execucao"), Origem = S(r, "origem"),
        TipoAutorizacao = S(r, "tipo_autorizacao"), Colaborador = S(r, "colaborador"), TipoErro = S(r, "tipo_erro"),
        Descricao = S(r, "descricao"), Desconsiderado = B(r, "desconsiderado"), Ajustes = S(r, "ajustes"),
        InspetorTime = S(r, "inspetor_time"), Coordenacao = S(r, "coordenacao"), Lideranca = S(r, "lideranca"),
        ChamadoProtocolo = S(r, "chamado_protocolo"), ChaveImportacao = S(r, "chave_importacao"),
        CriadoEm = D(r, "criado_em"), CriadoPor = S(r, "criado_por")
    };

    private static void BindDesvio(DbCommand cmd, Desvio d, string s = "")
    {
        PDate(cmd, "dt" + s, d.DataInspecao);
        P(cmd, "op" + s, d.Operador ?? "");
        P(cmd, "cpf" + s, d.CpfCnpj ?? "");
        P(cmd, "coop" + s, d.Coop ?? "");
        P(cmd, "tipo" + s, d.Tipo ?? "");
        PDate(cmd, "dtex" + s, d.DataExecucao);
        P(cmd, "origem" + s, d.Origem ?? "");
        P(cmd, "aut" + s, d.TipoAutorizacao ?? "");
        P(cmd, "colab" + s, d.Colaborador ?? "");
        P(cmd, "erro" + s, d.TipoErro ?? "");
        P(cmd, "desc" + s, d.Descricao ?? "");
        P(cmd, "descons" + s, d.Desconsiderado, DbType.Boolean);
        P(cmd, "ajustes" + s, d.Ajustes ?? "");
        P(cmd, "insp" + s, d.InspetorTime ?? "");
        P(cmd, "coord" + s, d.Coordenacao ?? "");
        P(cmd, "lider" + s, d.Lideranca ?? "");
        P(cmd, "prot" + s, d.ChamadoProtocolo ?? "");
        P(cmd, "chave" + s, d.ChaveImportacao ?? "");
        P(cmd, "criado_em" + s, d.CriadoEm);
        P(cmd, "criado_por" + s, d.CriadoPor ?? "");
    }

    private static string ValsDesvio(string s) =>
        $"(@dt{s}, @op{s}, @cpf{s}, @coop{s}, @tipo{s}, @dtex{s}, @origem{s}, @aut{s}, @colab{s}, @erro{s}, @desc{s}, @descons{s}, @ajustes{s}, @insp{s}, @coord{s}, @lider{s}, @prot{s}, @chave{s}, @criado_em{s}, @criado_por{s})";

    public async Task<List<Desvio>> ListarDesviosAsync(DateTime? de = null, DateTime? ate = null)
    {
        await using var cn = await Open();
        await using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT id, " + ColsDesvio + " FROM desvios" + Range("data_inspecao", de, ate, cmd) + " ORDER BY data_inspecao DESC, id DESC";
        var list = new List<Desvio>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(MapDesvio(r));
        return list;
    }

    public async Task<Desvio?> ObterDesvioAsync(int id) =>
        (await Query("SELECT id, " + ColsDesvio + " FROM desvios WHERE id=@id", MapDesvio, c => P(c, "id", id))).FirstOrDefault();

    public async Task<int> SalvarDesvioAsync(Desvio d)
    {
        if (d.Id == 0)
        {
            var id = await Scalar($"INSERT INTO desvios ({ColsDesvio}) VALUES {ValsDesvio("")} RETURNING id", c => BindDesvio(c, d));
            d.Id = Convert.ToInt32(id);
        }
        else
        {
            await Exec("""
                UPDATE desvios SET data_inspecao=@dt, operador=@op, cpf_cnpj=@cpf, coop=@coop, tipo=@tipo, data_execucao=@dtex,
                  origem=@origem, tipo_autorizacao=@aut, colaborador=@colab, tipo_erro=@erro, descricao=@desc,
                  desconsiderado=@descons, ajustes=@ajustes, inspetor_time=@insp, coordenacao=@coord, lideranca=@lider,
                  chamado_protocolo=@prot, chave_importacao=@chave, criado_em=@criado_em, criado_por=@criado_por
                WHERE id=@id
                """, c => { BindDesvio(c, d); P(c, "id", d.Id); });
        }
        return d.Id;
    }

    public Task ExcluirDesvioAsync(int id) => Exec("DELETE FROM desvios WHERE id=@id", c => P(c, "id", id));

    public async Task<int> InserirDesviosAsync(IReadOnlyList<Desvio> itens)
    {
        await using var cn = await Open();
        await using var tx = await cn.BeginTransactionAsync();
        foreach (var lote in itens.Chunk(200))
        {
            await using var cmd = cn.CreateCommand();
            cmd.Transaction = tx;
            var vals = new List<string>();
            for (var i = 0; i < lote.Length; i++) { BindDesvio(cmd, lote[i], "_" + i); vals.Add(ValsDesvio("_" + i)); }
            cmd.CommandText = $"INSERT INTO desvios ({ColsDesvio}) VALUES {string.Join(",", vals)}";
            await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return itens.Count;
    }

    public async Task<HashSet<string>> ChavesDesviosAsync() =>
        (await Query("SELECT id, " + ColsDesvio + " FROM desvios", MapDesvio))
            .Select(d => string.IsNullOrEmpty(d.ChaveImportacao) ? ChavesDuplicidade.Desvio(d) : d.ChaveImportacao)
            .ToHashSet();

    // ---------------------------------------------------------------- time
    private static MembroTime MapMembro(DbDataReader r) => new()
    {
        Id = I(r, "id"), Colaborador = S(r, "colaborador"), Inspetor = S(r, "inspetor"), Lideranca = S(r, "lideranca"),
        Coordenacao = S(r, "coordenacao"), Observacoes = S(r, "observacoes"), Ativo = B(r, "ativo")
    };

    public Task<List<MembroTime>> ListarTimeAsync() =>
        Query("SELECT * FROM time_membros ORDER BY colaborador", MapMembro);

    public async Task<int> SalvarMembroAsync(MembroTime m)
    {
        void Bind(DbCommand c)
        {
            P(c, "colab", m.Colaborador.Trim()); P(c, "insp", m.Inspetor ?? ""); P(c, "lider", m.Lideranca ?? "");
            P(c, "coord", m.Coordenacao ?? ""); P(c, "obs", m.Observacoes ?? ""); P(c, "ativo", m.Ativo, DbType.Boolean);
        }
        if (m.Id == 0)
        {
            var id = await Scalar("""
                INSERT INTO time_membros (colaborador, inspetor, lideranca, coordenacao, observacoes, ativo)
                VALUES (@colab, @insp, @lider, @coord, @obs, @ativo)
                ON CONFLICT (colaborador) DO UPDATE SET inspetor=EXCLUDED.inspetor, lideranca=EXCLUDED.lideranca,
                  coordenacao=EXCLUDED.coordenacao, observacoes=EXCLUDED.observacoes, ativo=EXCLUDED.ativo
                RETURNING id
                """, Bind);
            m.Id = Convert.ToInt32(id);
        }
        else
        {
            await Exec("""
                UPDATE time_membros SET colaborador=@colab, inspetor=@insp, lideranca=@lider, coordenacao=@coord,
                  observacoes=@obs, ativo=@ativo WHERE id=@id
                """, c => { Bind(c); P(c, "id", m.Id); });
        }
        return m.Id;
    }

    public Task ExcluirMembroAsync(int id) => Exec("DELETE FROM time_membros WHERE id=@id", c => P(c, "id", id));

    // ---------------------------------------------------------------- usuários
    private static Usuario MapUsuario(DbDataReader r) => new()
    {
        Id = I(r, "id"), Login = S(r, "login"), Nome = S(r, "nome"), Perfil = S(r, "perfil"),
        SenhaHash = S(r, "senha_hash"), Ativo = B(r, "ativo")
    };

    public Task<List<Usuario>> ListarUsuariosAsync() => Query("SELECT * FROM usuarios ORDER BY nome", MapUsuario);

    public async Task<Usuario?> ObterUsuarioPorLoginAsync(string login) =>
        (await Query("SELECT * FROM usuarios WHERE lower(login) = lower(@l)", MapUsuario, c => P(c, "l", login.Trim()))).FirstOrDefault();

    public async Task<int> SalvarUsuarioAsync(Usuario u)
    {
        void Bind(DbCommand c)
        {
            P(c, "login", u.Login.Trim()); P(c, "nome", u.Nome ?? ""); P(c, "perfil", u.Perfil ?? Perfis.Operador);
            P(c, "hash", u.SenhaHash ?? ""); P(c, "ativo", u.Ativo, DbType.Boolean);
        }
        if (u.Id == 0)
            u.Id = Convert.ToInt32(await Scalar("INSERT INTO usuarios (login, nome, perfil, senha_hash, ativo) VALUES (@login, @nome, @perfil, @hash, @ativo) RETURNING id", Bind));
        else
            await Exec("UPDATE usuarios SET login=@login, nome=@nome, perfil=@perfil, senha_hash=@hash, ativo=@ativo WHERE id=@id", c => { Bind(c); P(c, "id", u.Id); });
        return u.Id;
    }

    public Task ExcluirUsuarioAsync(int id) => Exec("DELETE FROM usuarios WHERE id=@id", c => P(c, "id", id));

    // ---------------------------------------------------------------- auditoria
    public Task RegistrarAuditoriaAsync(AuditoriaEvento e) =>
        Exec("INSERT INTO auditoria (quando, usuario, acao, entidade, referencia, detalhe, ip) VALUES (@q, @u, @a, @e, @r, @d, @ip)", c =>
        {
            P(c, "q", e.Quando); P(c, "u", e.Usuario ?? ""); P(c, "a", e.Acao ?? ""); P(c, "e", e.Entidade ?? "");
            P(c, "r", e.Referencia ?? ""); P(c, "d", e.Detalhe ?? ""); P(c, "ip", e.Ip ?? "");
        });

    private static string WhereAuditoria(FiltroAuditoria f, DbCommand cmd)
    {
        var w = new List<string>();
        var (ini, fim) = f.IntervaloUtc();
        if (ini is not null) { w.Add("quando >= @ini"); P(cmd, "ini", ini.Value); }
        if (fim is not null) { w.Add("quando < @fim"); P(cmd, "fim", fim.Value); }
        if (!string.IsNullOrWhiteSpace(f.Usuario)) { w.Add("lower(usuario) = lower(@usr)"); P(cmd, "usr", f.Usuario.Trim()); }
        if (!string.IsNullOrWhiteSpace(f.Acao)) { w.Add("acao = @acao"); P(cmd, "acao", f.Acao); }
        if (!string.IsNullOrWhiteSpace(f.Busca))
        {
            w.Add("(detalhe ILIKE @b OR referencia ILIKE @b OR entidade ILIKE @b OR usuario ILIKE @b)");
            P(cmd, "b", "%" + f.Busca.Trim().Replace("%", "").Replace("_", "\\_") + "%");
        }
        return w.Count == 0 ? "" : " WHERE " + string.Join(" AND ", w);
    }

    public async Task<(List<AuditoriaEvento> Itens, int Total)> ConsultarAuditoriaAsync(FiltroAuditoria f, int skip, int take)
    {
        await using var cn = await Open();
        int total;
        await using (var c1 = cn.CreateCommand())
        {
            c1.CommandText = "SELECT count(*) FROM auditoria" + WhereAuditoria(f, c1);
            total = Convert.ToInt32(await c1.ExecuteScalarAsync());
        }
        var itens = new List<AuditoriaEvento>();
        if (take > 0)
        {
            await using var c2 = cn.CreateCommand();
            c2.CommandText = "SELECT id, quando, usuario, acao, entidade, referencia, detalhe, ip FROM auditoria" + WhereAuditoria(f, c2) +
                             " ORDER BY quando DESC, id DESC OFFSET @skip LIMIT @take";
            P(c2, "skip", skip); P(c2, "take", take);
            await using var r = await c2.ExecuteReaderAsync();
            while (await r.ReadAsync())
                itens.Add(new AuditoriaEvento
                {
                    Id = r.GetInt64(0), Quando = r.GetDateTime(1), Usuario = r.GetString(2), Acao = r.GetString(3),
                    Entidade = r.GetString(4), Referencia = r.GetString(5), Detalhe = r.GetString(6), Ip = r.GetString(7)
                });
        }
        return (itens, total);
    }

    public async Task<(List<string> Usuarios, List<string> Acoes)> OpcoesAuditoriaAsync() =>
        (await Query("SELECT DISTINCT usuario FROM auditoria WHERE usuario <> '' ORDER BY 1", r => r.GetString(0)),
         await Query("SELECT DISTINCT acao FROM auditoria ORDER BY 1", r => r.GetString(0)));

    // ---------------------------------------------------------------- armazenamento
    public async Task<InfoArmazenamento> ObterArmazenamentoAsync()
    {
        var tabelas = new (string nome, string rotulo)[]
        {
            ("chamados", "Chamados"), ("desvios", "Desvios"), ("auditoria", "Auditoria"),
            ("time_membros", "Colaboradores"), ("usuarios", "Usuários"), ("dp_keys", "Chaves de login")
        };
        var info = new InfoArmazenamento { Provedor = "PostgreSQL" };
        await using var cn = await Open();
        await using (var c = cn.CreateCommand())
        {
            c.CommandText = "SELECT pg_database_size(current_database()), version()";
            await using var r = await c.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                info.BytesTotal = r.GetInt64(0);
                var v = r.GetString(1);
                info.Provedor = "PostgreSQL " + v.Split(' ').ElementAtOrDefault(1);
            }
        }
        foreach (var (nome, rotulo) in tabelas)
        {
            await using var c = cn.CreateCommand();
            c.CommandText = $"SELECT (SELECT count(*) FROM {nome}), pg_total_relation_size('{nome}')";
            await using var r = await c.ExecuteReaderAsync();
            if (await r.ReadAsync()) info.Tabelas.Add(new TabelaArmazenamento(nome, rotulo, r.GetInt64(0), r.GetInt64(1)));
        }
        return info;
    }

    // ---------------------------------------------------------------- data protection keys
    public IReadOnlyList<string> ListarChavesProtecao() =>
        Query("SELECT xml FROM dp_keys", r => r.GetString(0)).GetAwaiter().GetResult();

    public void SalvarChaveProtecao(string nome, string xml) =>
        Exec("INSERT INTO dp_keys (nome, xml) VALUES (@n, @x) ON CONFLICT (nome) DO UPDATE SET xml = EXCLUDED.xml",
            c => { P(c, "n", nome); P(c, "x", xml); }).GetAwaiter().GetResult();
}

public static class PgConnectionFactory
{
    /// <summary>Converte a DATABASE_URL do Render (postgres://user:pass@host:port/db) em connection string.</summary>
    public static string FromUrl(string url)
    {
        if (!url.StartsWith("postgres", StringComparison.OrdinalIgnoreCase)) return url; // já é connection string
        var uri = new Uri(url);
        var userInfo = uri.UserInfo.Split(':', 2);
        var user = Uri.UnescapeDataString(userInfo[0]);
        var pass = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
        var port = uri.Port > 0 ? uri.Port : 5432;
        var db = uri.AbsolutePath.TrimStart('/');
        // Host interno do Render (sem ponto) não usa SSL; o externo exige.
        var ssl = uri.Host.Contains('.') ? "Require" : "Prefer";
        return $"Host={uri.Host};Port={port};Database={db};Username={user};Password={pass};SSL Mode={ssl};Pooling=true;Maximum Pool Size=20";
    }

    public static Func<DbConnection> Create(string connectionString)
    {
#if NO_NPGSQL
        throw new InvalidOperationException("Build sem Npgsql: remova -p:NoNpgsql=true para usar PostgreSQL.");
#else
        return () => new Npgsql.NpgsqlConnection(connectionString);
#endif
    }
}
