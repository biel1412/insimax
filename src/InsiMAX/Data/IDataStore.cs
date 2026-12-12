using InsiMAX.Models;

namespace InsiMAX.Data;

public interface IDataStore
{
    Task InitAsync();

    // Chamados
    Task<List<Chamado>> ListarChamadosAsync(DateTime? de = null, DateTime? ate = null);
    Task<Chamado?> ObterChamadoAsync(int id);
    Task<int> SalvarChamadoAsync(Chamado c);
    Task ExcluirChamadoAsync(int id);
    Task<int> InserirChamadosAsync(IReadOnlyList<Chamado> itens);
    Task<HashSet<string>> ChavesChamadosAsync();
    Task<int> ExcluirChamadosPeriodoAsync(DateTime? de, DateTime? ate);

    // Desvios
    Task<List<Desvio>> ListarDesviosAsync(DateTime? de = null, DateTime? ate = null);
    Task<Desvio?> ObterDesvioAsync(int id);
    Task<int> SalvarDesvioAsync(Desvio d);
    Task ExcluirDesvioAsync(int id);
    Task<int> InserirDesviosAsync(IReadOnlyList<Desvio> itens);
    Task<HashSet<string>> ChavesDesviosAsync();
    Task<int> ExcluirDesviosPeriodoAsync(DateTime? de, DateTime? ate);

    // Times
    Task<List<MembroTime>> ListarTimeAsync();
    Task<int> SalvarMembroAsync(MembroTime m);
    Task ExcluirMembroAsync(int id);

    // Usuários
    Task<List<Usuario>> ListarUsuariosAsync();
    Task<Usuario?> ObterUsuarioPorLoginAsync(string login);
    Task<int> SalvarUsuarioAsync(Usuario u);
    Task ExcluirUsuarioAsync(int id);

    // Auditoria
    Task RegistrarAuditoriaAsync(AuditoriaEvento e);
    Task<(List<AuditoriaEvento> Itens, int Total)> ConsultarAuditoriaAsync(FiltroAuditoria f, int skip, int take);
    Task<(List<string> Usuarios, List<string> Acoes)> OpcoesAuditoriaAsync();

    // Armazenamento
    Task<InfoArmazenamento> ObterArmazenamentoAsync();

    // Chaves de proteção de dados (cookies de login sobrevivem a reinícios)
    IReadOnlyList<string> ListarChavesProtecao();
    void SalvarChaveProtecao(string nome, string xml);
}

public static class ChavesDuplicidade
{
    public static string Chamado(Chamado c) => $"{c.Protocolo.Trim().ToUpperInvariant()}|{c.Data:yyyy-MM-dd}";

    public static string Desvio(Desvio d)
    {
        var doc = new string(d.CpfCnpj.Where(char.IsDigit).ToArray());
        var desc = new string(d.Descricao.ToLowerInvariant().Where(char.IsLetterOrDigit).Take(80).ToArray());
        return $"{d.DataInspecao:yyyy-MM-dd}|{doc}|{d.Colaborador.Trim().ToLowerInvariant()}|{desc}";
    }
}
