namespace ReviewHub.Dominio;

public sealed class RegistroRevisao(Revisao revisao, int versao = RegistroRevisao.VersaoInicial)
{
    public const int VersaoInicial = 1;
    public int Id => Revisao.Id;
    public string ProjetoId => Revisao.ProjetoId;
    public string AutorId => Revisao.AutorId;
    public int? IdExterno => Revisao.IdExterno;
    public int Versao { get; private set; } = versao;
    public long? ExecucaoAplicada { get; set; }
    public Revisao Revisao { get; private set; } = revisao;

    public void Atualizar(Revisao nova)
    {
        if (nova.Id != Id || nova.ProjetoId != ProjetoId || nova.AutorId != AutorId || nova.IdExterno != IdExterno)
            throw new InvalidOperationException("A identidade do PR não pode ser alterada.");

        Revisao = nova;
        Versao++;
    }
}
