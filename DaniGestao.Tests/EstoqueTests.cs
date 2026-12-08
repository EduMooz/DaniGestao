using DaniGestao.Controllers;
using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using DaniGestao.Tests.Apoio;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Tests;

/// <summary>
/// Estoque: regras do material e o que acontece quando um pedido entra "Em produção" ou é excluído.
/// A maior parte testa direto os serviços (PedidoServico e EstoqueServico), sem tela;
/// o primeiro teste de pedido passa pela tela de verdade (PedidosController) para conferir a ligação entre os dois.
/// </summary>
public class EstoqueTests
{
    // ---------- Regras do material (sem banco) ----------

    [Fact]
    public void Custo_unitario_soma_o_frete_rateado()
    {
        var material = Dados.NovoMaterial(valorUnitario: 1.50m);
        material.FretePorUnidade = 0.25m;

        Assert.Equal(1.75m, material.CustoUnitario);
    }

    [Theory]
    [InlineData(5, 2, false)]  // acima do mínimo
    [InlineData(2, 2, true)]   // chegou no mínimo
    [InlineData(0, 2, true)]   // esgotado
    public void Material_em_falta_quando_chega_no_minimo(double quantidade, double minimo, bool emFalta)
    {
        Assert.Equal(emFalta, Dados.NovoMaterial(quantidade: quantidade, minimo: minimo).EmFalta);
    }

    [Fact]
    public void Material_sem_controle_de_estoque_nunca_fica_em_falta()
    {
        // Ex.: insumos da planilha, que só entram no custo das fichas
        var material = Dados.NovoMaterial(quantidade: 0, minimo: 5, controlaEstoque: false);

        Assert.False(material.EmFalta);
        Assert.False(material.Esgotado);
        Assert.Equal(0m, material.ValorTotal);
    }

    [Fact]
    public void Historico_guarda_saldo_e_valor_da_movimentacao()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.NovoContexto();
        var material = Dados.NovoMaterial(quantidade: 7, valorUnitario: 2m);
        db.Materiais.Add(material);

        HistoricoEstoque.Registrar(db, material, TipoMovimentacao.Saida, -3);
        HistoricoEstoque.Registrar(db, material, TipoMovimentacao.Saida, 0.0001); // praticamente zero: ignora
        db.SaveChanges();

        var mov = Assert.Single(db.MovimentacoesEstoque);
        Assert.Equal(-3, mov.Quantidade);
        Assert.Equal(7, mov.SaldoDepois);
        Assert.Equal(6m, mov.Valor); // 3 × R$ 2,00
    }

    // ---------- Pedido entrando em produção ----------

    /// <summary>Cria um pedido pago, na etapa "Elaboração de arte", que usa 3 unidades do material.</summary>
    private static (int PedidoId, int MaterialId) PedidoProntoParaProduzir(BancoDeTeste banco, double emEstoque, bool antigo = false)
    {
        using var db = banco.NovoContexto();
        var material = Dados.NovoMaterial(quantidade: emEstoque, minimo: 1);
        var pedido = Dados.NovoPedido(Dados.NovoCliente(), StatusPedido.ElaboracaoArte, preco: 100m, pago: 100m, historico: antigo);
        pedido.Materiais.Add(new PedidoMaterial { Material = material, Quantidade = 3, Extra = false });
        db.Pedidos.Add(pedido);
        db.SaveChanges();
        return (pedido.Id, material.Id);
    }

    private static PedidosController Tela(BancoDeTeste banco, PapelariaContext db)
    {
        var estoque = new EstoqueServico(db);
        return Telas.Preparar(new PedidosController(db, banco.Configuracao, new AmbienteDeTeste(),
                                                    new PedidoServico(db, estoque), estoque));
    }

    /// <summary>Os serviços de pedido e estoque, ligados ao mesmo banco (como o ASP.NET monta no sistema).</summary>
    private static PedidoServico Servico(PapelariaContext db) => new(db, new EstoqueServico(db));

    [Fact]
    public async Task Entrar_em_producao_da_baixa_no_estoque()
    {
        using var banco = new BancoDeTeste();
        var (pedidoId, materialId) = PedidoProntoParaProduzir(banco, emEstoque: 10);

        using (var db = banco.NovoContexto())
            await Tela(banco, db).AvancarStatus(pedidoId, null, banco.Mensagens);

        using var conferir = banco.NovoContexto();
        var pedido = await conferir.Pedidos.FindAsync(pedidoId);
        var material = await conferir.Materiais.FindAsync(materialId);
        Assert.Equal(StatusPedido.EmProducao, pedido!.Status);
        Assert.True(pedido.EstoqueBaixado);
        Assert.Equal(7, material!.QuantidadeAtual); // 10 − 3

        var baixa = Assert.Single(conferir.MovimentacoesEstoque);
        Assert.Equal(TipoMovimentacao.BaixaPedido, baixa.Tipo);
        Assert.Equal(pedidoId, baixa.PedidoId);
    }

    [Fact]
    public async Task Sem_material_suficiente_o_pedido_nao_entra_em_producao()
    {
        using var banco = new BancoDeTeste();
        var (pedidoId, materialId) = PedidoProntoParaProduzir(banco, emEstoque: 2); // precisa de 3

        ResultadoEtapa resultado;
        using (var db = banco.NovoContexto())
        {
            var servico = Servico(db);
            resultado = await servico.AvancarEtapaAsync((await servico.CarregarAsync(pedidoId))!);
        }

        Assert.False(resultado.Avancou);
        Assert.Contains("falta material", resultado.Erro);

        using var conferir = banco.NovoContexto();
        Assert.Equal(StatusPedido.ElaboracaoArte, (await conferir.Pedidos.FindAsync(pedidoId))!.Status);
        Assert.Equal(2, (await conferir.Materiais.FindAsync(materialId))!.QuantidadeAtual); // não mexeu
    }

    [Fact]
    public async Task Pedido_antigo_nao_da_baixa_no_estoque()
    {
        using var banco = new BancoDeTeste();
        var (pedidoId, materialId) = PedidoProntoParaProduzir(banco, emEstoque: 10, antigo: true);

        using (var db = banco.NovoContexto())
        {
            var servico = Servico(db);
            await servico.AvancarEtapaAsync((await servico.CarregarAsync(pedidoId))!);
        }

        using var conferir = banco.NovoContexto();
        Assert.Equal(StatusPedido.EmProducao, (await conferir.Pedidos.FindAsync(pedidoId))!.Status);
        Assert.Equal(10, (await conferir.Materiais.FindAsync(materialId))!.QuantidadeAtual);
        Assert.Empty(conferir.MovimentacoesEstoque);
    }

    [Fact]
    public async Task Orcamento_sem_pagamento_nao_avanca()
    {
        using var banco = new BancoDeTeste();
        int pedidoId;
        using (var db = banco.NovoContexto())
        {
            var pedido = Dados.NovoPedido(Dados.NovoCliente(), StatusPedido.Orcamento, preco: 100m); // nada pago
            db.Pedidos.Add(pedido);
            db.SaveChanges();
            pedidoId = pedido.Id;
        }

        ResultadoEtapa resultado;
        using (var db = banco.NovoContexto())
        {
            var servico = Servico(db);
            resultado = await servico.AvancarEtapaAsync((await servico.CarregarAsync(pedidoId))!);
        }

        Assert.False(resultado.Avancou);
        Assert.Contains("pagamento é antecipado", resultado.Erro);
        using var conferir = banco.NovoContexto();
        Assert.Equal(StatusPedido.Orcamento, (await conferir.Pedidos.FindAsync(pedidoId))!.Status);
    }

    // ---------- Excluir pedido ----------

    [Fact]
    public async Task Excluir_pedido_devolve_o_material_e_libera_o_numero()
    {
        using var banco = new BancoDeTeste();
        PedidoProntoParaProduzir(banco, emEstoque: 10);                            // pedido nº 1
        var (pedidoId, _) = PedidoProntoParaProduzir(banco, emEstoque: 10);        // pedido nº 2 (será excluído)

        using (var db = banco.NovoContexto())
        {
            var servico = Servico(db);
            await servico.AvancarEtapaAsync((await servico.CarregarAsync(pedidoId))!); // baixa 3 do material dele
        }

        bool devolveu;
        using (var db = banco.NovoContexto())
        {
            var servico = Servico(db);
            devolveu = await servico.ExcluirAsync((await servico.CarregarAsync(pedidoId))!);
        }
        Assert.True(devolveu);

        using (var conferir = banco.NovoContexto())
        {
            Assert.Null(await conferir.Pedidos.FindAsync(pedidoId));
            var materialDoExcluido = await conferir.Materiais.OrderBy(m => m.Id).LastAsync();
            Assert.Equal(10, materialDoExcluido.QuantidadeAtual); // voltou para o estoque
            // O histórico não aponta mais para o número (que vai ser reaproveitado)
            Assert.DoesNotContain(conferir.MovimentacoesEstoque, m => m.PedidoId == pedidoId);
        }

        // O próximo pedido reaproveita o número do excluído
        using var novoDb = banco.NovoContexto();
        var novo = Dados.NovoPedido(Dados.NovoCliente("Bia"));
        novoDb.Pedidos.Add(novo);
        await novoDb.SaveChangesAsync();
        Assert.Equal(pedidoId, novo.Id);
    }
}
