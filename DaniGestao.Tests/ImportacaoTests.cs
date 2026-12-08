using DaniGestao.Models;
using DaniGestao.Servicos;
using DaniGestao.Tests.Apoio;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Tests;

/// <summary>
/// Importação da planilha de controle (abas Clientes e Pedidos), no mesmo formato da planilha da Dani:
/// título nas primeiras linhas, cabeçalho na linha 4 e os dados logo abaixo.
/// </summary>
public class ImportacaoTests
{
    /// <summary>A planilha de exemplo. Os parâmetros simulam a Dani editando a planilha depois de já ter importado.</summary>
    private static MemoryStream PlanilhaDaDani(string telefoneMaya = "16992184614", string filhosMaya = "Léo (5)",
                                               double valorPedido12 = 156.89, string produtoPedido12 = "Planner Literário",
                                               string bairroMaya = "Jardim Amélia") => new PlanilhaDeTeste()
        .Aba("Clientes",
            ["Cadastro de clientes"], [], [],
            ["Nome da cliente (único)", "Telefone", "Bairro", "Cidade", "Aniversário dela", "Filhos", "Como conheceu", "Observações"],
            ["Maya Lima", telefoneMaya, bairroMaya, "Serrana/SP", new DateTime(1990, 5, 16), filhosMaya, "Instagram", "Prefere tons pastel"],
            ["Joana Prado", "(16) 3333-4444", "Retirada", "Ribeirão Preto/SP", null, null, "Indicação", null])
        .Aba("Pedidos",
            ["Controle de pedidos"], [], [],
            ["Nº do pedido", "Data do pedido", "Nome da cliente", "Telefone (vem do cadastro)", "Produto(s)", "Categoria", "Valor (R$)", "Custo: material, frete e taxas", "Data de entrega", "Pós-venda"],
            [12, new DateTime(2025, 3, 10), "Maya Lima", null, produtoPedido12, "Planner", valorPedido12, 48.5, new DateTime(2025, 3, 20), "Feito"],
            [13, new DateTime(2025, 4, 2), "Joana Prado", null, "Tags", "Festa", 40, 12.3, null, null],
            [15, new DateTime(2025, 2, 1), "Carla Nova", "16988887777", "Cortesia", "Brinde", 0, 5, new DateTime(2025, 2, 5), null],
            [null, null, null, null, null, null, null, null, null, null]) // linha vazia no fim: ignorada
        .Gerar();

    [Fact]
    public async Task Previa_mostra_tudo_mas_nao_grava_nada()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.NovoContexto();

        var r = await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(), simular: true);

        Assert.Equal(2, r.ClientesNovos);
        Assert.Equal(1, r.ClientesCriadosPeloPedido); // Carla está nos pedidos mas não na aba de clientes
        Assert.Equal(3, r.PedidosNovos);
        Assert.Equal(196.89m, r.ValorPedidos);         // 156,89 + 40 + 0

        using var conferir = banco.NovoContexto();
        Assert.Empty(conferir.Clientes);
        Assert.Empty(conferir.Pedidos);
    }

    [Fact]
    public async Task Importa_clientes_com_telefone_formatado_e_observacoes()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
            await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(), simular: false);

        using var conferir = banco.NovoContexto();
        var maya = await conferir.Clientes.SingleAsync(c => c.Nome == "Maya Lima");
        Assert.Equal("(16) 99218-4614", maya.Telefone);
        Assert.Equal("Jardim Amélia", maya.Endereco);
        Assert.Equal(new DateTime(1990, 5, 16), maya.Aniversario);
        Assert.Contains("Filhos: Léo (5)", maya.Observacoes);
        Assert.Contains("Como conheceu: Instagram", maya.Observacoes);
        Assert.Equal(new DateTime(2025, 3, 10), maya.CadastradoEm); // data da primeira compra

        var joana = await conferir.Clientes.SingleAsync(c => c.Nome == "Joana Prado");
        Assert.Equal("(16) 3333-4444", joana.Telefone);
        Assert.Null(joana.Endereco);                                  // "Retirada" não é bairro
        Assert.Contains("retirar no atelier", joana.Observacoes);
    }

    [Fact]
    public async Task Pedidos_entram_como_antigos_pagos_e_com_o_numero_da_planilha()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
            await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(), simular: false);

        using var conferir = banco.NovoContexto();
        var pedido = await conferir.Pedidos.Include(p => p.Itens).Include(p => p.Pagamentos).SingleAsync(p => p.Id == 12);
        Assert.True(pedido.Historico);                     // não mexe no estoque
        Assert.False(pedido.MexeNoEstoque);
        Assert.Equal(StatusPedido.Entregue, pedido.Status);
        Assert.Equal(156.89m, pedido.ValorTotal);
        Assert.Equal(156.89m, pedido.ValorPago);           // entra pago
        Assert.Equal(48.50m, pedido.CustoInformado);
        Assert.Equal("Planner Literário", Assert.Single(pedido.Itens).Produto);
        Assert.Contains("pedido nº 12", pedido.Observacoes);

        // Sem data de entrega na planilha: usa a data do pedido
        var semEntrega = await conferir.Pedidos.SingleAsync(p => p.Id == 13);
        Assert.Equal(new DateTime(2025, 4, 2), semEntrega.DataEntrega);

        // Cortesia (valor 0): sem pagamento registrado
        var cortesia = await conferir.Pedidos.Include(p => p.Pagamentos).SingleAsync(p => p.Id == 15);
        Assert.Empty(cortesia.Pagamentos);
    }

    [Fact]
    public async Task Importar_de_novo_nao_duplica()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
            await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(), simular: false);

        ResultadoImportacao segunda;
        using (var db = banco.NovoContexto())
            segunda = await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(), simular: false);

        Assert.Equal(0, segunda.ClientesNovos + segunda.ClientesCriadosPeloPedido + segunda.PedidosNovos);
        Assert.Equal(0, segunda.ClientesAtualizados + segunda.PedidosAtualizados); // nada mudou na planilha
        Assert.Equal(2, segunda.ClientesExistentes);
        Assert.Equal(3, segunda.PedidosJaImportados);
        Assert.False(segunda.TemAlgoParaImportar);

        using var conferir = banco.NovoContexto();
        Assert.Equal(3, await conferir.Clientes.CountAsync());
        Assert.Equal(3, await conferir.Pedidos.CountAsync());
    }

    [Fact]
    public async Task Linha_sem_data_vira_aviso_e_nao_e_importada()
    {
        var planilha = new PlanilhaDeTeste()
            .Aba("Pedidos",
                ["Nº do pedido", "Data do pedido", "Nome da cliente", "Produto(s)", "Valor (R$)"],
                [1, null, "Ana", "Tags", 30])
            .Gerar();
        using var banco = new BancoDeTeste();
        using var db = banco.NovoContexto();

        var r = await new ImportacaoPlanilha(db).ImportarAsync(planilha, simular: true);

        Assert.Equal(0, r.PedidosNovos);
        Assert.Contains(r.Avisos, a => a.Contains("sem data"));
    }

    [Fact]
    public async Task Arquivo_que_nao_e_planilha_da_erro_explicado()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.NovoContexto();
        using var arquivoErrado = new MemoryStream("isto não é um Excel"u8.ToArray());

        var erro = await Assert.ThrowsAsync<InvalidDataException>(() => new ImportacaoPlanilha(db).ImportarAsync(arquivoErrado, simular: true));
        Assert.Contains(".xlsx", erro.Message);
    }

    [Fact]
    public async Task Planilha_sem_as_abas_esperadas_da_erro_explicado()
    {
        var planilha = new PlanilhaDeTeste().Aba("Outra coisa", ["Coluna A", "Coluna B"], ["x", "y"]).Gerar();
        using var banco = new BancoDeTeste();
        using var db = banco.NovoContexto();

        var erro = await Assert.ThrowsAsync<InvalidDataException>(() => new ImportacaoPlanilha(db).ImportarAsync(planilha, simular: true));
        Assert.Contains("Não encontrei as abas", erro.Message);
    }

    // ---------- Sincronização: planilha editada depois da primeira importação ----------

    [Fact]
    public async Task Planilha_editada_atualiza_a_cliente_sem_perder_o_que_foi_escrito_no_sistema()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
            await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(), simular: false);

        // A Dani anotou algo no cadastro pelo sistema
        using (var db = banco.NovoContexto())
        {
            var maya = await db.Clientes.SingleAsync(c => c.Nome == "Maya Lima");
            maya.Observacoes += "\nGosta de laço de cetim";
            await db.SaveChangesAsync();
        }

        // ...e depois mudou o telefone e os filhos na planilha
        ResultadoImportacao r;
        using (var db = banco.NovoContexto())
            r = await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(telefoneMaya: "16994477561", filhosMaya: "Léo (5) e Bia (2)"), simular: false);

        Assert.Equal(1, r.ClientesAtualizados);
        var linha = Assert.Single(r.Clientes, c => c.Atualizada);
        Assert.Contains(linha.Mudancas!, m => m == "telefone: (16) 99218-4614 → (16) 99447-7561");

        using var conferir = banco.NovoContexto();
        var cliente = await conferir.Clientes.SingleAsync(c => c.Nome == "Maya Lima");
        Assert.Equal("(16) 99447-7561", cliente.Telefone);
        Assert.Contains("Filhos: Léo (5) e Bia (2)", cliente.Observacoes);
        Assert.DoesNotContain("Filhos: Léo (5)\n", cliente.Observacoes);       // a linha antiga foi trocada
        Assert.Contains("Gosta de laço de cetim", cliente.Observacoes);       // o que foi escrito no sistema ficou
        Assert.Equal(3, await conferir.Clientes.CountAsync());                // sem duplicar
    }

    [Fact]
    public async Task Planilha_editada_atualiza_o_pedido_e_o_pagamento_pelo_numero()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
            await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(), simular: false);

        ResultadoImportacao r;
        using (var db = banco.NovoContexto())
            r = await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(valorPedido12: 160, produtoPedido12: "Planner Literário A5"), simular: false);

        Assert.Equal(1, r.PedidosAtualizados);
        Assert.Equal(0, r.PedidosNovos); // mudou o valor, mas NÃO virou pedido novo (antes duplicava)

        using var conferir = banco.NovoContexto();
        var pedido = await conferir.Pedidos.Include(p => p.Itens).Include(p => p.Pagamentos).SingleAsync(p => p.Id == 12);
        Assert.Equal("Planner Literário A5", Assert.Single(pedido.Itens).Produto);
        Assert.Equal(160m, pedido.ValorTotal);
        Assert.Equal(160m, pedido.ValorPago);   // o pagamento da importação acompanhou o valor novo
        Assert.Equal(3, await conferir.Pedidos.CountAsync());
    }

    [Fact]
    public async Task Previa_mostra_o_que_vai_mudar_mas_nao_grava()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
            await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(), simular: false);

        ResultadoImportacao previa;
        using (var db = banco.NovoContexto())
            previa = await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(telefoneMaya: "16994477561"), simular: true);

        Assert.Equal(1, previa.ClientesAtualizados);
        Assert.True(previa.TemAlgoParaImportar);
        using var conferir = banco.NovoContexto();
        Assert.Equal("(16) 99218-4614", (await conferir.Clientes.SingleAsync(c => c.Nome == "Maya Lima")).Telefone); // não gravou
    }

    [Fact]
    public async Task Endereco_completo_digitado_no_sistema_nao_e_trocado_pelo_bairro()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
            await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(), simular: false);
        using (var db = banco.NovoContexto())
        {
            (await db.Clientes.SingleAsync(c => c.Nome == "Maya Lima")).Endereco = "Rua Moacir Borin, 60 - Jardim Amélia";
            await db.SaveChangesAsync();
        }

        using (var db = banco.NovoContexto())
            await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(bairroMaya: "Centro"), simular: false);

        using var conferir = banco.NovoContexto();
        Assert.Equal("Rua Moacir Borin, 60 - Jardim Amélia", (await conferir.Clientes.SingleAsync(c => c.Nome == "Maya Lima")).Endereco);
    }

    [Fact]
    public async Task Pedido_feito_no_sistema_nunca_e_alterado_pela_planilha()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
        {
            // Pedido nº 13 feito no sistema (sem a marca "Importado da planilha")
            db.Pedidos.Add(new Pedido
            {
                Id = 13, Cliente = Dados.NovoCliente("Bia Souza"), Status = StatusPedido.Orcamento,
                Itens = [new ItemPedido { Produto = "Agenda", Quantidade = 1, PrecoUnitario = 80m }]
            });
            await db.SaveChangesAsync();
        }

        ResultadoImportacao r;
        using (var db = banco.NovoContexto())
            r = await new ImportacaoPlanilha(db).ImportarAsync(PlanilhaDaDani(), simular: false);

        using var conferir = banco.NovoContexto();
        var doSistema = await conferir.Pedidos.Include(p => p.Itens).Include(p => p.Cliente).SingleAsync(p => p.Id == 13);
        Assert.Equal("Bia Souza", doSistema.Cliente!.Nome);                   // intacto
        Assert.Equal("Agenda", Assert.Single(doSistema.Itens).Produto);
        Assert.Contains(r.Avisos, a => a.Contains("nº 13 já é de um pedido feito no sistema"));
        Assert.Equal(4, await conferir.Pedidos.CountAsync());                  // o da planilha entrou com outro número
    }
}
