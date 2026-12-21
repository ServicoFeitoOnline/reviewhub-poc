using ReviewHub.Integracoes;

namespace ReviewHub.Tests.Integracoes;

public sealed class DiffRevisaoTests
{
    [Fact]
    public void TrechoVemDaLinhaAdicionadaNoDiff()
    {
        DiffRevisao diff = new("""
            diff --git a/Conta.cs b/Conta.cs
            --- a/Conta.cs
            +++ b/Conta.cs
            @@ -10,2 +10,2 @@
             Calcular();
            -Antigo();
            +Novo();
            """);

        LocalCodigo local = diff.Localizar(1);

        Assert.Equal("Conta.cs", local.Caminho);
        Assert.Equal(11, local.Linha);
        Assert.Equal("Novo();", local.Codigo);
        Assert.Throws<IntegracaoException>(() => diff.Localizar(2));
    }
}
