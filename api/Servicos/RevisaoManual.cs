using ReviewHub.Dominio;

namespace ReviewHub.Servicos;

internal static class RevisaoManual
{
    public const string Identificador = "ai-manual";

    public static bool AguardandoDecisao(Verificacao verificacao)
    {
        return verificacao.Id == Identificador &&
               verificacao.Origem == OrigemVerificacao.IA &&
               verificacao.Nivel == EstadoRevisao.Pendente &&
               verificacao.Resolucao is null;
    }

    public static Verificacao CriarPendencia()
    {
        return new Verificacao(
            Id: Identificador,
            Origem: OrigemVerificacao.IA,
            Nivel: EstadoRevisao.Pendente,
            Regra: "IA",
            Titulo: "Revisão humana",
            Detalhe: "A IA não concluiu a análise após as tentativas automáticas. " +
                     "Um administrador deve revisar o código.",
            Sugestao: "Confira as alterações no repositório e registre sua conclusão. " +
                      "As verificações da CI continuam valendo.");
    }

    public static RegistroRevisao? Encaminhar(RegistroRevisao registro, Entrega entrega, DateTimeOffset agora)
    {
        Revisao atual = registro.Revisao;

        if (atual.Encerrada ||
            atual.ProjetoId != entrega.ProjetoId ||
            atual.Id != entrega.RevisaoId ||
            atual.IdExterno != entrega.IdExterno ||
            atual.Sha != entrega.Sha)
        {
            return null;
        }

        int indice = atual.Verificacoes.FindIndex(AguardandoAnaliseAutomatica);
        if (indice < 0)
        {
            return null;
        }

        // Preserva a CI e todas as verificações já concluídas.
        List<Verificacao> verificacoes = [.. atual.Verificacoes];
        verificacoes[indice] = CriarPendencia();

        Revisao nova = FluxoRevisao.Revisar(atual, atual.Sha, verificacoes, agora);
        return FluxoRevisao.AtualizarRegistro(registro, nova);
    }

    private static bool AguardandoAnaliseAutomatica(Verificacao verificacao)
    {
        return verificacao.Id != Identificador &&
               verificacao.Origem == OrigemVerificacao.IA &&
               verificacao.Nivel == EstadoRevisao.Pendente &&
               verificacao.Resolucao is null;
    }
}
