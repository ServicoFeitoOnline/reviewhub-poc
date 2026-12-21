using ReviewHub.Dominio;
using ReviewHub.Servicos;

namespace ReviewHub.Tests.Servicos;

public sealed class CatalogoRegrasTests
{
    [Fact]
    public void ProjetoRealIniciaSemRegrasDeExemploEMantemAvisoDeTesteAusente()
    {
        List<RegraProjeto> regras = CatalogoRegras.ParaProjeto("juridico");

        Assert.DoesNotContain(regras, regra => regra.Descricao.Contains("desconto"));
        Assert.False(regras.Single(regra => regra.Codigo == CodigosRegra.Arquitetura).Ativa);
        Assert.False(regras.Single(regra => regra.Codigo == CodigosRegra.Negocio).Ativa);
        Assert.True(regras.Single(regra => regra.Codigo == CodigosRegra.TesteAusente).Ativa);
        DefinicaoRegra teste = CatalogoRegras.Obter(CodigosRegra.TesteAusente);
        Assert.Equal(EstadoRevisao.Aviso, CatalogoRegras.NivelDaFalha(teste));
    }
}
