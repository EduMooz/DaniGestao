using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>
/// Tela "Registro de alterações": tudo o que foi criado, alterado ou excluído no sistema (quem, quando, o quê).
/// As linhas são gravadas sozinhas pelo PapelariaContext; esta tela só consulta. Não há como editar nem apagar
/// uma linha por aqui — é isso que faz o registro valer como prova do que aconteceu.
/// </summary>
public class AlteracoesController(PapelariaContext db) : BaseController
{
    private const int PorPagina = 50;

    // GET /Alteracoes?de=2026-12-01&ate=2026-12-07&entidade=Pedido&acao=Alterou&busca=190&pagina=2
    public async Task<IActionResult> Index(DateTime? de, DateTime? ate, string? entidade, AcaoRegistro? acao, string? busca, int pagina = 1)
    {
        var consulta = db.RegistrosAlteracao.AsNoTracking().AsQueryable();

        if (de is { } inicio)
            consulta = consulta.Where(r => r.Data >= inicio.Date);
        if (ate is { } fim)
            consulta = consulta.Where(r => r.Data < fim.Date.AddDays(1)); // inclui o dia inteiro
        if (!string.IsNullOrWhiteSpace(entidade))
            consulta = consulta.Where(r => r.Entidade == entidade);
        if (acao is { } a)
            consulta = consulta.Where(r => r.Acao == a);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            consulta = consulta.Where(r =>
                r.Descricao.ToLower().Contains(termo) ||
                (r.Detalhe != null && r.Detalhe.ToLower().Contains(termo)) ||
                r.Usuario.ToLower().Contains(termo));
        }

        var total = await consulta.CountAsync();
        var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)PorPagina));
        pagina = Math.Clamp(pagina, 1, paginas);

        var registros = await consulta
            .OrderByDescending(r => r.Data).ThenByDescending(r => r.Id)
            .Skip((pagina - 1) * PorPagina)
            .Take(PorPagina)
            .ToListAsync();

        ViewBag.Entidades = await db.RegistrosAlteracao.Select(r => r.Entidade).Distinct().OrderBy(e => e).ToListAsync();
        ViewBag.De = de;
        ViewBag.Ate = ate;
        ViewBag.Entidade = entidade;
        ViewBag.Acao = acao;
        ViewBag.Busca = busca;
        ViewBag.Pagina = pagina;
        ViewBag.Paginas = paginas;
        ViewBag.Total = total;
        return View(registros);
    }
}
