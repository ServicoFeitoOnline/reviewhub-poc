using System.Text.Json;
using Dapper;
using Npgsql;
using ReviewHub.Dominio;

namespace ReviewHub.Dados.CargaInicial;

internal static class CargaLocal
{
    internal static Task InserirAsync(NpgsqlConnection conexao, NpgsqlTransaction transacao, string sql)
    {
        // O SQL recebe as regras e os cenários da aplicação no mesmo formato dos registros persistidos.
        string regras = JsonSerializer.Serialize(CatalogoRegras.Definicoes.Select(regra => new
        {
            Code = regra.Codigo,
            Description = regra.Descricao
        }));
        IEnumerable<RegistroRevisao> registros = RevisoesLocais.CargaInicial(DateTimeOffset.UtcNow)
            .Select(revisao => new RegistroRevisao(revisao));
        string revisoes = JsonSerializer.Serialize(registros.Select(registro => new
        {
            registro.Id,
            ProjectId = registro.ProjetoId,
            AuthorId = registro.AutorId,
            Version = registro.Versao,
            Value = registro.Revisao
        }));

        return conexao.ExecuteAsync(sql, new { rules = regras, reviews = revisoes }, transacao);
    }
}
