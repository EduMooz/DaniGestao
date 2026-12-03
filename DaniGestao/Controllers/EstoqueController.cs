using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>Controle de estoque dos materiais de produção.</summary>
public class EstoqueController(PapelariaContext db) : BaseController
{
    private const string CamposEditaveis = "Nome,Categoria,TipoMedida,ControlaEstoque,QuantidadeAtual,QuantidadeMinima,ValorUnitario,ModoPreco,ValorTotalInformado,ValorFrete,Observacoes,DataCompra";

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
            consulta = consulta.Where(m => m.ControlaEstoque && m.QuantidadeAtual <= m.QuantidadeMinima);

        ViewBag.Busca = busca;
        ViewBag.EmFalta = emFalta;
        ViewBag.Categoria = categoria;
        ViewBag.Categorias = await ListarCategorias();
        ViewBag.TotalEmFalta = await db.Materiais.CountAsync(m => m.ControlaEstoque && m.QuantidadeAtual <= m.QuantidadeMinima);
        ViewBag.Esgotados = await db.Materiais.Where(m => m.ControlaEstoque && m.QuantidadeAtual <= 0).OrderBy(m => m.Nome).Select(m => m.Nome).ToListAsync();

        return View(await consulta.OrderBy(m => m.Categoria).ThenBy(m => m.Nome).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Novo()
    {
        ViewBag.Categorias = await ListarCategorias();
        // Igual à planilha: informa a quantidade comprada e o valor pago, e o sistema divide (sem arredondar)
        return View("Form", new Material { ModoPreco = "total" });
    }

    [HttpPost]
    public async Task<IActionResult> Novo([Bind(CamposEditaveis)] Material material)
    {
        CalcularPreco(material);
        if (material.DataCompra?.Date > DateTime.Today)
            ModelState.AddModelError(nameof(Material.DataCompra), "A data da compra não pode ser no futuro.");
        if (!ModelState.IsValid)
        {
            ViewBag.Categorias = await ListarCategorias();
            return View("Form", material);
        }

        material.FretePorUnidade = FretePorUnidade(material.ValorFrete, material.QuantidadeAtual);
        if (!material.ControlaEstoque) material.QuantidadeMinima = 0;
        material.AtualizadoEm = DateTime.Now;
        db.Materiais.Add(material);

        // Data da compra: hoje, ou a data informada (compra de um mês anterior). Ao meio-dia, para não cair no dia errado.
        var dataCompra = material.DataCompra?.Date is DateTime d && d < DateTime.Today ? d.AddHours(12) : (DateTime?)null;
        if (material.ControlaEstoque)
            HistoricoEstoque.Registrar(db, material, TipoMovimentacao.Cadastro, material.QuantidadeAtual,
                                       observacao: "Quantidade inicial", data: dataCompra);
        else
            // Item sem controle de estoque: registra só o gasto da compra (aparece em "Compras de material" no relatório)
            HistoricoEstoque.Registrar(db, material, TipoMovimentacao.CompraSemEstoque, material.QuantidadeAtual,
                                       observacao: "Compra no cadastro (item sem controle de estoque)", data: dataCompra);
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

        // Sem controle de estoque, a quantidade antes não contava como estoque
        var quantidadeAntes = material.ControlaEstoque ? material.QuantidadeAtual : 0;

        // Frete: só recalcula a parte por unidade quando o frete ou o preço mudou (nova compra).
        // Se só a quantidade foi corrigida, mantém o custo que já estava.
        if (dados.ValorFrete != material.ValorFrete || dados.ValorUnitario != material.ValorUnitario)
            material.FretePorUnidade = FretePorUnidade(dados.ValorFrete, dados.QuantidadeAtual);
        material.ValorFrete = dados.ValorFrete;

        material.Nome = dados.Nome;
        material.Categoria = dados.Categoria;
        material.TipoMedida = dados.TipoMedida;
        material.ControlaEstoque = dados.ControlaEstoque;
        material.QuantidadeAtual = dados.QuantidadeAtual;
        material.QuantidadeMinima = dados.ControlaEstoque ? dados.QuantidadeMinima : 0;
        material.ValorUnitario = dados.ValorUnitario;
        material.Observacoes = dados.Observacoes;
        material.AtualizadoEm = DateTime.Now;
        if (material.ControlaEstoque)
            HistoricoEstoque.Registrar(db, material, TipoMovimentacao.Ajuste, material.QuantidadeAtual - quantidadeAntes,
                                       observacao: quantidadeAntes == 0 && material.QuantidadeAtual > 0 ? "Quantidade informada no cadastro" : "Quantidade corrigida no cadastro");
        await db.SaveChangesAsync();

        Sucesso("Material atualizado.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Entrada (+) ou saída (−) rápida de estoque.</summary>
    // ==========================================================
    // Registrar compra (com data e valor pago)
    // ==========================================================

    [HttpGet]
    public async Task<IActionResult> Compra(int id)
    {
        var material = await db.Materiais.FindAsync(id);
        return material is null ? NotFound() : View(material);
    }

    /// <summary>
    /// Registra uma compra do material. A data pode ser de um mês anterior.
    /// soGasto = true (ou item sem controle de estoque): entra só no relatório de compras, sem somar ao estoque de hoje
    /// (útil para compras antigas, cujo material já foi usado).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Compra(int id, DateTime? data, double quantidade, decimal? valorPago, bool soGasto, string? observacao)
    {
        var material = await db.Materiais.FindAsync(id);
        if (material is null) return NotFound();

        var dia = (data ?? DateTime.Today).Date;
        if (quantidade <= 0)
            ModelState.AddModelError(string.Empty, "Informe a quantidade comprada.");
        if (dia > DateTime.Today)
            ModelState.AddModelError(string.Empty, "A data da compra não pode ser no futuro.");
        if (valorPago < 0)
            ModelState.AddModelError(string.Empty, "O valor pago não pode ser negativo.");
        if (!ModelState.IsValid)
        {
            ViewBag.Data = dia;
            ViewBag.Quantidade = quantidade;
            ViewBag.ValorPago = valorPago;
            ViewBag.SoGasto = soGasto;
            ViewBag.Observacao = observacao;
            return View(material);
        }

        // Valor de cada unidade nesta compra: o pago ÷ quantidade, ou o valor atual do material se não informou
        var valorUnitario = valorPago > 0 ? valorPago.Value / (decimal)quantidade : material.CustoUnitario;
        // Hoje: hora atual. Dia anterior: meio-dia daquele dia.
        var quando = dia == DateTime.Today ? DateTime.Now : dia.AddHours(12);
        var obs = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
        var somarAoEstoque = material.ControlaEstoque && !soGasto;

        if (somarAoEstoque)
        {
            material.QuantidadeAtual = Math.Round(material.QuantidadeAtual + quantidade, 3);
            material.AtualizadoEm = DateTime.Now;
            HistoricoEstoque.Registrar(db, material, TipoMovimentacao.Entrada, quantidade,
                                       observacao: obs ?? "Compra", data: quando, valorUnitario: valorUnitario);
        }
        else
        {
            HistoricoEstoque.Registrar(db, material, TipoMovimentacao.CompraSemEstoque, quantidade,
                                       observacao: obs ?? (material.ControlaEstoque ? "Compra antiga (só o gasto)" : "Compra"),
                                       data: quando, valorUnitario: valorUnitario);
        }
        await db.SaveChangesAsync();

        var valorTexto = (valorUnitario * (decimal)quantidade).ToString("C", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
        Sucesso($"Compra de {material.TipoMedida.Formatar(quantidade)} de {material.Nome} ({valorTexto}) registrada em {dia:dd/MM/yyyy}." +
                (somarAoEstoque ? $" Agora tem {material.QuantidadeTexto}." : " O estoque de hoje não mudou."));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Ajustar(int id, double quantidade, string? returnUrl)
    {
        var material = await db.Materiais.FindAsync(id);
        if (material is null) return NotFound();

        if (!material.ControlaEstoque)
        {
            Aviso($"{material.Nome} está sem controle de estoque. Para lançar entradas e saídas, marque \"Controlar quantidade no estoque\" no cadastro.");
            return VoltarPara(returnUrl, nameof(Index));
        }

        if (quantidade != 0)
        {
            var antes = material.QuantidadeAtual;
            material.QuantidadeAtual = Math.Max(0, Math.Round(material.QuantidadeAtual + quantidade, 3));
            material.AtualizadoEm = DateTime.Now;
            HistoricoEstoque.Registrar(db, material,
                quantidade > 0 ? TipoMovimentacao.Entrada : TipoMovimentacao.Saida,
                material.QuantidadeAtual - antes,
                observacao: quantidade > 0 ? "Entrada manual (compra/reposição)" : "Saída manual (uso avulso)");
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
        var produtos = await db.ProdutoMateriais.Where(pm => pm.MaterialId == id).Select(pm => pm.Produto!.Nome).Distinct().ToListAsync();
        if (produtos.Count > 0)
        {
            Erro($"{material.Nome} está na ficha de custo de: {string.Join(", ", produtos)}. Tire da ficha antes de excluir.");
            return RedirectToAction(nameof(Editar), new { id });
        }

        db.Materiais.Remove(material);
        await db.SaveChangesAsync();
        Sucesso($"Material {material.Nome} excluído.");

        return RedirectToAction(nameof(Index));
    }

    // GET /Estoque/Historico?materialId=3&tipo=Entrada&de=2026-11-01&ate=2026-11-30
    public async Task<IActionResult> Historico(int? materialId, string? tipo, DateTime? de, DateTime? ate)
    {
        var inicio = (de ?? DateTime.Today.AddDays(-30)).Date;
        var fim = (ate ?? DateTime.Today).Date;
        if (fim < inicio) (inicio, fim) = (fim, inicio);

        var consulta = db.MovimentacoesEstoque
            .Include(m => m.Material)
            .Where(m => m.Data >= inicio && m.Data < fim.AddDays(1));

        if (materialId > 0)
            consulta = consulta.Where(m => m.MaterialId == materialId);
        if (Enum.TryParse<TipoMovimentacao>(tipo, out var tipoMov))
            consulta = consulta.Where(m => m.Tipo == tipoMov);

        ViewBag.MaterialId = materialId;
        ViewBag.Tipo = tipo;
        ViewBag.De = inicio;
        ViewBag.Ate = fim;
        ViewBag.Materiais = await db.Materiais.OrderBy(m => m.Nome).ToListAsync();

        var lista = await consulta.OrderByDescending(m => m.Data).ThenByDescending(m => m.Id).Take(1000).ToListAsync();
        return View(lista);
    }

    /// <summary>
    /// Preço: se a Dani informou o VALOR TOTAL, calcula o valor unitário (total ÷ quantidade).
    /// Se informou o VALOR UNITÁRIO, ele já está pronto (o total é calculado na tela).
    /// </summary>
    private void CalcularPreco(Material material)
    {
        if (material.ValorFrete > 0 && material.QuantidadeAtual <= 0)
            ModelState.AddModelError(nameof(Material.ValorFrete), "Para dividir o frete, a quantidade precisa ser maior que 0.");

        if (material.ModoPreco != "total") return;

        if (material.ValorTotalInformado is null)
            ModelState.AddModelError(nameof(Material.ValorTotalInformado), "Informe o valor pago.");
        else if (material.QuantidadeAtual <= 0)
            ModelState.AddModelError(nameof(Material.ValorTotalInformado), "Para calcular pelo valor pago, a quantidade precisa ser maior que 0.");
        else
        {
            // 6 casas: em centímetro o valor fica bem pequeno (ex.: fita de cetim R$ 0,001399/cm)
            material.ValorUnitario = Math.Round(material.ValorTotalInformado.Value / (decimal)material.QuantidadeAtual, 6);
            ModelState.Remove(nameof(Material.ValorUnitario)); // o valor digitado na tela foi substituído pelo cálculo
        }
    }

    /// <summary>Frete ÷ quantidade (parte do frete em cada unidade). Sem frete = 0.</summary>
    private static decimal FretePorUnidade(decimal? frete, double quantidade) =>
        frete > 0 && quantidade > 0 ? Math.Round(frete.Value / (decimal)quantidade, 6) : 0;

    private async Task<List<string>> ListarCategorias()
    {
        var usadas = await db.Materiais
            .Where(m => m.Categoria != null && m.Categoria != "")
            .Select(m => m.Categoria!)
            .Distinct()
            .ToListAsync();

        // Sugestões iniciais + as que a Dani já usou
        string[] sugestoes = ["Papel", "Fitas", "Ilhós", "Elástico", "Wire-o", "Embalagens", "Ferragens", "Impressão", "Laminação", "Outros custos"];
        return sugestoes.Union(usadas).OrderBy(c => c).ToList();
    }
}
