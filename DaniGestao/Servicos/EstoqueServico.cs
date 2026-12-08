using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Servicos;

/// <summary>
/// Regras do estoque ligadas aos pedidos: conferir se tem material, dar baixa, devolver e avisar estoque baixo.
///
/// Antes essas regras ficavam dentro do PedidosController. Agora ficam aqui, num "serviço":
///  • a tela (controller) só cuida de receber o formulário e mostrar mensagens;
///  • a regra pode ser usada por mais de uma tela e testada sem abrir o sistema.
/// O serviço é criado pelo próprio ASP.NET (injeção de dependência, registrado no Program.cs)
/// e recebe o mesmo PapelariaContext da tela, então tudo é salvo junto no mesmo SaveChanges.
/// </summary>
public class EstoqueServico(PapelariaContext db)
{
    /// <summary>
    /// Lista o que falta no estoque para uma lista de materiais (vazia = tem tudo).
    /// "devolvidos" = materiais que vão voltar ao estoque antes (ex.: lista antiga de um pedido em edição).
    /// </summary>
    public async Task<List<string>> VerificarFaltasAsync(IEnumerable<PedidoMaterial> necessarios, IEnumerable<PedidoMaterial>? devolvidos = null)
    {
        // Soma o mesmo material (da ficha + extra) antes de comparar com o estoque
        var lista = necessarios.GroupBy(m => m.MaterialId).Select(g => (MaterialId: g.Key, Quantidade: g.Sum(m => m.Quantidade))).ToList();
        var ids = lista.Select(m => m.MaterialId).ToList();
        var materiais = await db.Materiais.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
        var devolucao = (devolvidos ?? Enumerable.Empty<PedidoMaterial>()).GroupBy(d => d.MaterialId).ToDictionary(g => g.Key, g => g.Sum(d => d.Quantidade));

        var faltas = new List<string>();
        foreach (var (materialId, quantidade) in lista)
        {
            if (!materiais.TryGetValue(materialId, out var m) || !m.ControlaEstoque) continue; // item só de custo: não tem estoque
            var disponivel = m.QuantidadeAtual + devolucao.GetValueOrDefault(materialId);
            if (quantidade > disponivel + 0.0001)
                faltas.Add($"{m.Nome}: precisa {m.TipoMedida.Formatar(quantidade)}, tem {m.TipoMedida.Formatar(disponivel)}");
        }
        return faltas;
    }

    /// <summary>Tira os materiais do estoque (pedido entrou em produção). Grava no próximo SaveChanges.</summary>
    public Task BaixarAsync(IEnumerable<PedidoMaterial> lista, int pedidoId) => MovimentarAsync(lista, -1, pedidoId);

    /// <summary>Devolve os materiais ao estoque (pedido excluído, voltou de etapa ou mudou a lista). Grava no próximo SaveChanges.</summary>
    public Task DevolverAsync(IEnumerable<PedidoMaterial> lista, int pedidoId) => MovimentarAsync(lista, +1, pedidoId);

    private async Task MovimentarAsync(IEnumerable<PedidoMaterial> lista, int sinal, int pedidoId)
    {
        var itens = lista.ToList();
        var ids = itens.Select(m => m.MaterialId).Distinct().ToList();
        var materiais = await db.Materiais.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id);

        foreach (var pm in itens)
        {
            if (!materiais.TryGetValue(pm.MaterialId, out var m) || !m.ControlaEstoque) continue; // item só de custo
            var antes = m.QuantidadeAtual;
            m.QuantidadeAtual = Math.Max(0, Math.Round(m.QuantidadeAtual + sinal * pm.Quantidade, 3));
            m.AtualizadoEm = DateTime.Now;
            HistoricoEstoque.Registrar(db, m,
                sinal < 0 ? TipoMovimentacao.BaixaPedido : TipoMovimentacao.DevolucaoPedido,
                m.QuantidadeAtual - antes, pedidoId, $"Pedido #{pedidoId}");
        }
    }

    /// <summary>Texto do aviso "Estoque baixo: ..." para os materiais da lista que chegaram no mínimo, ou null se está tudo bem.</summary>
    public async Task<string?> AvisoEstoqueBaixoAsync(IEnumerable<PedidoMaterial> lista)
    {
        var ids = lista.Select(m => m.MaterialId).Distinct().ToList();
        if (ids.Count == 0) return null;
        var baixos = await db.Materiais
            .Where(m => ids.Contains(m.Id) && m.ControlaEstoque && m.QuantidadeAtual <= m.QuantidadeMinima)
            .OrderBy(m => m.Nome)
            .ToListAsync();
        return baixos.Count == 0 ? null
            : "Estoque baixo: " + string.Join(", ", baixos.Select(m => $"{m.Nome} ({m.QuantidadeTexto})")) + ". Hora de comprar.";
    }

    /// <summary>
    /// Tira o número do pedido do histórico do estoque (usado ao excluir o pedido, já que o número pode ser reaproveitado),
    /// deixando anotado "(pedido excluído)", para a baixa antiga não aparecer como se fosse do pedido novo.
    /// </summary>
    public Task DesvincularPedidoAsync(int pedidoId) =>
        db.MovimentacoesEstoque
            .Where(m => m.PedidoId == pedidoId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.PedidoId, (int?)null)
                .SetProperty(m => m.Observacao, m => (m.Observacao ?? $"Pedido #{pedidoId}") + " (pedido excluído)"));
}
