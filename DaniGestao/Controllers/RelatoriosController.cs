using System.Globalization;
using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Models.ViewModels;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>Relatório do mês: vendas, recebimentos, materiais e rankings.</summary>
public class RelatoriosController(PapelariaContext db) : BaseController
{
    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");

    // GET /Relatorios?ano=2026&mes=11
    public async Task<IActionResult> Index(int? ano, int? mes)
    {
        var hoje = DateTime.Today;
        var inicio = new DateTime(ano ?? hoje.Year, Math.Clamp(mes ?? hoje.Month, 1, 12), 1);
        var fim = inicio.AddMonths(1);
        var inicioSerie = inicio.AddMonths(-5); // gráfico: este mês + 5 anteriores

        // Valores em dinheiro são somados em memória (o SQLite não soma decimal no banco)
        var pedidos = await db.Pedidos
            .Include(p => p.Cliente)
            .Include(p => p.Itens)
            .Include(p => p.Pagamentos)
            .Include(p => p.Materiais).ThenInclude(pm => pm.Material) // para o custo dos pedidos antigos
            .Where(p => p.DataPedido >= inicioSerie && p.DataPedido < fim)
            .AsSplitQuery()
            .ToListAsync();

        var pagamentos = await db.Pagamentos
            .Where(pg => pg.Data >= inicioSerie && pg.Data < fim)
            .ToListAsync();

        var movimentacoes = await db.MovimentacoesEstoque
            .Include(m => m.Material)
            .Where(m => m.Data >= inicio && m.Data < fim)
            .ToListAsync();

        static bool Confirmado(Pedido p) => p.Status is not (StatusPedido.Orcamento or StatusPedido.Cancelado);

        var doMes = pedidos.Where(p => p.DataPedido >= inicio && p.DataPedido < fim).ToList();
        var confirmados = doMes.Where(Confirmado).ToList();
        var pagamentosMes = pagamentos.Where(pg => pg.Data >= inicio && pg.Data < fim).ToList();

        // Pedidos antigos (só para histórico) não mexem no estoque, então não têm baixa no histórico.
        // O custo dos materiais deles vem da lista de materiais do pedido × custo atual do material.
        var usoPedidosAntigos = confirmados
            .Where(p => p.Historico)
            .SelectMany(p => p.Materiais)
            .Where(pm => pm.Material is not null)
            .Select(pm => (Material: pm.Material!, Qtd: pm.Quantidade, Valor: (decimal)pm.Quantidade * pm.Material!.CustoUnitario))
            .ToList();

        // Pedidos antigos importados da planilha não têm lista de materiais, mas trazem o custo anotado
        // pela Dani (material, frete e taxas). Esse valor entra no custo do mês.
        var custoInformadoAntigos = confirmados
            .Where(p => p.Historico && p.Materiais.Count == 0 && p.CustoInformado is not null)
            .Sum(p => p.CustoInformado!.Value);

        // Material usado no mês = baixas de pedido + saídas manuais − devoluções + pedidos antigos
        var usos = movimentacoes
            .Where(m => m.Material is not null &&
                        m.Tipo is TipoMovimentacao.BaixaPedido or TipoMovimentacao.Saida or TipoMovimentacao.DevolucaoPedido)
            .Select(m => (Material: m.Material!, Qtd: -m.Quantidade, Valor: -(decimal)m.Quantidade * m.ValorUnitario))
            .Concat(usoPedidosAntigos)
            .ToList();

        var vm = new RelatorioMensalViewModel
        {
            Ano = inicio.Year,
            Mes = inicio.Month,
            NomeMes = Maiuscula(inicio.ToString("MMMM 'de' yyyy", PtBR)),
            MesAtual = inicio.Year == hoje.Year && inicio.Month == hoje.Month,

            Vendido = confirmados.Sum(p => p.ValorTotal),
            FretesCobrados = confirmados.Sum(p => p.ValorFrete),
            QuantidadePedidos = confirmados.Count,
            PedidosEntregues = doMes.Count(p => p.Status == StatusPedido.Entregue),
            PedidosCancelados = doMes.Count(p => p.Status == StatusPedido.Cancelado),
            OrcamentosAbertos = doMes.Count(p => p.Status == StatusPedido.Orcamento),
            NovosClientes = await db.Clientes.CountAsync(c => c.CadastradoEm >= inicio && c.CadastradoEm < fim),

            Recebido = pagamentosMes.Sum(pg => pg.Valor),
            RecebidoPorForma = pagamentosMes
                .GroupBy(pg => pg.Forma)
                .OrderByDescending(g => g.Sum(pg => pg.Valor))
                .ToDictionary(g => g.Key, g => g.Sum(pg => pg.Valor)),

            // Custo dos materiais usados = baixas de pedidos − devoluções (valor do material na época)
            //                               + materiais dos pedidos antigos (pela lista do pedido)
            CustoMateriaisUsados =
                movimentacoes.Where(m => m.Tipo == TipoMovimentacao.BaixaPedido).Sum(m => m.Valor) -
                movimentacoes.Where(m => m.Tipo == TipoMovimentacao.DevolucaoPedido).Sum(m => m.Valor) +
                Math.Round(usoPedidosAntigos.Sum(u => u.Valor), 2) +
                custoInformadoAntigos,
            CustoInformadoPlanilha = custoInformadoAntigos,
            // Compras = entradas + quantidade inicial de materiais cadastrados + compras "só gasto" (antigas), pela data da compra
            ComprasMateriais = movimentacoes
                .Where(m => m.Tipo is TipoMovimentacao.Entrada or TipoMovimentacao.Cadastro or TipoMovimentacao.CompraSemEstoque)
                .Sum(m => m.Valor),

            TopProdutos = confirmados
                .SelectMany(p => p.Itens)
                .GroupBy(i => i.Produto.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => new LinhaRanking
                {
                    Nome = g.First().Produto.Trim(),
                    Detalhe = $"{g.Sum(i => i.Quantidade)} un.",
                    Valor = g.Sum(i => i.Subtotal)
                })
                .OrderByDescending(l => l.Valor).Take(5).ToList(),

            TopClientes = confirmados
                .Where(p => p.Cliente is not null)
                .GroupBy(p => p.ClienteId)
                .Select(g => new LinhaRanking
                {
                    Nome = g.First().Cliente!.Nome,
                    Detalhe = g.Count() == 1 ? "1 pedido" : $"{g.Count()} pedidos",
                    Valor = g.Sum(p => p.ValorTotal)
                })
                .OrderByDescending(l => l.Valor).Take(5).ToList(),

            MateriaisMaisUsados = usos
                .GroupBy(u => u.Material.Id)
                .Select(g =>
                {
                    var material = g.First().Material;
                    var qtd = g.Sum(u => u.Qtd);
                    var valor = Math.Round(g.Sum(u => u.Valor), 2);
                    return new LinhaRanking { Nome = material.Nome, Detalhe = material.TipoMedida.Formatar(qtd), Valor = valor };
                })
                .Where(l => l.Valor > 0)
                .OrderByDescending(l => l.Valor).Take(5).ToList()
        };
        vm.TicketMedio = vm.QuantidadePedidos > 0 ? Math.Round(vm.Vendido / vm.QuantidadePedidos, 2) : 0;

        // Quanto falta receber hoje (todos os pedidos confirmados, de qualquer mês)
        var emAberto = await db.Pedidos
            .Include(p => p.Itens).Include(p => p.Pagamentos)
            .Where(p => p.Status != StatusPedido.Orcamento && p.Status != StatusPedido.Cancelado)
            .AsSplitQuery()
            .ToListAsync();
        vm.AReceberHoje = emAberto.Sum(p => p.ValorRestante);

        // Horas de produção: pedidos com entrega no mês (confirmados), previsto pela ficha × real anotado
        var parametros = await PrecificacaoDados.ParametrosAsync(db);
        var entregasDoMes = await db.Pedidos
            .Include(p => p.Cliente).Include(p => p.Itens)
            .Where(p => p.DataEntrega >= inicio && p.DataEntrega < fim
                        && p.Status != StatusPedido.Orcamento && p.Status != StatusPedido.Cancelado)
            .AsSplitQuery()
            .ToListAsync();
        vm.CapacidadeMinutos = parametros.MinutosMes;
        vm.PrevistoMinutos = entregasDoMes.Sum(p => p.TempoPrevistoMinutos);
        vm.PedidosComTempo = entregasDoMes
            .Where(p => p.TempoRealMinutos.HasValue)
            .OrderBy(p => p.DataEntrega)
            .Select(p => new LinhaTempo
            {
                PedidoId = p.Id,
                Cliente = p.Cliente?.Nome ?? "",
                Previsto = p.TempoPrevistoMinutos,
                Real = p.TempoRealMinutos!.Value
            })
            .ToList();

        // Série dos últimos 6 meses (gráfico)
        for (var m = inicioSerie; m < fim; m = m.AddMonths(1))
        {
            var proximo = m.AddMonths(1);
            vm.SerieMeses.Add(Maiuscula(m.ToString("MMM/yy", PtBR).Replace(".", "")));
            vm.SerieVendido.Add(pedidos.Where(p => p.DataPedido >= m && p.DataPedido < proximo && Confirmado(p)).Sum(p => p.ValorTotal));
            vm.SerieRecebido.Add(pagamentos.Where(pg => pg.Data >= m && pg.Data < proximo).Sum(pg => pg.Valor));
        }

        return View(vm);
    }

    /// <summary>"novembro de 2026" → "Novembro de 2026"</summary>
    private static string Maiuscula(string texto) =>
        string.IsNullOrEmpty(texto) ? texto : char.ToUpper(texto[0], PtBR) + texto[1..];
}
