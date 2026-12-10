using System.Security.Claims;
using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Models.ViewModels;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>
/// Tela "Configurações": dados do atelier (orçamento e WhatsApp), conta de acesso e as regras que a Dani pode mudar
/// sozinha (coroa, validade do orçamento, prazos, backup). Vale na hora, sem reinstalar.
/// Cada mudança entra no Registro de alterações (quem mudou, de quanto para quanto).
/// </summary>
public class ConfiguracoesController(PapelariaContext db, ConfiguracoesServico configuracoes) : BaseController
{
    private const string Campos =
        "PedidosParaSerFiel,ValidadeOrcamentoDias,PrazoEntregaDias,DiasProximasEntregas,DiasAniversarios,DiasAvisoBackup,BackupsGuardados," +
        "NomeAtelier,WhatsAppAtelier,Instagram,Email,Cidade,ChavePix";

    public async Task<IActionResult> Index()
    {
        await PrepararTela();
        return View(configuracoes.Atual);
    }

    [HttpPost]
    public async Task<IActionResult> Index([Bind(Campos)] ConfiguracaoSistema dados)
    {
        // Os limites ([Range], [Required], [EmailAddress] do Model) impedem valores que quebrariam o sistema
        if (!ModelState.IsValid)
        {
            Erro("Confira os campos marcados em vermelho.");
            await PrepararTela();
            return View(dados);
        }

        await configuracoes.SalvarAsync(db, dados);
        Sucesso("Configurações salvas. Já estão valendo.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Volta só as REGRAS para o padrão (os dados do atelier continuam como estão).</summary>
    [HttpPost]
    public async Task<IActionResult> VoltarAoPadrao()
    {
        await configuracoes.SalvarAsync(db, configuracoes.Padrao(), comDadosDoAtelier: false);
        Sucesso("As regras voltaram para os valores padrão. Os dados do atelier não foram alterados.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Muda o nome que aparece no sistema e o usuário do login. A senha muda na tela "Alterar senha".</summary>
    [HttpPost]
    public async Task<IActionResult> SalvarConta([Bind(Prefix = "Conta")] ContaViewModel conta)
    {
        var usuario = await UsuarioLogado();
        if (usuario is null) return RedirectToAction("Login", "Conta");

        var login = (conta.Login ?? "").Trim().ToLowerInvariant();
        if (ModelState.IsValid && await db.Usuarios.AnyAsync(u => u.Login == login && u.Id != usuario.Id))
            ModelState.AddModelError("Conta.Login", "Já existe outro usuário com esse nome de login.");

        if (!ModelState.IsValid)
        {
            Erro("Confira os dados da conta de acesso.");
            await PrepararTela(conta);
            return View(nameof(Index), configuracoes.Atual);
        }

        usuario.Nome = conta.Nome.Trim();
        usuario.Login = login;
        await db.SaveChangesAsync();

        // O nome aparece no Painel ("Bom dia, Dani!") e no Registro de alterações: refaz o login com o nome novo
        await Autenticacao.RenovarAsync(HttpContext, usuario);
        Sucesso("Conta de acesso atualizada. Da próxima vez, entre com o usuário \"" + usuario.Login + "\".");
        return RedirectToAction(nameof(Index));
    }

    private async Task PrepararTela(ContaViewModel? conta = null)
    {
        ViewBag.Padrao = configuracoes.Padrao();
        if (conta is null && await UsuarioLogado() is { } usuario)
            conta = new ContaViewModel { Nome = usuario.Nome, Login = usuario.Login };
        ViewBag.Conta = conta ?? new ContaViewModel();
    }

    private async Task<Usuario?> UsuarioLogado() =>
        int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
            ? await db.Usuarios.FindAsync(id)
            : null;
}
