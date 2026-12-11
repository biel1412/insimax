using InsiMAX.Models;

namespace InsiMAX.Services;

public class FiltroChamados
{
    public DateTime? De { get; set; }
    public DateTime? Ate { get; set; }
    public string? Operador { get; set; }
    public string? TipoFluxo { get; set; }
    public string? Status { get; set; }
    public string? Categoria { get; set; }
    public string? Busca { get; set; }
    public bool SomenteDesvio { get; set; }
    public bool SomenteAct { get; set; }

    public IEnumerable<Chamado> Aplicar(IEnumerable<Chamado> q)
    {
        if (!string.IsNullOrWhiteSpace(Operador)) q = q.Where(c => c.Operador.Equals(Operador, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(TipoFluxo)) q = q.Where(c => c.TipoFluxo.Equals(TipoFluxo, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(Status)) q = q.Where(c => c.Status == Status);
        if (!string.IsNullOrWhiteSpace(Categoria)) q = q.Where(c => c.Categoria.Equals(Categoria, StringComparison.OrdinalIgnoreCase));
        if (SomenteDesvio) q = q.Where(c => c.TemDesvio);
        if (SomenteAct) q = q.Where(c => c.TemAct);
        if (!string.IsNullOrWhiteSpace(Busca))
        {
            var b = Busca.Trim();
            var dig = new string(b.Where(char.IsDigit).ToArray());
            q = q.Where(c =>
                c.Protocolo.Contains(b, StringComparison.OrdinalIgnoreCase) ||
                c.Coop.Contains(b, StringComparison.OrdinalIgnoreCase) ||
                c.Anotacoes.Contains(b, StringComparison.OrdinalIgnoreCase) ||
                c.ChamadoDesvio.Contains(b, StringComparison.OrdinalIgnoreCase) ||
                (dig.Length >= 3 && new string(c.CpfCnpj.Where(char.IsDigit).ToArray()).Contains(dig)));
        }
        return q;
    }

    public Dictionary<string, string?> Rota() => new()
    {
        ["De"] = De?.ToString("yyyy-MM-dd"), ["Ate"] = Ate?.ToString("yyyy-MM-dd"), ["Operador"] = Operador,
        ["TipoFluxo"] = TipoFluxo, ["Status"] = Status, ["Categoria"] = Categoria, ["Busca"] = Busca,
        ["SomenteDesvio"] = SomenteDesvio ? "true" : null, ["SomenteAct"] = SomenteAct ? "true" : null
    };

    public string Descricao()
    {
        var p = new List<string>();
        if (De is not null || Ate is not null) p.Add($"Período: {De:dd/MM/yyyy} a {Ate:dd/MM/yyyy}");
        if (!string.IsNullOrWhiteSpace(Operador)) p.Add($"Operador: {Operador}");
        if (!string.IsNullOrWhiteSpace(TipoFluxo)) p.Add($"Fluxo: {TipoFluxo}");
        if (!string.IsNullOrWhiteSpace(Status)) p.Add($"Status: {Status}");
        if (!string.IsNullOrWhiteSpace(Categoria)) p.Add($"Categoria: {Categoria}");
        if (!string.IsNullOrWhiteSpace(Busca)) p.Add($"Busca: \"{Busca}\"");
        if (SomenteDesvio) p.Add("Somente com desvio");
        if (SomenteAct) p.Add("Somente encaminhados ao ACT");
        return p.Count == 0 ? "Todos os registros" : string.Join(" · ", p);
    }
}

public class FiltroDesvios
{
    public DateTime? De { get; set; }
    public DateTime? Ate { get; set; }
    public string? Operador { get; set; }
    public string? Colaborador { get; set; }
    public string? Coordenacao { get; set; }
    public string? TipoErro { get; set; }
    public string? Origem { get; set; }
    public string? TipoAutorizacao { get; set; }
    public string? Busca { get; set; }
    public bool OcultarDesconsiderados { get; set; }

    public IEnumerable<Desvio> Aplicar(IEnumerable<Desvio> q)
    {
        if (!string.IsNullOrWhiteSpace(Operador)) q = q.Where(d => d.Operador.Equals(Operador, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(Colaborador)) q = q.Where(d => d.Colaborador.Equals(Colaborador, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(Coordenacao)) q = q.Where(d => d.Coordenacao.Equals(Coordenacao, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(TipoErro)) q = q.Where(d => d.TipoErro == TipoErro);
        if (!string.IsNullOrWhiteSpace(Origem)) q = q.Where(d => d.Origem == Origem);
        if (!string.IsNullOrWhiteSpace(TipoAutorizacao)) q = q.Where(d => d.TipoAutorizacao.Equals(TipoAutorizacao, StringComparison.OrdinalIgnoreCase));
        if (OcultarDesconsiderados) q = q.Where(d => !d.Desconsiderado);
        if (!string.IsNullOrWhiteSpace(Busca))
        {
            var b = Busca.Trim();
            var dig = new string(b.Where(char.IsDigit).ToArray());
            q = q.Where(d =>
                d.Descricao.Contains(b, StringComparison.OrdinalIgnoreCase) ||
                d.Coop.Contains(b, StringComparison.OrdinalIgnoreCase) ||
                d.Colaborador.Contains(b, StringComparison.OrdinalIgnoreCase) ||
                d.ChamadoProtocolo.Contains(b, StringComparison.OrdinalIgnoreCase) ||
                (dig.Length >= 3 && new string(d.CpfCnpj.Where(char.IsDigit).ToArray()).Contains(dig)));
        }
        return q;
    }

    public Dictionary<string, string?> Rota() => new()
    {
        ["De"] = De?.ToString("yyyy-MM-dd"), ["Ate"] = Ate?.ToString("yyyy-MM-dd"), ["Operador"] = Operador,
        ["Colaborador"] = Colaborador, ["Coordenacao"] = Coordenacao, ["TipoErro"] = TipoErro, ["Origem"] = Origem,
        ["TipoAutorizacao"] = TipoAutorizacao, ["Busca"] = Busca, ["OcultarDesconsiderados"] = OcultarDesconsiderados ? "true" : null
    };

    public string Descricao()
    {
        var p = new List<string>();
        if (De is not null || Ate is not null) p.Add($"Período: {De:dd/MM/yyyy} a {Ate:dd/MM/yyyy}");
        if (!string.IsNullOrWhiteSpace(Operador)) p.Add($"Operador: {Operador}");
        if (!string.IsNullOrWhiteSpace(Colaborador)) p.Add($"Colaborador: {Colaborador}");
        if (!string.IsNullOrWhiteSpace(Coordenacao)) p.Add($"Coordenação: {Coordenacao}");
        if (!string.IsNullOrWhiteSpace(TipoErro)) p.Add($"Erro: {TipoErro}");
        if (!string.IsNullOrWhiteSpace(Origem)) p.Add($"Origem: {Origem}");
        if (!string.IsNullOrWhiteSpace(TipoAutorizacao)) p.Add($"Autorização: {TipoAutorizacao}");
        if (!string.IsNullOrWhiteSpace(Busca)) p.Add($"Busca: \"{Busca}\"");
        if (OcultarDesconsiderados) p.Add("Sem desconsiderados");
        return p.Count == 0 ? "Todos os registros" : string.Join(" · ", p);
    }
}
