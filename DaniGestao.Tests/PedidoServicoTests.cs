using DaniGestao.Models;
using DaniGestao.Servicos;
using DaniGestao.Tests.Apoio;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Tests;

/// <summary>
/// Regras do PedidoServico que antes ficavam escondidas dentro da tela de pedidos:
/// montar o pedido do formulário (preço, ficha, materiais, entrega, pagamento) e editar acertando o estoque.
/// Repare que nenhum destes testes precisa de tela, TempData ou HttpContext: é a vantagem de separar as regras.
/// </summary>
public class PedidoServicoTests
{
    private static PedidoServico Servico(Data.PapelariaContext db) => new(db, new EstoqueServico(db));

    /// <summary>Salva uma cliente e devolve o Id (o formulário manda só o número da cliente).</summary>
    private static int SalvarCliente(BancoDeTeste banco, Cliente cliente)
    {
        using var db = banco.NovoContexto();
        db.Clientes.Add(cliente);
        db.SaveChanges();
        return cliente.Id;
    }

    /// <summary>Um pedido como chega do formulário: com o número da cliente e um item de R$ 90.</summary>
    private static Pedido DoFormulario(int clienteId) => new()
    {
        ClienteId = clienteId,
        DataPedido = new DateTime(2026, 3, 10),
        DataEntrega = new DateTime(2026, 3, 17),
        Itens = [new ItemPedido { Produto = "Planner", Quantidade = 1, PrecoBase = 90m }]
    };

    [Fact]
    public async Task Preco_da_unidade_soma_os_adicionais()
    {
        using var banco = new BancoDeTeste();
        var pedido = DoFormulario(SalvarCliente(banco, Dados.NovoCliente()));
        pedido.Itens[0].Adicionais =
        [
            new ItemAdicional { Descricao = "Nome em dourado", Valor = 10m },
            new ItemAdicional { Descricao = "", Valor = 99m } // linha em branco: ignorada
        ];

        using var db = banco.NovoContexto();
        var (_, erros) = await Servico(db).PrepararAsync(pedido);

        Assert.Empty(erros);
        Assert.Equal(100m, pedido.Itens[0].PrecoUnitario); // 90 + 10
        Assert.Single(pedido.Itens[0].Adicionais);
    }

    [Fact]
    public async Task Materiais_da_ficha_seguem_a_quantidade_e_o_lote()
    {
        using var banco = new BancoDeTeste();
        int produtoId, materialId;
        using (var db = banco.NovoContexto())
        {
            // Ficha de um LOTE de 5 sacolinhas: 60 min e 10 folhas de papel
            var papel = Dados.NovoMaterial();
            var produto = new Produto { Nome = "Sacolinha", TempoProducaoMinutos = 60, PecasPorLote = 5 };
            produto.Materiais.Add(new ProdutoMaterial { Material = papel, Quantidade = 10 });
            db.Produtos.Add(produto);
            db.SaveChanges();
            (produtoId, materialId) = (produto.Id, papel.Id);
        }
        var pedido = DoFormulario(SalvarCliente(banco, Dados.NovoCliente()));
        pedido.Itens[0] = new ItemPedido { Produto = "Sacolinha", ProdutoId = produtoId, Quantidade = 3, PrecoBase = 27.10m };

        using (var db = banco.NovoContexto())
            await Servico(db).PrepararAsync(pedido);

        Assert.Equal(12, pedido.Itens[0].TempoPrevistoMinutos);   // 60 min ÷ 5 peças
        var material = Assert.Single(pedido.Materiais);
        Assert.Equal(materialId, material.MaterialId);
        Assert.Equal(6, material.Quantidade);                      // 10 folhas × 3 ÷ 5
        Assert.False(material.Extra);                              // veio da ficha
    }

    [Fact]
    public async Task Retirada_nao_tem_frete_nem_endereco()
    {
        using var banco = new BancoDeTeste();
        var pedido = DoFormulario(SalvarCliente(banco, Dados.NovoCliente()));
        pedido.FormaEntrega = FormaEntrega.Retirada;
        pedido.ValorFrete = 15m;
        pedido.EnderecoEntrega = "Rua X";

        using var db = banco.NovoContexto();
        await Servico(db).PrepararAsync(pedido);

        Assert.Equal(0m, pedido.ValorFrete);
        Assert.Null(pedido.EnderecoEntrega);
    }

    [Fact]
    public async Task Entrega_sem_endereco_usa_o_endereco_do_cadastro()
    {
        using var banco = new BancoDeTeste();
        var cliente = Dados.NovoCliente();
        cliente.Endereco = "Rua Moacir Borin, 60";
        cliente.Cidade = "Serrana/SP";
        var pedido = DoFormulario(SalvarCliente(banco, cliente));
        pedido.FormaEntrega = FormaEntrega.Entrega;

        using var db = banco.NovoContexto();
        var (_, erros) = await Servico(db).PrepararAsync(pedido);

        Assert.Empty(erros);
        Assert.Equal("Rua Moacir Borin, 60 — Serrana/SP", pedido.EnderecoEntrega);
    }

    [Fact]
    public async Task Pagar_depois_so_para_cliente_fiel()
    {
        using var banco = new BancoDeTeste();
        var pedido = DoFormulario(SalvarCliente(banco, Dados.NovoCliente(fiel: false)));
        pedido.CondicaoPagamento = CondicaoPagamento.Depois;

        using var db = banco.NovoContexto();
        var (_, erros) = await Servico(db).PrepararAsync(pedido);

        var erro = Assert.Single(erros);
        Assert.Equal(nameof(Pedido.CondicaoPagamento), erro.Campo);
        Assert.Contains("clientes fiéis", erro.Mensagem);
    }

    [Fact]
    public async Task Prazo_antes_da_data_do_pedido_e_pedido_sem_itens_dao_erro()
    {
        using var banco = new BancoDeTeste();
        var pedido = DoFormulario(SalvarCliente(banco, Dados.NovoCliente()));
        pedido.DataEntrega = pedido.DataPedido.AddDays(-1);
        pedido.Itens.Clear();

        using var db = banco.NovoContexto();
        var (_, erros) = await Servico(db).PrepararAsync(pedido);

        Assert.Contains(erros, e => e.Campo == nameof(Pedido.DataEntrega));
        Assert.Contains(erros, e => e.Mensagem.Contains("pelo menos um item"));
    }

    [Fact]
    public void Cliente_nao_fiel_precisa_pagar_para_comecar_a_producao()
    {
        var cliente = Dados.NovoCliente();
        var pedido = Dados.NovoPedido(cliente, StatusPedido.EmProducao, preco: 100m);

        var erro = PedidoServico.ErroStatusSemPagamento(pedido, cliente, valorPago: 0m);
        Assert.NotNull(erro);
        Assert.Contains("100,00", erro); // "Falta R$ 100,00" (o R$ vem com espaço especial do Windows, por isso confere só o número)
        Assert.Null(PedidoServico.ErroStatusSemPagamento(pedido, cliente, valorPago: 100m));
        Assert.Null(PedidoServico.ErroStatusSemPagamento(pedido, Dados.NovoCliente(fiel: true), valorPago: 0m));
    }

    [Theory]
    [InlineData(StatusPedido.Orcamento, false, false, false)]
    [InlineData(StatusPedido.EmProducao, false, false, true)]
    [InlineData(StatusPedido.Cancelado, true, false, true)]   // cancelado depois de produzido: material já foi usado
    [InlineData(StatusPedido.Cancelado, false, false, false)]
    [InlineData(StatusPedido.EmProducao, false, true, false)] // pedido antigo nunca fica baixado
    public void Quando_o_material_fica_baixado_na_edicao(StatusPedido status, bool estavaBaixado, bool antigo, bool esperado)
    {
        var dados = Dados.NovoPedido(Dados.NovoCliente(), status, historico: antigo);

        Assert.Equal(esperado, PedidoServico.DeveFicarBaixado(dados, estavaBaixado));
    }

    [Fact]
    public async Task Editar_a_lista_de_materiais_acerta_o_estoque()
    {
        using var banco = new BancoDeTeste();
        int pedidoId, materialId, clienteId;
        using (var db = banco.NovoContexto())
        {
            // Pedido em produção que usava 3 un. (estoque: 10 − 3 = 7)
            var material = Dados.NovoMaterial(quantidade: 7);
            var cliente = Dados.NovoCliente();
            var pedido = Dados.NovoPedido(cliente, StatusPedido.EmProducao, preco: 100m, pago: 100m);
            pedido.Materiais.Add(new PedidoMaterial { Material = material, Quantidade = 3 });
            pedido.EstoqueBaixado = true;
            db.Pedidos.Add(pedido);
            db.SaveChanges();
            (pedidoId, materialId, clienteId) = (pedido.Id, material.Id, cliente.Id);
        }

        string mensagem;
        using (var db = banco.NovoContexto())
        {
            var servico = Servico(db);
            var pedido = (await servico.CarregarAsync(pedidoId))!;
            var dados = Dados.NovoPedido(pedido.Cliente!, StatusPedido.EmProducao, preco: 100m);
            dados.ClienteId = clienteId;
            dados.Materiais = [new PedidoMaterial { MaterialId = materialId, Quantidade = 5 }]; // agora usa 5
            mensagem = await servico.AtualizarAsync(pedido, dados, pedido.Cliente!);
        }

        Assert.Contains("Estoque ajustado", mensagem);
        using var conferir = banco.NovoContexto();
        Assert.Equal(5, (await conferir.Materiais.FindAsync(materialId))!.QuantidadeAtual); // 7 + 3 devolvidos − 5
        Assert.Equal(2, await conferir.MovimentacoesEstoque.CountAsync());                 // devolução + baixa nova
    }
}
