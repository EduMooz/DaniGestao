using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>Cadastro de clientes.</summary>
public class ClientesController(PapelariaContext db) : BaseController
{
    private const string CamposEditaveis = "Nome,Telefone,Cpf,Email,Cep,Endereco,Cidade,Aniversario,Recorrente,Observacoes";

    // GET /Clientes?busca=ana
    public async Task<IActionResult> Index(string? busca)
    {
        var consulta = db.Clientes
            .Include(c => c.Pedidos).ThenInclude(p => p.Itens)
            .Include(c => c.Pedidos).ThenInclude(p => p.Pagamentos)
            .AsSplitQuery()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            var cpfFormatado = Documentos.FormatarCpfOuCnpj(busca) ?? termo; // permite buscar CPF/CNPJ com ou sem pontos
            consulta = consulta.Where(c =>
                c.Nome.ToLower().Contains(termo) ||
                c.Telefone.Contains(termo) ||
                (c.Cpf != null && (c.Cpf.ToLower().Contains(termo) || c.Cpf == cpfFormatado)) ||
                (c.Endereco != null && c.Endereco.ToLower().Contains(termo)) ||
                (c.Cidade != null && c.Cidade.ToLower().Contains(termo)));
        }

        ViewBag.Busca = busca;
        return View(await consulta.OrderBy(c => c.Nome).ToListAsync());
    }

    public async Task<IActionResult> Detalhes(int id)
    {
        var cliente = await db.Clientes
            .Include(c => c.Pedidos.OrderByDescending(p => p.DataPedido)).ThenInclude(p => p.Itens)
            .Include(c => c.Pedidos).ThenInclude(p => p.Pagamentos)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == id);

        return cliente is null ? NotFound() : View(cliente);
    }

    [HttpGet]
    public IActionResult Novo() => View("Form", new Cliente());

    [HttpPost]
    public async Task<IActionResult> Novo([Bind(CamposEditaveis)] Cliente cliente, bool criarPedido = false)
    {
        await PadronizarEValidar(cliente, idAtual: 0);
        if (!ModelState.IsValid) return View("Form", cliente);

        cliente.CadastradoEm = DateTime.Now;
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();

        Sucesso($"Cliente {cliente.Nome} cadastrado!");
        return criarPedido
            ? RedirectToAction("Novo", "Pedidos", new { clienteId = cliente.Id })
            : RedirectToAction(nameof(Detalhes), new { id = cliente.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var cliente = await db.Clientes.FindAsync(id);
        return cliente is null ? NotFound() : View("Form", cliente);
    }

    [HttpPost]
    public async Task<IActionResult> Editar(int id, [Bind(CamposEditaveis)] Cliente dados)
    {
        var cliente = await db.Clientes.FindAsync(id);
        if (cliente is null) return NotFound();

        await PadronizarEValidar(dados, idAtual: id);
        if (!ModelState.IsValid)
        {
            dados.Id = id;
            return View("Form", dados);
        }

        cliente.Nome = dados.Nome;
        cliente.Telefone = dados.Telefone;
        cliente.Cpf = dados.Cpf;
        cliente.Cep = dados.Cep;
        cliente.Email = dados.Email;
        cliente.Endereco = dados.Endereco;
        cliente.Cidade = dados.Cidade;
        cliente.Aniversario = dados.Aniversario;
        cliente.Recorrente = dados.Recorrente;
        cliente.Observacoes = dados.Observacoes;
        await db.SaveChangesAsync();

        Sucesso("Dados do cliente atualizados.");
        return RedirectToAction(nameof(Detalhes), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Excluir(int id)
    {
        var cliente = await db.Clientes.Include(c => c.Pedidos).FirstOrDefaultAsync(c => c.Id == id);
        if (cliente is null) return NotFound();

        if (cliente.Pedidos.Count > 0)
        {
            Erro("Este cliente tem pedidos registrados e não pode ser excluído.");
            return RedirectToAction(nameof(Detalhes), new { id });
        }

        db.Clientes.Remove(cliente);
        await db.SaveChangesAsync();

        Sucesso($"Cliente {cliente.Nome} excluído.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Formata CPF/CNPJ (000.000.000-00 ou 00.000.000/0000-00) e CEP (00000-000)
    /// e não deixa o mesmo CPF/CNPJ em duas clientes.
    /// </summary>
    private async Task PadronizarEValidar(Cliente cliente, int idAtual)
    {
        cliente.Cpf = Documentos.FormatarCpfOuCnpj(cliente.Cpf);
        cliente.Cep = Documentos.FormatarCep(cliente.Cep);

        if (!string.IsNullOrWhiteSpace(cliente.Cpf) && Documentos.CpfOuCnpjValido(cliente.Cpf))
        {
            var outro = await db.Clientes.FirstOrDefaultAsync(c => c.Cpf == cliente.Cpf && c.Id != idAtual);
            if (outro is not null)
                ModelState.AddModelError(nameof(Cliente.Cpf), $"Este {cliente.TipoDocumento} já está cadastrado para {outro.Nome}.");
        }
    }
}
