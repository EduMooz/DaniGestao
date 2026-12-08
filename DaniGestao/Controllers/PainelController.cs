using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Models.ViewModels;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>Tela inicial: o resumo do dia (a "lousa digital").</summary>
public class PainelController(PapelariaContext db, BackupServico backup, ConfiguracoesServico configuracoes) : BaseController
{
    public async Task<IActionResult> Index()
    {
        var hoje = DateTime.Today;
        var inicioMes = new DateTime(hoje.Year, hoje.Month, 1);

        // Valores em dinheiro são calculados em memória (o SQLite não soma decimal no banco)
        var pedidos = await db.Pedidos
            .Include(p => p.Cliente)
            .Include(p => p.Itens)
            .Include(p => p.Pagamentos)
            .Where(p => p.Status != StatusPedido.Cancelado)
            .OrderBy(p => p.DataEntrega)
            .AsSplitQuery()
            .ToListAsync();

        var abertos = pedidos.Where(p => p.EmAberto).ToList();

        var vm = new PainelViewModel
        {
            NomeUsuario = User.Identity?.Name ?? "Dani",
            Atrasados = abertos.Where(p => p.Atrasado).ToList(),
            AguardandoPagamento = abertos
                .Where(p => p.Status == StatusPedido.Orcamento && !p.Atrasado)
                .ToList(),
            EmArte = abertos.Where(p => p.Status == StatusPedido.ElaboracaoArte && !p.Atrasado).ToList(),
            EmProducao = abertos.Where(p => p.Status == StatusPedido.EmProducao && !p.Atrasado).ToList(),
            Prontos = abertos.Where(p => p.Status == StatusPedido.Pronto && !p.Atrasado).ToList(),
            AReceber = pedidos.Where(p => p.ValorRestante > 0 && p.Status != StatusPedido.Orcamento).ToList(),
            MateriaisEmFalta = await db.Materiais
                .Where(m => m.ControlaEstoque && m.QuantidadeAtual <= m.QuantidadeMinima)
                .OrderBy(m => m.Nome)
                .ToListAsync(),
            TotalClientes = await db.Clientes.CountAsync(),
            VendidoMes = pedidos
                .Where(p => p.DataPedido >= inicioMes && p.Status != StatusPedido.Orcamento)
                .Sum(p => p.ValorTotal),
            RecebidoMes = pedidos.SelectMany(p => p.Pagamentos).Where(pg => pg.Data >= inicioMes).Sum(pg => pg.Valor),
            AvisoBackup = backup.Aviso()
        };
        vm.ValorAReceber = vm.AReceber.Sum(p => p.ValorRestante);

        // Aniversariantes: hoje e os próximos dias (quantos: tela Configurações, padrão 7) para mandar a mensagem
        var diasAniversarios = configuracoes.Atual.DiasAniversarios;
        var comAniversario = await db.Clientes.Where(c => c.Aniversario != null).ToListAsync();
        vm.Aniversariantes = comAniversario
            .Select(c => new Aniversariante(c, Aniversarios.Proximo(c.Aniversario!.Value, hoje)))
            .Where(a => a.Dias <= diasAniversarios)
            .OrderBy(a => a.Data).ThenBy(a => a.Cliente.Nome)
            .ToList();

        foreach (var status in EnumExtensions.Fluxo.Take(4))
            vm.QuantidadePorStatus[status] = abertos.Count(p => p.Status == status);

        return View(vm);
    }
}
