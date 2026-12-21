using ReviewHub.Dominio;

namespace ReviewHub.Servicos.Local;

internal static class RegrasLocais
{
    internal static string Descricao(DefinicaoRegra regra)
    {
        switch (regra.Codigo)
        {
            case CodigosRegra.Arquitetura:
                return "O cálculo de desconto deve ficar no domínio ou no serviço de pedidos. " +
                    "Não calcule descontos no controller ou na tela.";

            case CodigosRegra.Negocio:
                return "Verifique se o percentual de desconto corresponde à campanha vigente. " +
                    "Em caso de dúvida, peça confirmação.";

            default:
                return regra.Descricao;
        }
    }
}
