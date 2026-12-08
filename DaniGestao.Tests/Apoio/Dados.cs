using DaniGestao.Models;

namespace DaniGestao.Tests.Apoio;

/// <summary>Fábrica de dados de exemplo para os testes (cliente, material, pedido), com valores fáceis de conferir.</summary>
public static class Dados
{
    public static Cliente NovoCliente(string nome = "Ana Souza", string telefone = "", bool fiel = false) => new()
    {
        Nome = nome,
        Telefone = telefone, // vazio = o WhatsApp não abre sozinho durante o teste
        Recorrente = fiel
    };

    public static Material NovoMaterial(string nome = "Papel couché", double quantidade = 10, double minimo = 2,
                                    decimal valorUnitario = 1.50m, bool controlaEstoque = true) => new()
    {
        Nome = nome,
        QuantidadeAtual = quantidade,
        QuantidadeMinima = minimo,
        ValorUnitario = valorUnitario,
        ControlaEstoque = controlaEstoque
    };

    /// <summary>Pedido com um item (quantidade × preço). Sem pagamento, a não ser que "pago" seja informado.</summary>
    public static Pedido NovoPedido(Cliente cliente, StatusPedido status = StatusPedido.Orcamento,
                                decimal preco = 100m, int quantidade = 1, decimal frete = 0m,
                                decimal pago = 0m, DateTime? data = null, bool historico = false)
    {
        var dia = data ?? new DateTime(2026, 3, 10);
        var pedido = new Pedido
        {
            Cliente = cliente,
            Status = status,
            DataPedido = dia,
            DataEntrega = dia.AddDays(7),
            ValorFrete = frete,
            Historico = historico,
            Itens = [new ItemPedido { Produto = "Planner", Quantidade = quantidade, PrecoUnitario = preco }]
        };
        if (pago > 0)
            pedido.Pagamentos.Add(new Pagamento { Data = dia, Valor = pago, Forma = FormaPagamento.Pix });
        return pedido;
    }
}
