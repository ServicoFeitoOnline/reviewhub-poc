using ReviewHub.Dominio;

namespace ReviewHub.Servicos.Local;

internal static class VerificacoesLocais
{
    internal const string AnaliseInterrompida = "IA";

    internal static string? Trecho(Revisao revisao, Verificacao item) => item.Regra switch
    {
        CodigosRegra.Arquitetura when revisao.Branch == "feat/consulta-desconto" => "return pedido.Desconto;",
        CodigosRegra.Arquitetura => "desconto = total > 500 ? total / 10 : 0;",
        CodigosRegra.TesteAusente => "return total > 500 ? total - total / 10 : total;",
        CodigosRegra.Teste => revisao.ProjetoId switch
        {
            "api" => "Assert.Equal(500m, CalcularTotal(500m));",
            "pedidos" => "assertEquals(500, calcularTotal(500));",
            _ => "expect(calcularTotal(500)).toBe(500);"
        },
        CodigosRegra.Negocio => "percentualDesconto = 15;",
        CodigosRegra.Formatacao => "  return total;",
        CodigosRegra.Dependencia => "PlanilhaLegacy",
        CodigosRegra.Regressao => "total = preco * quantidade;",
        CodigosRegra.Clareza => "f = calcularFrete(endereco);",
        CodigosRegra.Duplicacao => "if (!validarCpf(cpf)) return false;",
        _ => null
    };

    private sealed record ArquivosProjeto(
        string Entrada, string Logica, string Testes, string Manifesto, string Camada, string Destino);

    private static ArquivosProjeto ObterArquivos(string projetoId) => projetoId switch
    {
        "api" => new("PedidosController.cs", "Pedido.cs", "PedidoTests.cs", "Consultivo.csproj",
            "controller", "domínio"),
        "portal" => new("carrinho.component.ts", "pedido.service.ts", "pedido.service.spec.ts", "package.json",
            "componente de tela", "serviço de pedidos"),
        "pedidos" => new("PedidosController.java", "Pedido.java", "PedidoTest.java", "pom.xml",
            "controller", "domínio"),
        "mobile" => new("carrinho.js", "pedido.js", "pedido.test.js", "package.json",
            "componente de tela", "serviço de pedidos"),
        _ => new("PedidosController", "Pedido", "PedidoTests", "Manifest", "controller", "domínio")
    };

    internal static List<Verificacao> GerarParaProjeto(string projetoId, IEnumerable<string> regras)
    {
        ArquivosProjeto arquivos = ObterArquivos(projetoId);
        List<Verificacao> verificacoes = regras.Select(regra => Ocorrencia(regra, arquivos)).ToList();
        foreach (OrigemVerificacao origem in Enum.GetValues<OrigemVerificacao>())
        {
            if (!verificacoes.Any(item => item.Origem == origem)) verificacoes.Add(Aprovacao(origem));
        }
        return verificacoes;
    }

    internal static Verificacao Aprovacao(OrigemVerificacao origem) => origem == OrigemVerificacao.CI
        ? new("ci-ok", origem, EstadoRevisao.Aprovado, "CI", "Verificações concluídas",
            "O projeto passou nas verificações de compilação, testes e dependências.")
        : new("ai-ok", origem, EstadoRevisao.Aprovado, "IA", "Revisão concluída",
            "A IA não encontrou divergências nos trechos alterados.");

    private static Verificacao Ocorrencia(string regra, ArquivosProjeto arquivos) => regra switch
    {
        CodigosRegra.Teste => new("test", OrigemVerificacao.CI, EstadoRevisao.Bloqueado, regra, "Teste obrigatório falhou",
            "Em uma compra de R$ 500, o teste esperava R$ 500 e recebeu R$ 450. O desconto só vale acima de R$ 500.",
            arquivos.Testes, 42, "Aplique o desconto apenas se o total for maior que R$ 500 e execute os testes novamente."),

        CodigosRegra.TesteAusente => new("missing", OrigemVerificacao.IA, EstadoRevisao.Aviso, regra,
            "Falta testar o limite da promoção",
            "Os testes cobrem compras de R$ 400 e R$ 600. Nenhum verifica o valor exato em que a condição muda.",
            arquivos.Logica, 24, "Inclua um teste para uma compra de R$ 500. O total deve continuar em R$ 500."),

        CodigosRegra.Arquitetura => new("architecture", OrigemVerificacao.IA, EstadoRevisao.Bloqueado, regra,
            "Cálculo fora da camada prevista",
            $"O {arquivos.Camada} calcula o desconto. Outros fluxos podem deixar de aplicar a promoção.",
            arquivos.Entrada, 28, $"Mova o cálculo para o {arquivos.Destino} e use o resultado no {arquivos.Camada}."),

        CodigosRegra.Formatacao => new("format", OrigemVerificacao.CI, EstadoRevisao.Aviso, regra, "Indentação fora do padrão",
            "Esta linha usa dois espaços. O projeto adota quatro por nível de indentação.",
            arquivos.Entrada, 19, "Ajuste o recuo da linha para quatro espaços."),

        CodigosRegra.Negocio => new("business", OrigemVerificacao.IA, EstadoRevisao.Aviso, regra,
            "Percentual de desconto divergente",
            "A documentação da campanha prevê 10% de desconto, mas o código passou a aplicar 15%.",
            arquivos.Logica, 32, "Confirme se a campanha mudou. Se mudou, atualize a documentação e os testes."),

        RevisaoManual.Identificador => RevisaoManual.CriarPendencia(),

        AnaliseInterrompida => new("offline", OrigemVerificacao.IA, EstadoRevisao.Pendente, regra, "Revisão interrompida",
            "O serviço de IA não respondeu. A aprovação depende da conclusão desta análise.",
            Sugestao: "Tente executar a análise novamente."),

        CodigosRegra.Dependencia => new("dependency", OrigemVerificacao.CI, EstadoRevisao.Bloqueado, regra, "Dependência proibida",
            "A alteração inclui a biblioteca PlanilhaLegacy. O projeto restringe essa versão por falta de manutenção.",
            arquivos.Manifesto, 14, "Use a biblioteca de importação prevista pelo projeto ou justifique uma exceção."),

        CodigosRegra.Regressao => new("regression", OrigemVerificacao.IA, EstadoRevisao.Aviso, regra,
            "O pedido pode perder o cupom",
            "Ao alterar a quantidade, o sistema recalcula o total sem considerar o cupom aplicado.",
            arquivos.Logica, 58, "Teste uma compra com cupom, altere a quantidade e confira se o desconto permanece."),

        CodigosRegra.Clareza => new("clarity", OrigemVerificacao.IA, EstadoRevisao.Aviso, regra,
            "Nome de variável pouco claro",
            "A variável “f” guarda o custo do frete. O nome dificulta a leitura do cálculo.",
            arquivos.Logica, 37, "Use o nome “valorFrete” para explicitar o propósito da variável."),

        CodigosRegra.Duplicacao => new("duplicate", OrigemVerificacao.IA, EstadoRevisao.Aviso, regra,
            "Validação de CPF duplicada",
            "As rotinas de cadastro e de edição repetem a mesma validação. Elas podem divergir após uma alteração.",
            arquivos.Entrada, 63, "Extraia a validação para uma função compartilhada e use-a nas duas rotinas."),

        CodigosRegra.Compilacao => new("build", OrigemVerificacao.CI, EstadoRevisao.Bloqueado, regra, "Falha na compilação",
            "O caminho aponta para a pasta antiga. A compilação não encontrou o arquivo de pedidos.",
            arquivos.Manifesto, 8, "Atualize o caminho do arquivo e execute a compilação novamente."),

        _ => throw new RegraNegocioException("A verificação solicitada não está disponível.")
    };
}
