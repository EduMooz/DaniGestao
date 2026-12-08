using System.Globalization;
using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Models.ViewModels;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>Agenda: calendário do mês com os pedidos (pela data de entrega) e os aniversários das clientes.</summary>
public class AgendaController(PapelariaContext db, ConfiguracoesServico configuracoes) : BaseController
{
    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");

    // GET /Agenda?ano=2026&mes=11&entregues=true&aniversarios=true
    public async Task<IActionResult> Index(int? ano, int? mes, bool entregues = true, bool aniversarios = true)
    {
        var hoje = DateTime.Today;
        var primeiroDia = new DateTime(ano ?? hoje.Year, Math.Clamp(mes ?? hoje.Month, 1, 12), 1);
        var ultimoDia = primeiroDia.AddMonths(1).AddDays(-1);

        // O calendário começa no domingo da primeira semana e termina no sábado da última
        var inicioGrade = primeiroDia.AddDays(-(int)primeiroDia.DayOfWeek);
        var fimGrade = ultimoDia.AddDays(6 - (int)ultimoDia.DayOfWeek);

        var consulta = db.Pedidos
            .Include(p => p.Cliente)
            .Include(p => p.Itens)
            .Where(p => p.DataEntrega >= inicioGrade && p.DataEntrega < fimGrade.AddDays(1)
                        && p.Status != StatusPedido.Cancelado);
        if (!entregues)
            consulta = consulta.Where(p => p.Status != StatusPedido.Entregue);

        var pedidos = await consulta.OrderBy(p => p.DataEntrega).ThenBy(p => p.Id).ToListAsync();

        var vm = new AgendaViewModel
        {
            Ano = primeiroDia.Year,
            Mes = primeiroDia.Month,
            NomeMes = Maiuscula(primeiroDia.ToString("MMMM 'de' yyyy", PtBR)),
            MostrarEntregues = entregues,
            MostrarAniversarios = aniversarios,
            PedidosPorDia = pedidos.GroupBy(p => p.DataEntrega.Date).ToDictionary(g => g.Key, g => g.ToList()),
            TotalNoMes = pedidos.Count(p => p.DataEntrega.Date >= primeiroDia && p.DataEntrega.Date <= ultimoDia)
        };
        for (var d = inicioGrade; d <= fimGrade; d = d.AddDays(1))
            vm.Dias.Add(d);

        // Aniversários: a grade pode pegar dois anos (dezembro/janeiro), por isso olha o ano do começo e o do fim
        if (aniversarios)
        {
            var clientes = await db.Clientes.Where(c => c.Aniversario != null).OrderBy(c => c.Nome).ToListAsync();
            var anos = new[] { inicioGrade.Year, fimGrade.Year }.Distinct();
            var naGrade = clientes
                .SelectMany(c => anos.Select(a => (Cliente: c, Data: Aniversarios.NoAno(c.Aniversario!.Value, a))))
                .Where(x => x.Data >= inicioGrade && x.Data <= fimGrade)
                .ToList();

            vm.AniversariosPorDia = naGrade
                .GroupBy(x => x.Data)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Cliente).ToList());
            vm.AniversariosDoMes = naGrade
                .Where(x => x.Data.Month == primeiroDia.Month && x.Data.Year == primeiroDia.Year)
                .OrderBy(x => x.Data).ThenBy(x => x.Cliente.Nome)
                .Select(x => new Aniversariante(x.Cliente, x.Data))
                .ToList();
        }

        // Lista lateral: em aberto com entrega nos próximos dias (quantos: tela Configurações, padrão 7; inclui atrasados)
        var diasProximos = configuracoes.Atual.DiasProximasEntregas;
        ViewBag.DiasProximos = diasProximos;
        vm.ProximosDias = await db.Pedidos
            .Include(p => p.Cliente)
            .Include(p => p.Itens)
            .Where(p => p.Status != StatusPedido.Entregue && p.Status != StatusPedido.Cancelado
                        && p.DataEntrega < hoje.AddDays(diasProximos + 1))
            .OrderBy(p => p.DataEntrega)
            .ToListAsync();

        return View(vm);
    }

    private static string Maiuscula(string texto) =>
        string.IsNullOrEmpty(texto) ? texto : char.ToUpper(texto[0], PtBR) + texto[1..];
}
