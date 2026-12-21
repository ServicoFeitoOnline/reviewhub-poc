using ReviewHub.DTOs;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoSenhas
{
    Task<ResultadoConviteDTO> ConvidarAsync(string id, CancellationToken token);

    Task<ResultadoConviteDTO> GerarRecuperacaoLocalAsync(string id, CancellationToken token);

    Task DefinirAsync(DefinirSenhaDTO dados, CancellationToken token);

    Task AlterarAsync(AlterarSenhaDTO dados, CancellationToken token);
}
