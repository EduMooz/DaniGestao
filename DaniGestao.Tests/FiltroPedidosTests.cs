using DaniGestao.Models;
using DaniGestao.Servicos;

namespace DaniGestao.Tests;

/// <summary>Ordenação e filtros da lista de pedidos (painel "Ordenar e filtrar").</summary>
public class FiltroPedidosTests
{
    private static Pedido Criar(int id, string cliente, DateTime prazo, decimal valor = 100m, decimal pago = 0m,
        StatusPedido status = StatusPedido.EmProducao, FormaEntrega entrega = FormaEntrega.Retirada)
    {
        var pedido = new Pedido
        {
            Id = id,
            Cliente = new Cliente { Nome = cliente },
            DataEntrega = prazo,
            Status = status,
            FormaEntrega = entrega,
            Itens = [new ItemPedido { Produto = "Planner", Quantidade = 1, PrecoUnitario = valor }]
        };
        if (pago > 0) pedido.Pagamentos.Add(new Pagamento { Valor = pago });
        return pedido;
    }

    private static readonly DateTime Dia1 = new(2026, 12, 1);

    private static List<Pedido> Exemplo() =>
    [
        Criar(10, "bianca Souza", Dia1, valor: 100, pago: 100, status: StatusPedido.Entregue),
        Criar(12, "Ágata Lima", Dia1.AddDays(3), valor: 80, pago: 40, entrega: FormaEntrega.Entrega),
        Criar(11, "Carla Dias", Dia1.AddDays(6), valor: 0),
        Criar(13, "Ana Paula", Dia1.AddDays(10), valor: 50, status: StatusPedido.Cancelado)
    ];

    private static int[] Ids(List<Pedido> lista) => lista.Select(p => p.Id).ToArray();

    [Fact]
    public void Sem_ordem_mantem_a_ordem_que_veio()
    {
        Assert.Equal(new[] { 10, 12, 11, 13 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos())));
    }

    [Fact]
    public void Ordena_pelo_numero_do_pedido_nos_dois_sentidos()
    {
        Assert.Equal(new[] { 13, 12, 11, 10 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Ordem = FiltroPedidos.NumeroMaior })));
        Assert.Equal(new[] { 10, 11, 12, 13 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Ordem = FiltroPedidos.NumeroMenor })));
    }

    [Fact]
    public void Ordena_pelo_nome_ignorando_acento_e_maiuscula()
    {
        // "Ágata" fica junto do A (e não depois do Z) e "bianca" minúsculo fica no B
        Assert.Equal(new[] { 12, 13, 10, 11 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Ordem = FiltroPedidos.NomeAZ })));
        Assert.Equal(new[] { 11, 10, 13, 12 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Ordem = FiltroPedidos.NomeZA })));
    }

    [Fact]
    public void Filtra_o_prazo_por_um_dia_so()
    {
        var soDe = FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { PrazoDe = Dia1.AddDays(3) });
        var soAte = FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { PrazoAte = Dia1.AddDays(3) });
        Assert.Equal(new[] { 12 }, Ids(soDe));
        Assert.Equal(new[] { 12 }, Ids(soAte));
    }

    [Fact]
    public void Filtra_o_prazo_por_periodo_incluindo_os_dois_dias()
    {
        var filtros = new FiltrosPedidos { PrazoDe = Dia1, PrazoAte = Dia1.AddDays(6) };
        Assert.Equal(new[] { 10, 12, 11 }, Ids(FiltroPedidos.Aplicar(Exemplo(), filtros)));
    }

    [Fact]
    public void Periodo_com_datas_invertidas_e_arrumado()
    {
        var filtros = new FiltrosPedidos { PrazoDe = Dia1.AddDays(6), PrazoAte = Dia1 };
        Assert.Equal((Dia1, Dia1.AddDays(6)), filtros.Periodo()!.Value);
        Assert.Equal(new[] { 10, 12, 11 }, Ids(FiltroPedidos.Aplicar(Exemplo(), filtros)));
    }

    [Fact]
    public void Filtra_entrega_ou_retirada()
    {
        Assert.Equal(new[] { 12 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Entrega = FormaEntrega.Entrega })));
        Assert.Equal(new[] { 10, 11, 13 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Entrega = FormaEntrega.Retirada })));
    }

    [Fact]
    public void Filtra_entregue_e_nao_entregue_sem_contar_cancelado()
    {
        Assert.Equal(new[] { 10 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Situacao = FiltroPedidos.Entregue })));
        Assert.Equal(new[] { 12, 11 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Situacao = FiltroPedidos.NaoEntregue })));
    }

    [Fact]
    public void Filtra_pago_sem_valor_e_nao_pago()
    {
        Assert.Equal(new[] { 10 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Pagamento = FiltroPedidos.Pago })));
        Assert.Equal(new[] { 11 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Pagamento = FiltroPedidos.SemValor })));
        // pago pela metade conta como "não pago"; o cancelado não aparece
        Assert.Equal(new[] { 12 }, Ids(FiltroPedidos.Aplicar(Exemplo(), new FiltrosPedidos { Pagamento = FiltroPedidos.NaoPago })));
    }

    [Fact]
    public void Filtros_e_ordem_funcionam_juntos()
    {
        var filtros = new FiltrosPedidos
        {
            PrazoDe = Dia1, PrazoAte = Dia1.AddDays(10),
            Situacao = FiltroPedidos.NaoEntregue,
            Ordem = FiltroPedidos.NumeroMaior
        };
        Assert.Equal(new[] { 12, 11 }, Ids(FiltroPedidos.Aplicar(Exemplo(), filtros)));
        Assert.Equal(2, filtros.QuantidadeFiltros);
    }

    [Theory]
    [InlineData(null, false, "abertos")]          // sem aba e sem filtro: padrão "Em aberto"
    [InlineData(null, true, "todos")]             // sem aba, com filtro: todas as etapas
    [InlineData("Pronto", true, "Pronto")]        // aba escolhida é respeitada
    public void Escolhe_a_aba_conforme_os_filtros(string? aba, bool comFiltro, string esperado)
    {
        var filtros = comFiltro ? new FiltrosPedidos { Entrega = FormaEntrega.Entrega } : new FiltrosPedidos();
        Assert.Equal(esperado, FiltroPedidos.AbaEfetiva(aba, filtros));
    }

    [Fact]
    public void Aba_que_contradiz_o_filtro_vira_todos()
    {
        Assert.Equal("todos", FiltroPedidos.AbaEfetiva("abertos", new FiltrosPedidos { Situacao = FiltroPedidos.Entregue }));
        Assert.Equal("todos", FiltroPedidos.AbaEfetiva("Entregue", new FiltrosPedidos { Situacao = FiltroPedidos.NaoEntregue }));
        Assert.Equal("todos", FiltroPedidos.AbaEfetiva("areceber", new FiltrosPedidos { Pagamento = FiltroPedidos.Pago }));
    }

    [Fact]
    public void Rota_guarda_so_o_que_foi_escolhido()
    {
        var filtros = new FiltrosPedidos { Ordem = FiltroPedidos.NomeAZ, PrazoDe = Dia1, Pagamento = FiltroPedidos.NaoPago };
        var rota = filtros.ParaRota();
        Assert.Equal(3, rota.Count);
        Assert.Equal("2026-12-01", rota["prazoDe"]);
        Assert.Equal(new[] { "Prazo em 01/12/2026", "Não pago" }, filtros.Descricoes());
    }
}
