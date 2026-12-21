using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ReviewHub.Integracoes;

internal sealed record LocalCodigo(string Caminho, int Linha, string Codigo);

/// <summary>
/// O modelo recebe identificadores de linhas adicionadas. Arquivo e linha
/// vêm do próprio diff, nunca de caminhos arbitrários sugeridos pelo modelo.
/// </summary>
internal sealed class DiffRevisao
{
    private const int LimiteBytes = 64 * 1024;
    private const int LimiteTrecho = 240;
    internal const int LimiteArquivos = 100;
    private const string CabecalhoArquivoNovo = "+++ b/";
    private const string DiffInvalido = "O diff está incompleto ou contém um formato não suportado.";
    private static readonly Regex CabecalhoTrecho = new(
        @"^@@ -[0-9]+(?:,(?<quantidadeAnterior>[0-9]+))? \+(?<inicio>[0-9]+)(?:,(?<quantidadeNova>[0-9]+))? @@",
        RegexOptions.NonBacktracking);

    private readonly List<LocalCodigo> locais = [];
    private readonly StringBuilder diffAnotado = new();
    private string? caminho;
    private int quantidadeArquivos;
    private int linhasAnterioresRestantes;
    private int linhasNovasRestantes;
    private int proximaLinha;
    private bool temTrecho;

    internal DiffRevisao(string diff)
    {
        using StringReader leitor = new(ValidarTamanho(diff));
        while (leitor.ReadLine() is string linha)
        {
            if (linha.StartsWith(@"\ No newline", StringComparison.Ordinal)) continue;
            if (linhasAnterioresRestantes > 0 || linhasNovasRestantes > 0)
            {
                LerAlteracao(linha);
            }
            else
            {
                LerCabecalho(linha);
            }
            diffAnotado.Append(linha).Append('\n');
        }

        if (linhasAnterioresRestantes != 0 || linhasNovasRestantes != 0 || !temTrecho || locais.Count == 0)
        {
            throw new IntegracaoException("Diff incompleto ou sem linhas adicionadas para revisão.");
        }
    }

    public string Texto => diffAnotado.ToString();

    public LocalCodigo Localizar(int marcador)
    {
        if (marcador <= 0 || marcador > locais.Count)
        {
            throw new IntegracaoException("A revisão indicou uma linha inexistente no diff.");
        }
        return locais[marcador - 1];
    }

    internal static string ValidarTamanho(string diff)
    {
        if (Encoding.UTF8.GetByteCount(diff) > LimiteBytes || string.IsNullOrWhiteSpace(diff) || diff.Contains('\0'))
        {
            throw new IntegracaoException("O diff está vazio, é binário ou excede o limite de revisão.");
        }
        return diff;
    }

    private void LerCabecalho(string linha)
    {
        if (linha.StartsWith("diff --git ", StringComparison.Ordinal))
        {
            if ((quantidadeArquivos > 0 && !temTrecho) || quantidadeArquivos >= LimiteArquivos)
            {
                throw new IntegracaoException("Há arquivos sem diff de texto ou o PR excede o limite de arquivos.");
            }
            quantidadeArquivos++;
            caminho = null;
            temTrecho = false;
        }
        else if (linha.StartsWith(CabecalhoArquivoNovo, StringComparison.Ordinal))
        {
            caminho = linha[CabecalhoArquivoNovo.Length..].TrimEnd('\t');
            if (string.IsNullOrWhiteSpace(caminho) || caminho.Any(char.IsControl))
            {
                throw new IntegracaoException(DiffInvalido);
            }
        }
        else if (linha.StartsWith("@@", StringComparison.Ordinal))
        {
            Match cabecalho = CabecalhoTrecho.Match(linha);
            if (!cabecalho.Success || quantidadeArquivos == 0)
            {
                throw new IntegracaoException(DiffInvalido);
            }
            linhasAnterioresRestantes = LerNumero(cabecalho.Groups["quantidadeAnterior"]);
            linhasNovasRestantes = LerNumero(cabecalho.Groups["quantidadeNova"]);
            proximaLinha = LerNumero(cabecalho.Groups["inicio"]);
            if (linhasNovasRestantes > 0 &&
                (caminho is null || proximaLinha <= 0 || proximaLinha > int.MaxValue - linhasNovasRestantes))
            {
                throw new IntegracaoException(DiffInvalido);
            }
            temTrecho = true;
        }
        else if (temTrecho || linha.StartsWith("Binary files ", StringComparison.Ordinal))
        {
            throw new IntegracaoException(DiffInvalido);
        }
    }

    private static int LerNumero(Group numero)
    {
        // Na notação unificada, a contagem omitida representa uma linha.
        if (!numero.Success) return 1;
        if (int.TryParse(numero.Value, CultureInfo.InvariantCulture, out int valor)) return valor;
        throw new IntegracaoException(DiffInvalido);
    }

    private void LerAlteracao(string linha)
    {
        if (linha.StartsWith('+'))
        {
            if (caminho is null || linhasNovasRestantes == 0) throw new IntegracaoException(DiffInvalido);
            string codigo = linha[1..].TrimEnd();
            if (codigo.Length > LimiteTrecho) codigo = codigo[..LimiteTrecho] + "…";
            locais.Add(new LocalCodigo(caminho, proximaLinha, codigo));
            diffAnotado.Append("[A").Append(locais.Count).Append("] ");
        }
        else if (!linha.StartsWith('-') && !linha.StartsWith(' '))
        {
            throw new IntegracaoException(DiffInvalido);
        }

        if (!linha.StartsWith('+')) linhasAnterioresRestantes--;
        if (!linha.StartsWith('-'))
        {
            linhasNovasRestantes--;
            proximaLinha++;
        }
        if (linhasAnterioresRestantes < 0 || linhasNovasRestantes < 0)
        {
            throw new IntegracaoException(DiffInvalido);
        }
    }
}
