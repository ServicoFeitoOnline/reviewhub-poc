using ReviewHub.Dominio;
using ReviewHub.Servicos;

namespace ReviewHub.Tests.Servicos;

public sealed class FluxoRevisaoTests
{
    private static readonly AutorRevisao Autor = new("ana", "Ana", Administrador: true);
    private static readonly AutorRevisao Lider = new("rafa", "Rafael", Administrador: true);
    private static readonly DateTimeOffset Agora = DateTimeOffset.UnixEpoch;
    private static readonly Verificacao Ci = new("ci", OrigemVerificacao.CI, EstadoRevisao.Aprovado,
        "CI", "Compilação e testes concluídos", "");
    private static readonly Verificacao Ia = new("ia", OrigemVerificacao.IA, EstadoRevisao.Aprovado,
        "IA", "Análise concluída", "");
    private static readonly Verificacao Bloqueio = new("camada", OrigemVerificacao.IA, EstadoRevisao.Bloqueado,
        CodigosRegra.Arquitetura, "Regra fora do serviço", "", "Exemplo.cs", 10);

    [Fact]
    public void SoAprovaAutomaticamenteQuandoAmbasAsOrigensConcluem()
    {
        Revisao pendente = Criar(Ci);
        Assert.Equal(EstadoRevisao.Pendente, SituacaoRevisao.Calcular(pendente).Estado);

        Revisao aprovada = FluxoRevisao.Revisar(pendente, pendente.Sha, [Ci, Ia], Agora);
        Assert.Equal(EstadoRevisao.Aprovado, SituacaoRevisao.Calcular(aprovada).Estado);
        Assert.Equal(TipoEvento.Aprovacao, aprovada.Historico.Last().Tipo);
    }

    [Fact]
    public void AdministradorNaoPodeAprovarSuaPropriaExcecao()
    {
        Revisao solicitada = SolicitarExcecao();

        Assert.Throws<AcessoNegadoException>(() =>
            FluxoRevisao.Aplicar(solicitada, Autor, AcaoRevisao.Aceitar, Bloqueio.Id, "Justificativa", Agora));
    }

    [Theory]
    [InlineData(AcaoRevisao.Solicitar)]
    [InlineData(AcaoRevisao.Aceitar)]
    [InlineData(AcaoRevisao.Recusar)]
    public void ExigeJustificativaEmCadaDecisaoDeExcecao(AcaoRevisao acao)
    {
        bool solicitacao = acao == AcaoRevisao.Solicitar;
        Revisao revisao = solicitacao ? Criar(Ci, Bloqueio) : SolicitarExcecao();
        AutorRevisao usuario = solicitacao ? Autor : Lider;

        Assert.Throws<RegraNegocioException>(() =>
            FluxoRevisao.Aplicar(revisao, usuario, acao, Bloqueio.Id, "   ", Agora));
    }

    [Fact]
    public void AceiteValeSomenteParaOMesmoCommitEAchadosIguais()
    {
        Revisao aprovada = FluxoRevisao.Aplicar(SolicitarExcecao(), Lider, AcaoRevisao.Aceitar,
            Bloqueio.Id, "Conferi o cálculo no serviço.", Agora);
        Revisao repetida = FluxoRevisao.Revisar(aprovada, aprovada.Sha, [Ci, Bloqueio], Agora);
        Revisao alterada = FluxoRevisao.Revisar(aprovada, aprovada.Sha, [Ci, Bloqueio with { Linha = 11 }], Agora);
        Revisao novoCommit = FluxoRevisao.Revisar(aprovada, "novo-commit", aprovada.Verificacoes, Agora);

        Assert.Equal(EstadoRevisao.Aprovado, SituacaoRevisao.Calcular(repetida).Estado);
        Assert.Contains("exceção aceita", repetida.Historico.Last().Texto);
        Assert.Equal(EstadoRevisao.Bloqueado, SituacaoRevisao.Calcular(alterada).Estado);
        Assert.Equal(EstadoRevisao.Bloqueado, SituacaoRevisao.Calcular(novoCommit).Estado);
        Assert.Contains(novoCommit.Historico, evento => evento.Acao == AcaoRevisao.Aceitar);
    }

    [Fact]
    public void RecusaEncerraPedidoEMantemBloqueio()
    {
        Revisao recusada = FluxoRevisao.Aplicar(SolicitarExcecao(), Lider, AcaoRevisao.Recusar,
            Bloqueio.Id, "É necessário mover o cálculo.", Agora);

        SituacaoRevisao situacao = SituacaoRevisao.Calcular(recusada);
        Assert.False(situacao.TemSolicitacao);
        Assert.Equal(EstadoRevisao.Bloqueado, situacao.Estado);
    }

    [Fact]
    public void RevisaoHumanaExigeOutroAdministradorJustificativaECiValida()
    {
        Verificacao falha = Ci with { Nivel = EstadoRevisao.Bloqueado };
        Verificacao manual = RevisaoManual.CriarPendencia();
        Revisao revisao = Criar(falha, manual);

        Assert.Empty(FluxoRevisao.AcoesDisponiveis(revisao, Autor, manual.Id));
        Assert.Throws<RegraNegocioException>(() =>
            FluxoRevisao.Aplicar(revisao, Lider, AcaoRevisao.Manual, manual.Id, null, Agora));

        Revisao conferida = FluxoRevisao.Aplicar(revisao, Lider, AcaoRevisao.Manual,
            manual.Id, "Li as alterações no GitLab.", Agora);
        SituacaoRevisao resultado = SituacaoRevisao.Calcular(conferida);

        Assert.Equal(EstadoRevisao.Aprovado, resultado.EstadoIa);
        Assert.Equal(EstadoRevisao.Bloqueado, resultado.Estado);
        Assert.False(resultado.TemSolicitacao);
        Assert.Empty(FluxoRevisao.AcoesDisponiveis(conferida, Lider, manual.Id));
    }

    private static Revisao Criar(params Verificacao[] verificacoes) =>
        FluxoRevisao.Criar(1, "api", Autor, "Incluir item", "feature", "main", "commit",
            [.. verificacoes], Agora, idExterno: 45);

    private static Revisao SolicitarExcecao() =>
        FluxoRevisao.Aplicar(Criar(Ci, Bloqueio), Autor, AcaoRevisao.Solicitar,
            Bloqueio.Id, "A regra já está no serviço.", Agora);
}
