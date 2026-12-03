using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>
/// Catálogo: produtos com a ficha de custo (tempo + materiais), o preço sugerido e o preço aplicado,
/// e os adicionais (incrementos) que a Dani usa nos pedidos.
/// </summary>
public class CatalogoController(PapelariaContext db) : BaseController
{
    private const string CamposProduto = "Nome,Categoria,PrecoPadrao,Descricao,Ativo,TempoProducaoMinutos,PecasPorLote,PercentualLucro,Materiais";
    private const string CamposAdicional = "Nome,Valor,Ativo";

    // GET /Catalogo?busca=planner
    public async Task<IActionResult> Index(string? busca)
    {
        var produtos = db.Produtos.Include(p => p.Materiais).ThenInclude(pm => pm.Material).AsSplitQuery().AsQueryable();
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            produtos = produtos.Where(p => p.Nome.ToLower().Contains(termo) || (p.Categoria != null && p.Categoria.ToLower().Contains(termo)));
        }

        var lista = await produtos.OrderByDescending(p => p.Ativo).ThenBy(p => p.Categoria).ThenBy(p => p.Nome).ToListAsync();
        var parametros = await PrecificacaoDados.ParametrosAsync(db);

        ViewBag.Busca = busca;
        ViewBag.Adicionais = await db.Adicionais.OrderByDescending(a => a.Ativo).ThenBy(a => a.Nome).ToListAsync();
        ViewBag.Calculos = lista.ToDictionary(p => p.Id, p => PrecificacaoDados.Calcular(parametros, p));
        ViewBag.PercentualCartao = parametros.PercentualCartao;
        return View(lista);
    }

    // ==========================================================
    // Produtos
    // ==========================================================

    [HttpGet]
    public async Task<IActionResult> NovoProduto()
    {
        var cfg = await PrecificacaoDados.ConfiguracaoAsync(db);
        await CarregarFormulario();
        return View("ProdutoForm", new Produto { PercentualLucro = cfg.PercentualLucroPadrao });
    }

    [HttpPost]
    public async Task<IActionResult> NovoProduto([Bind(CamposProduto)] Produto produto)
    {
        await ValidarNomeProduto(produto, 0);
        await PrepararFicha(produto);
        if (!ModelState.IsValid)
        {
            await CarregarFormulario();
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
        var produto = await db.Produtos.Include(p => p.Materiais).FirstOrDefaultAsync(p => p.Id == id);
        if (produto is null) return NotFound();

        await CarregarFormulario();
        return View("ProdutoForm", produto);
    }

    [HttpPost]
    public async Task<IActionResult> EditarProduto(int id, [Bind(CamposProduto)] Produto dados)
    {
        var produto = await db.Produtos.Include(p => p.Materiais).FirstOrDefaultAsync(p => p.Id == id);
        if (produto is null) return NotFound();

        await ValidarNomeProduto(dados, id);
        await PrepararFicha(dados);
        if (!ModelState.IsValid)
        {
            dados.Id = id;
            await CarregarFormulario();
            return View("ProdutoForm", dados);
        }

        produto.Nome = dados.Nome;
        produto.Categoria = dados.Categoria;
        produto.PrecoPadrao = dados.PrecoPadrao;
        produto.Descricao = dados.Descricao;
        produto.Ativo = dados.Ativo;
        produto.TempoProducaoMinutos = dados.TempoProducaoMinutos;
        produto.PecasPorLote = dados.PecasPorLote;
        produto.PercentualLucro = dados.PercentualLucro;
        db.ProdutoMateriais.RemoveRange(produto.Materiais);
        produto.Materiais = dados.Materiais;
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

    /// <summary>Ficha de custo: ignora linhas sem material, junta material repetido e confere se existe.</summary>
    private async Task PrepararFicha(Produto produto)
    {
        foreach (var chave in ModelState.Keys.Where(k => k.StartsWith("Materiais[")).ToList())
        {
            var fim = chave.IndexOf(']');
            if (fim > 10 && int.TryParse(chave[10..fim], out var indice)
                && indice < produto.Materiais.Count && produto.Materiais[indice].MaterialId == 0)
                ModelState.Remove(chave);
        }
        foreach (var (chave, entrada) in ModelState.Where(e => e.Key.StartsWith("Materiais[") && e.Value!.Errors.Count > 0).ToList())
        {
            var fim = chave.IndexOf(']');
            var numero = int.TryParse(chave[10..fim], out var i) ? i + 1 : 0;
            foreach (var erro in entrada!.Errors)
                ModelState.AddModelError(string.Empty, $"Material {numero} da ficha: {erro.ErrorMessage}");
        }

        produto.Materiais = produto.Materiais
            .Where(m => m.MaterialId > 0)
            .GroupBy(m => m.MaterialId)
            .Select(g => new ProdutoMaterial { MaterialId = g.Key, Quantidade = Math.Round(g.Sum(m => m.Quantidade), 4) })
            .ToList();

        var ids = produto.Materiais.Select(m => m.MaterialId).ToList();
        var existentes = await db.Materiais.CountAsync(m => ids.Contains(m.Id));
        if (existentes != ids.Count)
            ModelState.AddModelError(string.Empty, "Algum material da ficha não existe mais no estoque.");
    }

    /// <summary>Dados do formulário de produto: categorias, materiais (com custo) e valores por minuto.</summary>
    private async Task CarregarFormulario()
    {
        await CarregarCategorias();
        ViewBag.Materiais = await db.Materiais.OrderBy(m => m.Categoria).ThenBy(m => m.Nome).ToListAsync();
        ViewBag.Parametros = await PrecificacaoDados.ParametrosAsync(db);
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
