using DaniGestao.Controllers;
using DaniGestao.Models;
using DaniGestao.Models.ViewModels;
using DaniGestao.Tests.Apoio;
using Microsoft.AspNetCore.Mvc;

namespace DaniGestao.Tests;

/// <summary>
/// Relatório do mês (março de 2026): vendido, recebido, custo dos materiais e a "sobra" estimada.
/// Monta um mês com pedidos de vários tipos e confere se cada um entra (ou não) na conta.
/// </summary>
public class RelatorioTests
{
    private static readonly DateTime Marco = new(2026, 3, 10);

    private static async Task<RelatorioMensalViewModel> RelatorioDeMarco(BancoDeTeste banco)
    {
        using var db = banco.NovoContexto();
        var tela = Telas.Preparar(new RelatoriosController(db));
        var resultado = Assert.IsType<ViewResult>(await tela.Index(2026, 3));
        return Assert.IsType<RelatorioMensalViewModel>(resultado.Model);
    }

    private static void MontarMesDeMarco(BancoDeTeste banco)
    {
        using var db = banco.NovoContexto();
        var ana = Dados.NovoCliente("Ana");
        var material = Dados.NovoMaterial(valorUnitario: 10m);
        db.Materiais.Add(material);

        // 1) Pedido entregue: R$ 100 de produto + R$ 10 de frete, pago, com baixa de 2 un. × R$ 10 de material
        var entregue = Dados.NovoPedido(ana, StatusPedido.Entregue, preco: 100m, frete: 10m, pago: 110m, data: Marco);
        db.Pedidos.Add(entregue);
        db.SaveChanges();
        db.MovimentacoesEstoque.Add(new MovimentacaoEstoque
        {
            Material = material, Data = Marco, Tipo = TipoMovimentacao.BaixaPedido,
            Quantidade = -2, ValorUnitario = 10m, PedidoId = entregue.Id
        });

        // 2) Pedido antigo importado da planilha: R$ 50, com custo anotado de R$ 30 (sem lista de materiais)
        var importado = Dados.NovoPedido(ana, StatusPedido.Entregue, preco: 50m, pago: 50m, data: Marco, historico: true);
        importado.CustoInformado = 30m;
        db.Pedidos.Add(importado);

        // 3) Orçamento e 4) cancelado: NÃO entram no vendido
        db.Pedidos.Add(Dados.NovoPedido(ana, StatusPedido.Orcamento, preco: 999m, data: Marco));
        db.Pedidos.Add(Dados.NovoPedido(ana, StatusPedido.Cancelado, preco: 888m, data: Marco));

        // 5) Pedido de outro mês: NÃO entra em março
        db.Pedidos.Add(Dados.NovoPedido(ana, StatusPedido.Entregue, preco: 777m, pago: 777m, data: new DateTime(2026, 4, 2)));

        db.SaveChanges();
    }

    [Fact]
    public async Task Vendido_conta_so_pedidos_confirmados_do_mes()
    {
        using var banco = new BancoDeTeste();
        MontarMesDeMarco(banco);

        var r = await RelatorioDeMarco(banco);

        Assert.Equal(160m, r.Vendido);           // 110 (com frete) + 50
        Assert.Equal(2, r.QuantidadePedidos);
        Assert.Equal(1, r.OrcamentosAbertos);
        Assert.Equal(1, r.PedidosCancelados);
        Assert.Equal(80m, r.TicketMedio);        // 160 ÷ 2
    }

    [Fact]
    public async Task Recebido_soma_os_pagamentos_do_mes()
    {
        using var banco = new BancoDeTeste();
        MontarMesDeMarco(banco);

        var r = await RelatorioDeMarco(banco);

        Assert.Equal(160m, r.Recebido);          // 110 + 50 (o de abril fica de fora)
        Assert.Equal(160m, r.RecebidoPorForma[FormaPagamento.Pix]);
    }

    [Fact]
    public async Task Custo_do_mes_junta_baixas_e_custo_anotado_na_planilha()
    {
        using var banco = new BancoDeTeste();
        MontarMesDeMarco(banco);

        var r = await RelatorioDeMarco(banco);

        Assert.Equal(50m, r.CustoMateriaisUsados);    // 2 × R$ 10 da baixa + R$ 30 da planilha
        Assert.Equal(30m, r.CustoInformadoPlanilha);
    }

    [Fact]
    public async Task Sobra_do_mes_tira_frete_e_materiais_do_vendido()
    {
        using var banco = new BancoDeTeste();
        MontarMesDeMarco(banco);

        var r = await RelatorioDeMarco(banco);

        Assert.Equal(10m, r.FretesCobrados);
        Assert.Equal(100m, r.SobraEstimada);     // 160 vendido − 10 de frete − 50 de materiais
    }

    [Fact]
    public async Task Mes_sem_movimento_mostra_tudo_zerado()
    {
        using var banco = new BancoDeTeste();

        var r = await RelatorioDeMarco(banco);

        Assert.Equal(0m, r.Vendido);
        Assert.Equal(0m, r.SobraEstimada);
        Assert.Equal(0m, r.TicketMedio);         // sem dividir por zero
    }
}
