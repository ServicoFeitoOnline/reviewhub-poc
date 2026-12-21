using System.Text.Json;
using Dapper;
using Npgsql;
using ReviewHub.Dominio;
using ReviewHub.Servicos;
using ReviewHub.Servicos.Local;

namespace ReviewHub.Dados.CargaInicial;

internal static class CargaLocal
{
    internal static Task InserirAsync(NpgsqlConnection conexao, NpgsqlTransaction transacao, string sql)
    {
        // O SQL recebe as regras e os cenários da aplicação no mesmo formato dos registros persistidos.
        string regras = JsonSerializer.Serialize(CatalogoRegras.Definicoes.Select(regra => new
        {
            Code = regra.Codigo,
            Description = RegrasLocais.Descricao(regra)
        }));
        IEnumerable<Revisao> historico = RevisoesLocais.CargaInicial(DateTimeOffset.UtcNow);
        string revisoes = JsonSerializer.Serialize(historico.Select(revisao => new
        {
            revisao.Id,
            ProjectId = revisao.ProjetoId,
            AuthorId = revisao.AutorId,
            Version = RegistroRevisao.VersaoInicial,
            Value = revisao
        }));

        return conexao.ExecuteAsync(sql, new { rules = regras, reviews = revisoes }, transacao);
    }
}
