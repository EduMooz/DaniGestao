using DaniGestao.Models;
using DaniGestao.Tests.Apoio;

namespace DaniGestao.Tests;

/// <summary>Regras do pedido e da cliente que não dependem do banco: valores, pagamento, estoque e cliente fiel.</summary>
public class PedidoTests
{
    [Fact]
    public void Total_soma_itens_frete_e_taxa_de_urgencia()
    {
        var pedido = Dados.NovoPedido(Dados.NovoCliente(), preco: 50m, quantidade: 2, frete: 15m);
        pedido.TaxaUrgencia = 15m;

        Assert.Equal(100m, pedido.ValorItens);   // 2 × 50
        Assert.Equal(130m, pedido.ValorTotal);   // 100 + 15 de frete + 15 de urgência
        Assert.True(pedido.Urgente);
    }

    [Fact]
    public void Falta_pagar_nunca_fica_negativo()
    {
        var pedido = Dados.NovoPedido(Dados.NovoCliente(), preco: 100m, pago: 120m); // pagou a mais

        Assert.Equal(0m, pedido.ValorRestante);
    }

    [Theory]
    [InlineData(CondicaoPagamento.Antecipado, 200, 200)] // 100% antes
    [InlineData(CondicaoPagamento.Metade, 200, 100)]     // 50% de entrada
    [InlineData(CondicaoPagamento.Depois, 200, 0)]       // cliente fiel: paga depois
    public void Entrada_necessaria_depende_da_condicao(CondicaoPagamento condicao, int total, int entrada)
    {
        var pedido = Dados.NovoPedido(Dados.NovoCliente(), preco: total);
        pedido.CondicaoPagamento = condicao;

        Assert.Equal((decimal)entrada, pedido.EntradaNecessaria);
    }

    [Fact]
    public void So_comeca_a_producao_com_a_entrada_paga()
    {
        var pedido = Dados.NovoPedido(Dados.NovoCliente(), preco: 200m, pago: 80m);
        pedido.CondicaoPagamento = CondicaoPagamento.Metade;

        Assert.False(pedido.PodeIniciarProducao);
        Assert.Equal(20m, pedido.FaltaParaProduzir); // entrada de 100 − 80 pagos

        pedido.Pagamentos.Add(new Pagamento { Valor = 20m });
        Assert.True(pedido.PodeIniciarProducao);
    }

    [Theory]
    [InlineData(StatusPedido.Orcamento, false, false)]
    [InlineData(StatusPedido.ElaboracaoArte, false, false)]
    [InlineData(StatusPedido.EmProducao, false, true)]
    [InlineData(StatusPedido.Entregue, false, true)]
    [InlineData(StatusPedido.EmProducao, true, false)] // pedido antigo nunca mexe no estoque
    [InlineData(StatusPedido.Cancelado, false, false)]
    public void Quando_o_pedido_mexe_no_estoque(StatusPedido status, bool antigo, bool mexe)
    {
        var pedido = Dados.NovoPedido(Dados.NovoCliente(), status, historico: antigo);

        Assert.Equal(mexe, pedido.MexeNoEstoque);
    }

    [Fact]
    public void Tempo_previsto_e_o_tempo_por_unidade_vezes_a_quantidade()
    {
        // Lote de 5 peças em 60 min = 12 min por unidade; 3 unidades = 36 min
        var item = new ItemPedido { Quantidade = 3, TempoPrevistoMinutos = 12 };

        Assert.Equal(36, item.TempoPrevistoTotal);
    }

    [Fact]
    public void Cliente_com_3_pedidos_confirmados_e_fiel()
    {
        var cliente = Dados.NovoCliente();
        for (var i = 0; i < 3; i++)
            cliente.Pedidos.Add(Dados.NovoPedido(cliente, StatusPedido.Entregue));

        Assert.True(cliente.Fiel);
    }

    [Fact]
    public void Orcamentos_e_cancelados_nao_contam_para_cliente_fiel()
    {
        var cliente = Dados.NovoCliente();
        cliente.Pedidos.Add(Dados.NovoPedido(cliente, StatusPedido.Entregue));
        cliente.Pedidos.Add(Dados.NovoPedido(cliente, StatusPedido.EmProducao));
        cliente.Pedidos.Add(Dados.NovoPedido(cliente, StatusPedido.Orcamento));
        cliente.Pedidos.Add(Dados.NovoPedido(cliente, StatusPedido.Cancelado));

        Assert.False(cliente.Fiel); // só 2 confirmados
    }

    [Fact]
    public void Cliente_marcada_como_fiel_no_cadastro_e_fiel_mesmo_sem_pedidos()
    {
        Assert.True(Dados.NovoCliente(fiel: true).Fiel);
    }

    [Fact]
    public void Contagem_do_banco_vale_mais_que_a_lista_carregada()
    {
        // Na tela de um pedido, a lista da cliente só tem aquele pedido; a contagem vem do banco
        var cliente = Dados.NovoCliente();
        cliente.Pedidos.Add(Dados.NovoPedido(cliente, StatusPedido.Entregue));
        cliente.QuantidadePedidos = 5;

        Assert.True(cliente.Fiel);
    }
}
