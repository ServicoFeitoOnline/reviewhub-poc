using ReviewHub.Dominio;

namespace ReviewHub.Servicos;

internal static class RevisaoManual
{
    public const string Identificador = "ai-manual";

    public static bool AguardandoDecisao(Verificacao item) => item is
    {
        Id: Identificador,
        Origem: OrigemVerificacao.IA,
        Nivel: EstadoRevisao.Pendente,
        Resolucao: null
    };

    public static Verificacao CriarPendencia() => new(
        Identificador, OrigemVerificacao.IA, EstadoRevisao.Pendente, "IA", "Revisão humana",
        "A IA não concluiu a análise após as tentativas automáticas. Um administrador deve revisar o código.",
        Sugestao: "Confira as alterações no repositório e registre sua conclusão. As verificações da CI continuam valendo.");

    public static RegistroRevisao? Encaminhar(RegistroRevisao registro, Entrega entrega, DateTimeOffset agora)
    {
        Revisao atual = registro.Revisao;
        if (atual.Encerrada || atual.Sha != entrega.Sha || atual.IdExterno != entrega.IdExterno ||
            atual.ProjetoId != entrega.ProjetoId || atual.Id != entrega.RevisaoId)
        {
            return null;
        }

        // Nunca substitua um achado real ou uma análise que já tenha sido concluída.
        int indice = atual.Verificacoes.FindIndex(item =>
            item.Origem == OrigemVerificacao.IA && item.Nivel == EstadoRevisao.Pendente &&
            item.Id != Identificador && item.Resolucao is null);
        if (indice < 0) return null;

        List<Verificacao> verificacoes = [.. atual.Verificacoes];
        verificacoes[indice] = CriarPendencia();
        Revisao nova = FluxoRevisao.Revisar(atual, atual.Sha, verificacoes, agora);
        return FluxoRevisao.AtualizarRegistro(registro, nova);
    }
}
