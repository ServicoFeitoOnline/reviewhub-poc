using ReviewHub.Dominio;

namespace ReviewHub.Servicos.Local;

internal static class RegrasLocais
{
    internal static string Descricao(DefinicaoRegra regra) => regra.Codigo switch
    {
        CodigosRegra.Arquitetura =>
            "O cálculo de desconto deve ficar no domínio ou no serviço de pedidos. Não calcule descontos no controller ou na tela.",
        CodigosRegra.Negocio =>
            "Verifique se o percentual de desconto corresponde à campanha vigente. Em caso de dúvida, peça confirmação.",
        _ => regra.Descricao
    };
}
