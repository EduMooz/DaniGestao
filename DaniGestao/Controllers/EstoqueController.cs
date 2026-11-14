using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>Controle de estoque dos materiais de produção.</summary>
public class EstoqueController(PapelariaContext db) : BaseController
{
    private const string CamposEditaveis = "Nome,Categoria,TipoMedida,QuantidadeAtual,QuantidadeMinima,ValorUnitario,ModoPreco,ValorTotalInformado,Observacoes";

    // GET /Estoque?busca=papel&emFalta=true&categoria=Fitas
    public async Task<IActionResult> Index(string? busca, bool emFalta = false, string? categoria = null)
    {
        var consulta = db.Materiais.AsQueryable();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            consulta = consulta.Where(m => m.Nome.ToLower().Contains(termo));
        }
        if (!string.IsNullOrWhiteSpace(categoria))
            consulta = consulta.Where(m => m.Categoria == categoria);
        if (emFalta)
            consulta = consulta.Where(m => m.QuantidadeAtual <= m.QuantidadeMinima);

        ViewBag.Busca = busca;
        ViewBag.EmFalta = emFalta;
        ViewBag.Categoria = categoria;
        ViewBag.Categorias = await ListarCategorias();
        ViewBag.TotalEmFalta = await db.Materiais.CountAsync(m => m.QuantidadeAtual <= m.QuantidadeMinima);
        ViewBag.Esgotados = await db.Materiais.Where(m => m.QuantidadeAtual <= 0).OrderBy(m => m.Nome).Select(m => m.Nome).ToListAsync();

        return View(await consulta.OrderBy(m => m.Categoria).ThenBy(m => m.Nome).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Novo()
    {
        ViewBag.Categorias = await ListarCategorias();
        return View("Form", new Material());
    }

    [HttpPost]
    public async Task<IActionResult> Novo([Bind(CamposEditaveis)] Material material)
    {
        CalcularPreco(material);
        if (!ModelState.IsValid)
        {
            ViewBag.Categorias = await ListarCategorias();
            return View("Form", material);
        }

        material.AtualizadoEm = DateTime.Now;
        db.Materiais.Add(material);
        await db.SaveChangesAsync();

        Sucesso($"Material {material.Nome} cadastrado!");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var material = await db.Materiais.FindAsync(id);
        if (material is null) return NotFound();

        ViewBag.Categorias = await ListarCategorias();
        return View("Form", material);
    }

    [HttpPost]
    public async Task<IActionResult> Editar(int id, [Bind(CamposEditaveis)] Material dados)
    {
        var material = await db.Materiais.FindAsync(id);
        if (material is null) return NotFound();

        CalcularPreco(dados);
        if (!ModelState.IsValid)
        {
            dados.Id = id;
            ViewBag.Categorias = await ListarCategorias();
            return View("Form", dados);
        }

        material.Nome = dados.Nome;
        material.Categoria = dados.Categoria;
        material.TipoMedida = dados.TipoMedida;
        material.QuantidadeAtual = dados.QuantidadeAtual;
        material.QuantidadeMinima = dados.QuantidadeMinima;
        material.ValorUnitario = dados.ValorUnitario;
        material.Observacoes = dados.Observacoes;
        material.AtualizadoEm = DateTime.Now;
        await db.SaveChangesAsync();

        Sucesso("Material atualizado.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Entrada (+) ou saída (−) rápida de estoque.</summary>
    [HttpPost]
    public async Task<IActionResult> Ajustar(int id, double quantidade, string? returnUrl)
    {
        var material = await db.Materiais.FindAsync(id);
        if (material is null) return NotFound();

        if (quantidade != 0)
        {
            material.QuantidadeAtual = Math.Max(0, Math.Round(material.QuantidadeAtual + quantidade, 3));
            material.AtualizadoEm = DateTime.Now;
            await db.SaveChangesAsync();

            var acao = quantidade > 0 ? "Entrada" : "Saída";
            Sucesso($"{acao} de {material.TipoMedida.Formatar(Math.Abs(quantidade))} registrada: {material.Nome} agora tem {material.QuantidadeTexto}.");

            if (material.Esgotado)
                Erro($"{material.Nome} ESGOTOU (quantidade 0). Compre antes de usar em novos pedidos.");
            else if (material.EmFalta)
                Aviso($"{material.Nome} chegou na quantidade mínima ({material.MinimaTexto}). Hora de comprar.");
        }

        return VoltarPara(returnUrl, nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Excluir(int id)
    {
        var material = await db.Materiais.FindAsync(id);
        if (material is null) return NotFound();

        if (await db.PedidoMateriais.AnyAsync(pm => pm.MaterialId == id))
        {
            Erro($"{material.Nome} está na lista de materiais de algum pedido e não pode ser excluído.");
            return RedirectToAction(nameof(Editar), new { id });
        }

        db.Materiais.Remove(material);
        await db.SaveChangesAsync();
        Sucesso($"Material {material.Nome} excluído.");

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Preço: se a Dani informou o VALOR TOTAL, calcula o valor unitário (total ÷ quantidade).
    /// Se informou o VALOR UNITÁRIO, ele já está pronto (o total é calculado na tela).
    /// </summary>
    private void CalcularPreco(Material material)
    {
        if (material.ModoPreco != "total") return;

        if (material.ValorTotalInformado is null)
            ModelState.AddModelError(nameof(Material.ValorTotalInformado), "Informe o valor total.");
        else if (material.QuantidadeAtual <= 0)
            ModelState.AddModelError(nameof(Material.ValorTotalInformado), "Para calcular pelo valor total, a quantidade precisa ser maior que 0.");
        else
        {
            material.ValorUnitario = Math.Round(material.ValorTotalInformado.Value / (decimal)material.QuantidadeAtual, 4);
            ModelState.Remove(nameof(Material.ValorUnitario)); // o valor digitado na tela foi substituído pelo cálculo
        }
    }

    private async Task<List<string>> ListarCategorias()
    {
        var usadas = await db.Materiais
            .Where(m => m.Categoria != null && m.Categoria != "")
            .Select(m => m.Categoria!)
            .Distinct()
            .ToListAsync();

        // Sugestões iniciais + as que a Dani já usou
        string[] sugestoes = ["Papelão", "Papel", "Ilhós", "Elástico", "Wire-o", "Embalagens"];
        return sugestoes.Union(usadas).OrderBy(c => c).ToList();
    }
}
