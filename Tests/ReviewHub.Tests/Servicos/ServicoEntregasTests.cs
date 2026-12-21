using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Tests.Servicos;

public sealed class ServicoEntregasTests
{
    private const int UltimaTentativaAutomatica = 3;

    [Theory]
    [InlineData(0, true, false)]
    [InlineData(UltimaTentativaAutomatica, false, false)]
    [InlineData(UltimaTentativaAutomatica, true, true)]
    public async Task SoEncaminhaParaRevisaoHumanaDepoisDeEsgotarTentativasDaIa(
        int tentativasAnteriores, bool falhaDeAnalise, bool deveEncaminhar)
    {
        Projeto projeto = new()
        {
            Id = "api",
            Nome = "Contratos",
            Plataforma = "GitLab",
            Repositorio = "equipe/api",
            Pipeline = "GitLab CI",
            Tecnologia = "C#",
            EmailResponsavel = "lider@example.org"
        };
        Verificacao ci = new("ci", OrigemVerificacao.CI, EstadoRevisao.Aprovado, "CI", "Concluída", "");
        Verificacao ia = new("ai-pending", OrigemVerificacao.IA, EstadoRevisao.Pendente, "IA", "Aguardando", "");
        Revisao revisao = new(1, projeto.Id, "ana", "Remover legado", "ajuste", "main", "commit",
            DateTimeOffset.UnixEpoch, [ci, ia], [], IdExterno: 42);
        Entrega entrega = FabricaEntregas.ParaRevisao(revisao, TipoEntrega.Analise);
        entrega.Tentativas = tentativasAnteriores;

        IRepositorioEntregas entregas = Substitute.For<IRepositorioEntregas>();
        IRepositorioRevisoes revisoes = Substitute.For<IRepositorioRevisoes>();
        IRepositorioProjetos projetos = Substitute.For<IRepositorioProjetos>();
        IServicoSincronizacao sincronizacao = Substitute.For<IServicoSincronizacao>();
        entregas.ObterProximaAsync(Arg.Any<DateTime>(), default).Returns(entrega);
        entregas.ObterAsync(entrega.Id, default).Returns(entrega);
        revisoes.ObterAsync(revisao.Id, default).Returns(new RegistroRevisao(revisao));
        projetos.ObterComRegrasAsync(projeto.Id, Arg.Any<CancellationToken>()).Returns(projeto);
        Exception erro = falhaDeAnalise
            ? new FalhaAnaliseException("A IA não respondeu.", new TimeoutException())
            : new IntegracaoException("Autor não vinculado.");
        sincronizacao.ExecutarAsync(entrega, projeto, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ResultadoEntregaDTO>(erro));

        ServicoEntregas servico = new(entregas, revisoes, projetos, new ServicoPermissoes(),
            sincronizacao, Substitute.For<IServicoEmail>(), NullLogger<ServicoEntregas>.Instance);

        Assert.True(await servico.ProcessarProximaAsync(default));

        await entregas.Received(1).SalvarResultadoAsync(entrega,
            Arg.Is<ResultadoEntregaDTO>(resultado => (resultado.Registro != null) == deveEncaminhar), default);
        if (deveEncaminhar)
        {
            await entregas.Received().SalvarResultadoAsync(entrega, Arg.Is<ResultadoEntregaDTO>(resultado =>
                resultado.Registro!.Revisao.Verificacoes.Any(item => RevisaoManual.AguardandoDecisao(item)) &&
                resultado.Registro.Revisao.Verificacoes.Contains(ci)), default);
        }
    }
}
