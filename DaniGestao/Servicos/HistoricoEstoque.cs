using DaniGestao.Data;
using DaniGestao.Models;

namespace DaniGestao.Servicos;

/// <summary>
/// Registra no histórico cada mudança de quantidade de um material.
/// Chame DEPOIS de alterar material.QuantidadeAtual (o saldo é lido do material).
/// O registro é salvo junto no próximo SaveChanges.
/// </summary>
public static class HistoricoEstoque
{
    /// <param name="data">Data da movimentação (vazio = agora). Uma compra antiga pode ter a data de quando foi feita.</param>
    /// <param name="valorUnitario">Valor de cada unidade nesta movimentação (vazio = custo atual do material).</param>
    public static void Registrar(PapelariaContext db, Material material, TipoMovimentacao tipo,
                                 double quantidade, int? pedidoId = null, string? observacao = null,
                                 DateTime? data = null, decimal? valorUnitario = null)
    {
        if (Math.Abs(quantidade) < 0.0005) return; // nada mudou

        db.MovimentacoesEstoque.Add(new MovimentacaoEstoque
        {
            Material = material,
            Data = data ?? DateTime.Now,
            Tipo = tipo,
            Quantidade = Math.Round(quantidade, 3),
            SaldoDepois = material.QuantidadeAtual,
            ValorUnitario = valorUnitario ?? material.CustoUnitario, // custo com frete, para o relatório
            PedidoId = pedidoId,
            Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim()
        });
    }
}
