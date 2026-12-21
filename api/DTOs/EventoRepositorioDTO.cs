namespace ReviewHub.DTOs;

public sealed record EventoRepositorioDTO(int IdExterno, bool Encerrado, DateTimeOffset? OcorridoEm = null);
