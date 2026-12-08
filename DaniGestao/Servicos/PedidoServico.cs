using System.Globalization;
using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Servicos;

/// <summary>Erro de validação de um campo do pedido. Campo vazio = mensagem geral (aparece no topo do formulário).</summary>
public record ErroPedido(string Campo, string Mensagem);

/// <summary>Resultado de "avançar etapa": avançou ou não (com o motivo) e se deu baixa no estoque agora.</summary>
public record ResultadoEtapa(bool Avancou, string? Erro = null, bool BaixouEstoque = false);

/// <summary>
/// Regras de negócio dos pedidos: montar o pedido a partir do formulário, regras de pagamento,
/// avançar etapa (com baixa no estoque), salvar, editar e excluir.
///
/// O PedidosController (a tela) chama estes métodos e só decide QUAL mensagem mostrar e PARA ONDE ir.
/// Aqui não existe TempData, ModelState nem View: só regras e banco. Por isso dá para testar direto.
/// </summary>
public class PedidoServico(PapelariaContext db, EstoqueServico estoque)
{
    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");
    private static string Real(decimal valor) => valor.ToString("C", PtBR);

    // ==========================================================
    // Consultas
    // ==========================================================

    /// <summary>Pedido completo (cliente, itens, pagamentos, materiais e fotos), ou null.</summary>
    public Task<Pedido?> CarregarAsync(int id) =>
        db.Pedidos
            .Include(p => p.Cliente)
            .Include(p => p.Itens).ThenInclude(i => i.Adicionais)
            .Include(p => p.Pagamentos.OrderBy(pg => pg.Data))
            .Include(p => p.Materiais).ThenInclude(pm => pm.Material)
            .Include(p => p.Arquivos.OrderByDescending(a => a.EnviadoEm))
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id);

    /// <summary>Conta no banco os pedidos confirmados da cliente (para o selo de cliente fiel 👑).</summary>
    public async Task ContarPedidosDaClienteAsync(Pedido pedido)
    {
        if (pedido.Cliente is null) return;
        pedido.Cliente.QuantidadePedidos = await db.Pedidos.CountAsync(p =>
            p.ClienteId == pedido.ClienteId && p.Status != StatusPedido.Orcamento && p.Status != StatusPedido.Cancelado);
    }

    // ==========================================================
    // Montar e validar o pedido do formulário
    // ==========================================================

    /// <summary>
    /// Completa o pedido que veio do formulário e aplica as regras do atelier:
    /// preço com adicionais, tempo da ficha, materiais (ficha + extras), cliente, datas, entrega e "pagar depois".
    /// Devolve a cliente (ou null) e a lista de erros (vazia = tudo certo).
    /// As linhas em branco do formulário já devem ter sido retiradas pela tela.
    /// </summary>
    public async Task<(Cliente? Cliente, List<ErroPedido> Erros)> PrepararAsync(Pedido pedido)
    {
        var erros = new List<ErroPedido>();
        void Erro(string mensagem, string campo = "") => erros.Add(new ErroPedido(campo, mensagem));

        if (pedido.Itens.Count == 0)
            Erro("Adicione pelo menos um item ao pedido.");

        // Preço de cada unidade = preço base + adicionais (ex.: 90 + nome em dourado 10 = 100)
        foreach (var item in pedido.Itens)
        {
            item.Adicionais = item.Adicionais.Where(a => !string.IsNullOrWhiteSpace(a.Descricao)).ToList();
            item.PrecoUnitario = item.PrecoBase + item.Adicionais.Sum(a => a.Valor);
        }

        // Produtos do catálogo: confere o vínculo e copia o tempo de produção da ficha
        var idsProdutos = pedido.Itens.Where(i => i.ProdutoId > 0).Select(i => i.ProdutoId!.Value).Distinct().ToList();
        var produtos = await db.Produtos.Include(p => p.Materiais)
            .Where(p => idsProdutos.Contains(p.Id))
            .AsSplitQuery()
            .ToDictionaryAsync(p => p.Id);
        foreach (var item in pedido.Itens)
        {
            if (item.ProdutoId is int idProduto && produtos.TryGetValue(idProduto, out var produto))
                // Tempo de uma unidade: no lote, o tempo da ficha dividido pelas peças do lote
                item.TempoPrevistoMinutos = (double)produto.TempoProducaoMinutos / Math.Max(1, produto.PecasPorLote);
            else
            {
                item.ProdutoId = null;
                item.TempoPrevistoMinutos = 0;
            }
        }

        // Materiais extras (escolhidos à mão): junta material repetido e confere se existe
        var extras = pedido.Materiais
            .Where(m => m.MaterialId > 0)
            .GroupBy(m => m.MaterialId)
            .Select(g => new PedidoMaterial { MaterialId = g.Key, Quantidade = Math.Round(g.Sum(m => m.Quantidade), 3), Extra = true })
            .ToList();
        var idsMateriais = extras.Select(m => m.MaterialId).ToList();
        var existentes = await db.Materiais.Where(m => idsMateriais.Contains(m.Id)).Select(m => m.Id).ToListAsync();
        if (existentes.Count != idsMateriais.Count)
            Erro("Algum material escolhido não existe mais no estoque.");

        // Materiais da ficha: quantidade da ficha × quantidade do item ÷ peças do lote
        // (recalculado a cada vez que o pedido é salvo). Ficha de uma peça: ÷ 1.
        var daFicha = pedido.Itens
            .Where(i => i.ProdutoId is not null)
            .SelectMany(i =>
            {
                var produto = produtos[i.ProdutoId!.Value];
                var pecas = Math.Max(1, produto.PecasPorLote);
                return produto.Materiais.Select(pm => (pm.MaterialId, Quantidade: pm.Quantidade * i.Quantidade / pecas));
            })
            .GroupBy(x => x.MaterialId)
            .Select(g => new PedidoMaterial { MaterialId = g.Key, Quantidade = Math.Round(g.Sum(x => x.Quantidade), 3), Extra = false })
            .Where(m => m.Quantidade > 0)
            .ToList();
        pedido.Materiais = daFicha.Concat(extras).ToList();

        // Cliente
        Cliente? cliente = null;
        if (pedido.ClienteId > 0)
        {
            cliente = await db.Clientes.FindAsync(pedido.ClienteId);
            if (cliente is null)
                Erro("Cliente não encontrado.", nameof(Pedido.ClienteId));
        }

        // Datas
        if (pedido.DataEntrega.Date < pedido.DataPedido.Date)
            Erro("O prazo de entrega não pode ser antes da data do pedido.", nameof(Pedido.DataEntrega));

        // Entrega ou retirada
        if (pedido.FormaEntrega == FormaEntrega.Retirada)
        {
            pedido.EnderecoEntrega = null;
            pedido.ValorFrete = 0; // retirada não tem frete
        }
        else if (string.IsNullOrWhiteSpace(pedido.EnderecoEntrega))
        {
            if (!string.IsNullOrWhiteSpace(cliente?.EnderecoCompleto))
                pedido.EnderecoEntrega = cliente.EnderecoCompleto; // usa o endereço do cadastro
            else if (cliente is not null)
                Erro("Informe o endereço de entrega (o cliente não tem endereço no cadastro).", nameof(Pedido.EnderecoEntrega));
        }

        // Pagar depois só para cliente fiel (marcada no cadastro)
        if (pedido.CondicaoPagamento == CondicaoPagamento.Depois && cliente is { Recorrente: false })
            Erro("\"Pagar depois\" é só para clientes fiéis. Marque a cliente como \"Cliente fiel\" no cadastro ou escolha outra condição.",
                 nameof(Pedido.CondicaoPagamento));

        return (cliente, erros);
    }

    // ==========================================================
    // Regras de pagamento
    // ==========================================================

    /// <summary>
    /// Regra do atelier no cadastro/edição: cliente que NÃO é fiel só pode ter o pedido salvo
    /// como "Elaboração de arte", "Em produção", "Pronto" ou "Entregue" se o pagamento exigido já foi recebido.
    /// Devolve a mensagem de erro, ou null se pode.
    /// </summary>
    public static string? ErroStatusSemPagamento(Pedido pedido, Cliente cliente, decimal valorPago)
    {
        if (cliente.Recorrente || pedido.Status is StatusPedido.Orcamento or StatusPedido.Cancelado)
            return null;

        var falta = pedido.EntradaNecessaria - valorPago;
        return falta <= 0 ? null :
            $"Cliente não marcada como fiel: para salvar como \"{pedido.Status.Nome()}\" é preciso ter recebido " +
            $"{Real(pedido.EntradaNecessaria)} ({pedido.CondicaoPagamento.Nome()}). Falta {Real(falta)}. " +
            "Salve como Orçamento ou informe o valor recebido.";
    }

    /// <summary>Aviso (sem bloquear) quando o pedido está em andamento sem o pagamento exigido, ou null.</summary>
    public static string? AvisoRegraDePagamento(Pedido pedido) =>
        pedido.Status != StatusPedido.Orcamento && pedido.Status != StatusPedido.Cancelado && !pedido.PodeIniciarProducao
            ? $"Atenção: este pedido está \"{pedido.Status.Nome()}\" mas ainda falta {Real(pedido.FaltaParaProduzir)} " +
              $"da condição \"{pedido.CondicaoPagamento.Nome()}\"."
            : null;

    /// <summary>
    /// Na edição: o material fica baixado em "Em produção", "Pronto" e "Entregue"
    /// (e continua baixado se um pedido que já tinha sido produzido for cancelado). Pedido antigo nunca fica baixado.
    /// </summary>
    public static bool DeveFicarBaixado(Pedido dados, bool estavaBaixado) =>
        !dados.Historico && (dados.UsaMateriais || (dados.Status == StatusPedido.Cancelado && estavaBaixado));

    // ==========================================================
    // Salvar, editar, avançar e excluir
    // ==========================================================

    /// <summary>Grava um pedido novo (já validado), com o pagamento recebido na hora e a baixa no estoque, se for o caso.</summary>
    public async Task SalvarNovoAsync(Pedido pedido, decimal? pagamentoValor, FormaPagamento pagamentoForma)
    {
        if (pagamentoValor > 0)
            pedido.Pagamentos.Add(new Pagamento { Data = pedido.DataPedido, Valor = pagamentoValor.Value, Forma = pagamentoForma, Observacao = "Recebido ao fazer o pedido" });

        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync(); // salva primeiro para ter o número do pedido no histórico do estoque

        if (pedido.MexeNoEstoque && pedido.Materiais.Count > 0)
        {
            await estoque.BaixarAsync(pedido.Materiais, pedido.Id);
            pedido.EstoqueBaixado = true;
            await db.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Aplica a edição (já validada) no pedido salvo: copia os campos, troca itens e materiais
    /// e acerta o estoque (devolve a lista antiga e baixa a nova, quando for o caso).
    /// Devolve o complemento da mensagem sobre o estoque (ex.: " Materiais baixados do estoque.").
    /// </summary>
    public async Task<string> AtualizarAsync(Pedido pedido, Pedido dados, Cliente cliente)
    {
        var estavaBaixado = pedido.EstoqueBaixado;
        var materiaisAntigos = pedido.Materiais.Select(m => new PedidoMaterial { MaterialId = m.MaterialId, Quantidade = m.Quantidade }).ToList();
        var deveFicarBaixado = DeveFicarBaixado(dados, estavaBaixado);

        pedido.ClienteId = dados.ClienteId;
        pedido.Cliente = cliente;
        pedido.DataPedido = dados.DataPedido;
        pedido.DataEntrega = dados.DataEntrega;
        pedido.FormaEntrega = dados.FormaEntrega;
        pedido.EnderecoEntrega = dados.EnderecoEntrega;
        pedido.ValorFrete = dados.ValorFrete;
        pedido.TaxaUrgencia = dados.TaxaUrgencia;
        pedido.CondicaoPagamento = dados.CondicaoPagamento;
        pedido.Status = dados.Status;
        pedido.Observacoes = dados.Observacoes;
        pedido.Historico = dados.Historico;

        // Troca a lista de itens pela que veio do formulário
        db.ItensPedido.RemoveRange(pedido.Itens);
        pedido.Itens = dados.Itens;

        // Estoque: devolve o que tinha sido baixado e baixa de novo pela lista nova (se for o caso)
        if (estavaBaixado)
            await estoque.DevolverAsync(materiaisAntigos, pedido.Id);
        db.PedidoMateriais.RemoveRange(pedido.Materiais);
        pedido.Materiais = dados.Materiais;
        if (deveFicarBaixado)
            await estoque.BaixarAsync(pedido.Materiais, pedido.Id);
        pedido.EstoqueBaixado = deveFicarBaixado && pedido.Materiais.Count > 0;

        await db.SaveChangesAsync();

        return !estavaBaixado && pedido.EstoqueBaixado ? " Materiais baixados do estoque." :
               estavaBaixado && !pedido.EstoqueBaixado ? " Materiais devolvidos ao estoque." :
               estavaBaixado ? " Estoque ajustado à nova lista de materiais." : "";
    }

    /// <summary>
    /// Passa o pedido para a próxima etapa (Orçamento → Arte → Em produção → Pronto → Entregue).
    /// Regras: só sai do Orçamento com o pagamento (ou a entrada) recebido; ao entrar "Em produção",
    /// confere o estoque e dá baixa nos materiais (pedido antigo não mexe no estoque).
    /// </summary>
    public async Task<ResultadoEtapa> AvancarEtapaAsync(Pedido pedido)
    {
        var proximo = pedido.Status.Proximo();
        if (proximo is null) return new ResultadoEtapa(false);

        if (pedido.Status == StatusPedido.Orcamento && !pedido.PodeIniciarProducao && !pedido.Historico)
            return new ResultadoEtapa(false, pedido.CondicaoPagamento == CondicaoPagamento.Metade
                ? $"Pedido #{pedido.Id}: falta receber a entrada de 50% ({Real(pedido.FaltaParaProduzir)}) para começar a arte."
                : $"Pedido #{pedido.Id}: o pagamento é antecipado. Falta receber {Real(pedido.FaltaParaProduzir)} para começar a arte.");

        var baixou = false;
        if (proximo == StatusPedido.EmProducao && !pedido.EstoqueBaixado && !pedido.Historico && pedido.Materiais.Count > 0)
        {
            var faltas = await estoque.VerificarFaltasAsync(pedido.Materiais);
            if (faltas.Count > 0)
                return new ResultadoEtapa(false,
                    $"Pedido #{pedido.Id}: não dá para começar a produção, falta material no estoque — {string.Join("; ", faltas)}. " +
                    "Dê entrada no Estoque ou ajuste a lista de materiais do pedido.");

            await estoque.BaixarAsync(pedido.Materiais, pedido.Id);
            pedido.EstoqueBaixado = true;
            baixou = true;
        }

        pedido.Status = proximo.Value;
        await db.SaveChangesAsync();
        return new ResultadoEtapa(true, BaixouEstoque: baixou);
    }

    /// <summary>
    /// Exclui o pedido (ex.: cadastrado por engano): devolve ao estoque o que tinha sido baixado,
    /// tira o número do histórico do estoque e libera a numeração. Devolve true se algum material voltou ao estoque.
    /// (As fotos no disco são apagadas pela tela, que sabe onde fica a pasta.)
    /// </summary>
    public async Task<bool> ExcluirAsync(Pedido pedido)
    {
        var id = pedido.Id;
        var devolveu = pedido.EstoqueBaixado && pedido.Materiais.Count > 0;
        if (devolveu)
            await estoque.DevolverAsync(pedido.Materiais, id);

        db.Pedidos.Remove(pedido); // itens, pagamentos, materiais e fotos são excluídos junto (cascata)
        await db.SaveChangesAsync();

        await estoque.DesvincularPedidoAsync(id);

        // Libera a numeração: o SQLite guarda o último número usado na tabela "sqlite_sequence"
        // e continuaria do 191 mesmo com o 190 excluído. Aqui ele volta para o maior número que ainda existe.
        // (Só reaproveita quando o excluído era o último; um número do meio fica vago para não trocar o nº de pedidos já enviados.)
        await db.Database.ExecuteSqlRawAsync(
            """UPDATE sqlite_sequence SET seq = (SELECT IFNULL(MAX("Id"), 0) FROM "Pedidos") WHERE name = 'Pedidos';""");

        return devolveu;
    }
}
