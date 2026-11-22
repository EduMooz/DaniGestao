using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Models.ViewModels;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>
/// Precificação: salário desejado, horas de trabalho, custos fixos e percentuais (lucro e cartão).
/// É a aba "Custos Fixos" da planilha da Dani. Os valores por minuto entram no preço de cada produto do catálogo.
/// </summary>
public class PrecificacaoController(PapelariaContext db) : BaseController
{
    public async Task<IActionResult> Index()
    {
        var cfg = await PrecificacaoDados.ConfiguracaoAsync(db);
        var custos = await db.CustosFixos.OrderBy(c => c.Id).ToListAsync();
        var parametros = ParametrosPreco.De(cfg, custos.Sum(c => c.Valor));

        // Produtos com preço aplicado abaixo do sugerido (com os valores de hoje)
        var produtos = await db.Produtos.Where(p => p.Ativo)
            .Include(p => p.Materiais).ThenInclude(pm => pm.Material)
            .AsSplitQuery()
            .ToListAsync();
        var abaixo = produtos.Count(p => p.PrecoPadrao < Math.Round(PrecificacaoDados.Calcular(parametros, p).PrecoSugerido, 2));

        return View(new PrecificacaoViewModel
        {
            Configuracao = cfg,
            CustosFixos = custos,
            Parametros = parametros,
            ProdutosAbaixoDoSugerido = abaixo
        });
    }

    [HttpPost]
    public async Task<IActionResult> SalvarConfiguracao(
        [Bind("SalarioDesejado,DiasPorMes,HorasPorDia,PercentualLucroPadrao,PercentualCartao,ValorTaxaUrgencia")] ConfiguracaoPrecificacao dados)
    {
        if (!ModelState.IsValid)
        {
            Erro("Confira os valores: " + string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Index));
        }

        var cfg = await PrecificacaoDados.ConfiguracaoAsync(db);
        cfg.SalarioDesejado = dados.SalarioDesejado;
        cfg.DiasPorMes = dados.DiasPorMes;
        cfg.HorasPorDia = dados.HorasPorDia;
        cfg.PercentualLucroPadrao = dados.PercentualLucroPadrao;
        cfg.PercentualCartao = dados.PercentualCartao;
        cfg.ValorTaxaUrgencia = dados.ValorTaxaUrgencia;
        await db.SaveChangesAsync();

        Sucesso("Configuração salva. Os preços sugeridos do catálogo já usam os valores novos.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> AdicionarCusto([Bind("Descricao,Valor,Observacao")] CustoFixo custo)
    {
        if (!ModelState.IsValid)
        {
            Erro("Confira o custo: " + string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Index));
        }

        custo.Descricao = custo.Descricao.Trim();
        custo.Observacao = string.IsNullOrWhiteSpace(custo.Observacao) ? null : custo.Observacao.Trim();
        db.CustosFixos.Add(custo);
        await db.SaveChangesAsync();
        Sucesso($"Custo \"{custo.Descricao}\" adicionado.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> EditarCusto(int id, [Bind("Descricao,Valor,Observacao")] CustoFixo dados)
    {
        var custo = await db.CustosFixos.FindAsync(id);
        if (custo is null) return NotFound();

        if (!ModelState.IsValid)
        {
            Erro("Confira o custo: " + string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Index));
        }

        custo.Descricao = dados.Descricao.Trim();
        custo.Valor = dados.Valor;
        custo.Observacao = string.IsNullOrWhiteSpace(dados.Observacao) ? null : dados.Observacao.Trim();
        await db.SaveChangesAsync();
        Sucesso($"Custo \"{custo.Descricao}\" atualizado.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ExcluirCusto(int id)
    {
        var custo = await db.CustosFixos.FindAsync(id);
        if (custo is null) return NotFound();

        db.CustosFixos.Remove(custo);
        await db.SaveChangesAsync();
        Sucesso($"Custo \"{custo.Descricao}\" removido.");
        return RedirectToAction(nameof(Index));
    }
}
