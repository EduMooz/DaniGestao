using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>Catálogo: produtos com preço padrão e adicionais (incrementos) que a Dani usa nos pedidos.</summary>
public class CatalogoController(PapelariaContext db) : BaseController
{
    private const string CamposProduto = "Nome,Categoria,PrecoPadrao,Descricao,Ativo";
    private const string CamposAdicional = "Nome,Valor,Ativo";

    // GET /Catalogo?busca=planner
    public async Task<IActionResult> Index(string? busca)
    {
        var produtos = db.Produtos.AsQueryable();
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            produtos = produtos.Where(p => p.Nome.ToLower().Contains(termo) || (p.Categoria != null && p.Categoria.ToLower().Contains(termo)));
        }

        ViewBag.Busca = busca;
        ViewBag.Adicionais = await db.Adicionais.OrderByDescending(a => a.Ativo).ThenBy(a => a.Nome).ToListAsync();
        return View(await produtos.OrderByDescending(p => p.Ativo).ThenBy(p => p.Categoria).ThenBy(p => p.Nome).ToListAsync());
    }

    // ==========================================================
    // Produtos
    // ==========================================================

    [HttpGet]
    public async Task<IActionResult> NovoProduto()
    {
        await CarregarCategorias();
        return View("ProdutoForm", new Produto());
    }

    [HttpPost]
    public async Task<IActionResult> NovoProduto([Bind(CamposProduto)] Produto produto)
    {
        await ValidarNomeProduto(produto, 0);
        if (!ModelState.IsValid)
        {
            await CarregarCategorias();
            return View("ProdutoForm", produto);
        }

        db.Produtos.Add(produto);
        await db.SaveChangesAsync();
        Sucesso($"Produto {produto.Nome} cadastrado no catálogo!");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> EditarProduto(int id)
    {
        var produto = await db.Produtos.FindAsync(id);
        if (produto is null) return NotFound();

        await CarregarCategorias();
        return View("ProdutoForm", produto);
    }

    [HttpPost]
    public async Task<IActionResult> EditarProduto(int id, [Bind(CamposProduto)] Produto dados)
    {
        var produto = await db.Produtos.FindAsync(id);
        if (produto is null) return NotFound();

        await ValidarNomeProduto(dados, id);
        if (!ModelState.IsValid)
        {
            dados.Id = id;
            await CarregarCategorias();
            return View("ProdutoForm", dados);
        }

        produto.Nome = dados.Nome;
        produto.Categoria = dados.Categoria;
        produto.PrecoPadrao = dados.PrecoPadrao;
        produto.Descricao = dados.Descricao;
        produto.Ativo = dados.Ativo;
        await db.SaveChangesAsync();

        Sucesso("Produto atualizado. Os pedidos já feitos continuam com o preço da época.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ExcluirProduto(int id)
    {
        var produto = await db.Produtos.FindAsync(id);
        if (produto is null) return NotFound();

        db.Produtos.Remove(produto);
        await db.SaveChangesAsync();
        Sucesso($"Produto {produto.Nome} excluído do catálogo. Os pedidos já feitos não mudam.");
        return RedirectToAction(nameof(Index));
    }

    // ==========================================================
    // Adicionais
    // ==========================================================

    [HttpGet]
    public IActionResult NovoAdicional() => View("AdicionalForm", new AdicionalCatalogo());

    [HttpPost]
    public async Task<IActionResult> NovoAdicional([Bind(CamposAdicional)] AdicionalCatalogo adicional)
    {
        if (!ModelState.IsValid) return View("AdicionalForm", adicional);

        db.Adicionais.Add(adicional);
        await db.SaveChangesAsync();
        Sucesso($"Adicional {adicional.Nome} cadastrado!");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> EditarAdicional(int id)
    {
        var adicional = await db.Adicionais.FindAsync(id);
        return adicional is null ? NotFound() : View("AdicionalForm", adicional);
    }

    [HttpPost]
    public async Task<IActionResult> EditarAdicional(int id, [Bind(CamposAdicional)] AdicionalCatalogo dados)
    {
        var adicional = await db.Adicionais.FindAsync(id);
        if (adicional is null) return NotFound();

        if (!ModelState.IsValid)
        {
            dados.Id = id;
            return View("AdicionalForm", dados);
        }

        adicional.Nome = dados.Nome;
        adicional.Valor = dados.Valor;
        adicional.Ativo = dados.Ativo;
        await db.SaveChangesAsync();

        Sucesso("Adicional atualizado.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ExcluirAdicional(int id)
    {
        var adicional = await db.Adicionais.FindAsync(id);
        if (adicional is null) return NotFound();

        db.Adicionais.Remove(adicional);
        await db.SaveChangesAsync();
        Sucesso($"Adicional {adicional.Nome} excluído. Os pedidos já feitos não mudam.");
        return RedirectToAction(nameof(Index));
    }

    // ---------- auxiliares ----------

    private async Task ValidarNomeProduto(Produto produto, int idAtual)
    {
        if (string.IsNullOrWhiteSpace(produto.Nome)) return;
        var nome = produto.Nome.Trim().ToLower();
        if (await db.Produtos.AnyAsync(p => p.Id != idAtual && p.Nome.ToLower() == nome))
            ModelState.AddModelError(nameof(Produto.Nome), "Já existe um produto com esse nome no catálogo.");
    }

    private async Task CarregarCategorias()
    {
        ViewBag.Categorias = await db.Produtos
            .Where(p => p.Categoria != null && p.Categoria != "")
            .Select(p => p.Categoria!)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync();
    }
}
