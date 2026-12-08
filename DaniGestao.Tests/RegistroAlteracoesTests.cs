using System.Globalization;
using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Tests.Apoio;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Tests;

/// <summary>Registro de alterações (quem, quando, o quê): gravado sozinho a cada SaveChanges.</summary>
public class RegistroAlteracoesTests
{
    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");

    private static string Real(decimal valor) => valor.ToString("C", PtBR);

    /// <summary>Contexto do teste com a "dani" como usuária logada.</summary>
    private static PapelariaContext Contexto(BancoDeTeste banco)
    {
        var db = banco.NovoContexto();
        db.UsuarioFixo = "dani";
        return db;
    }

    private static List<RegistroAlteracao> Registros(BancoDeTeste banco)
    {
        using var db = banco.NovoContexto();
        return db.RegistrosAlteracao.OrderBy(r => r.Id).ToList();
    }

    /// <summary>Cria um pedido sem registrar (para o teste começar com o registro vazio).</summary>
    private static int CriarPedidoSemRegistro(BancoDeTeste banco, decimal preco = 100m)
    {
        using var db = banco.NovoContexto();
        using (db.SemRegistro())
        {
            var pedido = Dados.NovoPedido(Dados.NovoCliente(), preco: preco);
            db.Pedidos.Add(pedido);
            db.SaveChanges();
            return pedido.Id;
        }
    }

    [Fact]
    public void Criar_cliente_registra_quem_quando_e_o_que()
    {
        using var banco = new BancoDeTeste();
        var antes = DateTime.Now.AddSeconds(-1);
        using (var db = Contexto(banco))
        {
            db.Clientes.Add(Dados.NovoCliente("Maya Lima"));
            db.SaveChanges();
        }

        var r = Assert.Single(Registros(banco));
        Assert.Equal(AcaoRegistro.Criou, r.Acao);
        Assert.Equal("Cliente", r.Entidade);
        Assert.Equal("Cliente Maya Lima", r.Descricao);
        Assert.Equal("dani", r.Usuario);
        Assert.True(r.Data >= antes);
        Assert.NotNull(r.EntidadeId);
    }

    [Fact]
    public void Sem_usuario_logado_aparece_sistema()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
        {
            db.Clientes.Add(Dados.NovoCliente());
            db.SaveChanges();
        }
        Assert.Equal("sistema", Assert.Single(Registros(banco)).Usuario);
    }

    [Fact]
    public void Novo_pedido_vira_uma_linha_so_com_o_numero_de_verdade()
    {
        using var banco = new BancoDeTeste();
        int id;
        using (var db = Contexto(banco))
        {
            var pedido = Dados.NovoPedido(Dados.NovoCliente("Bia"), preco: 80m, pago: 80m);
            db.Pedidos.Add(pedido);
            db.SaveChanges();
            id = pedido.Id;
        }

        // Cliente novo + pedido; os itens e o pagamento do pedido novo não geram linhas separadas
        var registros = Registros(banco);
        Assert.Equal(2, registros.Count);
        var r = Assert.Single(registros, x => x.Entidade == "Pedido");
        Assert.Equal(AcaoRegistro.Criou, r.Acao);
        Assert.Equal($"Pedido nº {id}", r.Descricao);
        Assert.Equal(id, r.PedidoId);
        Assert.Contains("Cliente: Bia", r.Detalhe);
        Assert.Contains($"Total: {Real(80m)}", r.Detalhe);
        Assert.Contains("Planner × 1", r.Detalhe);
    }

    [Fact]
    public void Alterar_pedido_mostra_cada_campo_antes_e_depois()
    {
        using var banco = new BancoDeTeste();
        var id = CriarPedidoSemRegistro(banco);
        using (var db = Contexto(banco))
        {
            var pedido = db.Pedidos.Find(id)!;
            pedido.DataEntrega = new DateTime(2026, 12, 20);
            pedido.Status = StatusPedido.Pronto;
            db.SaveChanges();
        }

        var r = Assert.Single(Registros(banco));
        Assert.Equal(AcaoRegistro.Alterou, r.Acao);
        Assert.Equal(id, r.PedidoId);
        Assert.Contains("Prazo de entrega: 17/03/2026 → 20/12/2026", r.Detalhe);
        Assert.Contains("Status: Orçamento → Pronto", r.Detalhe);
    }

    [Fact]
    public void Salvar_sem_mudar_nada_nao_registra()
    {
        using var banco = new BancoDeTeste();
        var id = CriarPedidoSemRegistro(banco);
        using (var db = Contexto(banco))
        {
            var pedido = db.Pedidos.Include(p => p.Itens).First(p => p.Id == id);
            pedido.Status = pedido.Status; // mesmo valor
            // Troca os itens por iguais (como faz a tela de editar)
            db.ItensPedido.RemoveRange(pedido.Itens);
            pedido.Itens = [new ItemPedido { Produto = "Planner", Quantidade = 1, PrecoUnitario = 100m }];
            db.SaveChanges();
        }
        Assert.Empty(Registros(banco));
    }

    [Fact]
    public void Trocar_os_itens_mostra_a_lista_antes_e_depois()
    {
        using var banco = new BancoDeTeste();
        var id = CriarPedidoSemRegistro(banco);
        using (var db = Contexto(banco))
        {
            var pedido = db.Pedidos.Include(p => p.Itens).First(p => p.Id == id);
            db.ItensPedido.RemoveRange(pedido.Itens);
            pedido.Itens = [new ItemPedido { Produto = "Planner", Quantidade = 2, PrecoUnitario = 90m }];
            db.SaveChanges();
        }

        var r = Assert.Single(Registros(banco));
        Assert.Equal($"Pedido nº {id}", r.Descricao);
        Assert.Equal($"Itens: Planner × 1 ({Real(100m)}) → Planner × 2 ({Real(90m)})", r.Detalhe);
    }

    [Fact]
    public void Pagamento_de_pedido_existente_aparece_no_historico_do_pedido()
    {
        using var banco = new BancoDeTeste();
        var id = CriarPedidoSemRegistro(banco);
        using (var db = Contexto(banco))
        {
            db.Pagamentos.Add(new Pagamento { PedidoId = id, Valor = 50m, Forma = FormaPagamento.Pix, Data = new DateTime(2026, 12, 7) });
            db.SaveChanges();
        }

        var r = Assert.Single(Registros(banco));
        Assert.Equal(AcaoRegistro.Criou, r.Acao);
        Assert.Equal("Pagamento", r.Entidade);
        Assert.Equal(id, r.PedidoId);
        Assert.Contains(Real(50m), r.Detalhe);
        Assert.Contains("07/12/2026", r.Detalhe);
    }

    [Fact]
    public void Excluir_pedido_registra_e_solta_o_historico_do_numero()
    {
        using var banco = new BancoDeTeste();
        var id = CriarPedidoSemRegistro(banco);
        using (var db = Contexto(banco))
        {
            db.Pedidos.Find(id)!.Status = StatusPedido.Pronto;
            db.SaveChanges();
        }
        using (var db = Contexto(banco))
        {
            var pedido = db.Pedidos.Include(p => p.Itens).Include(p => p.Pagamentos).First(p => p.Id == id);
            db.Pedidos.Remove(pedido);
            db.SaveChanges();
        }

        var registros = Registros(banco);
        Assert.Equal(2, registros.Count);
        var exclusao = registros[1];
        Assert.Equal(AcaoRegistro.Excluiu, exclusao.Acao);
        Assert.Equal($"Pedido nº {id}", exclusao.Descricao);
        // Um pedido novo pode ganhar este número: o histórico antigo não pode aparecer nele
        Assert.All(registros, r => Assert.Null(r.PedidoId));
    }

    [Fact]
    public void Senha_alterada_nunca_grava_o_hash()
    {
        using var banco = new BancoDeTeste();
        int id;
        using (var db = banco.NovoContexto())
        using (db.SemRegistro())
        {
            var usuario = new Usuario { Nome = "Dani", Login = "dani", SenhaHash = "hash-antigo" };
            db.Usuarios.Add(usuario);
            db.SaveChanges();
            id = usuario.Id;
        }
        using (var db = Contexto(banco))
        {
            db.Usuarios.Find(id)!.SenhaHash = "hash-novo";
            db.SaveChanges();
        }

        var r = Assert.Single(Registros(banco));
        Assert.Equal("Senha alterada", r.Detalhe);
        Assert.DoesNotContain("hash", r.Detalhe);
    }

    [Fact]
    public void SemRegistro_desliga_e_RegistrarAsync_grava_o_resumo()
    {
        using var banco = new BancoDeTeste();
        using (var db = Contexto(banco))
        {
            using (db.SemRegistro())
            {
                db.Clientes.Add(Dados.NovoCliente("Importada 1"));
                db.Clientes.Add(Dados.NovoCliente("Importada 2"));
                db.SaveChanges();
            }
            db.RegistrarAsync(AcaoRegistro.Importou, "Planilha", "Planilha clientes.xlsx", "Clientes novos: 2").GetAwaiter().GetResult();

            // Depois do "using", o registro automático volta a funcionar
            db.Clientes.Add(Dados.NovoCliente("Depois"));
            db.SaveChanges();
        }

        var registros = Registros(banco);
        Assert.Equal(2, registros.Count);
        Assert.Equal(AcaoRegistro.Importou, registros[0].Acao);
        Assert.Equal("dani", registros[0].Usuario);
        Assert.Equal("Cliente Depois", registros[1].Descricao);
    }
}
