using System.Security.Claims;
using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Models.ViewModels;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>Login, primeiro acesso, logout e troca de senha.</summary>
public class ContaController(PapelariaContext db) : BaseController
{
    /// <summary>Nome da "marca" (claim) que obriga a trocar a senha antes de usar o sistema.</summary>
    public const string ClaimTrocarSenha = Autenticacao.ClaimTrocarSenha;

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Painel");

        // Sistema novo, sem nenhum usuário: primeiro é preciso criar o da Dani
        if (!await db.Usuarios.AnyAsync())
            return RedirectToAction(nameof(PrimeiroAcesso));

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!await db.Usuarios.AnyAsync())
            return RedirectToAction(nameof(PrimeiroAcesso));
        if (!ModelState.IsValid) return View(vm);

        var login = vm.Login.Trim().ToLowerInvariant();

        // Muitas senhas erradas seguidas: bloqueia por alguns minutos (mesmo que agora a senha esteja certa)
        if (TentativasLogin.Bloqueado(login) is { } falta)
        {
            ModelState.AddModelError(string.Empty,
                $"Muitas tentativas com a senha errada. Por segurança, tente de novo em {Math.Max(1, (int)Math.Ceiling(falta.TotalMinutes))} minuto(s).");
            return View(vm);
        }

        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Login == login);
        if (usuario is null || !SenhaHelper.Verificar(vm.Senha, usuario.SenhaHash))
        {
            var restam = TentativasLogin.RegistrarErro(login);
            // Registro de alterações: tentativa com senha errada (a senha digitada NUNCA é gravada)
            await db.RegistrarAsync(AcaoRegistro.LoginRecusado, "Login", $"Usuário \"{RegistroDeAlteracoes.Cortar(login, 40)}\"",
                restam == 0 ? "Senha errada · login bloqueado por alguns minutos" : "Senha errada", usuario: "(não identificado)");
            ModelState.AddModelError(string.Empty, restam == 0
                ? $"Usuário ou senha incorretos. O login foi bloqueado por {TentativasLogin.TempoBloqueio.TotalMinutes:0} minutos."
                : $"Usuário ou senha incorretos. {(restam == 1 ? "Resta 1 tentativa" : $"Restam {restam} tentativas")} antes do bloqueio.");
            return View(vm);
        }
        TentativasLogin.Limpar(login);
        await db.RegistrarAsync(AcaoRegistro.Entrou, "Login", $"Usuário {usuario.Login}", usuario: usuario.Nome);

        // Troca de senha obrigatória (ex.: ainda usa a antiga senha inicial)? Entra, mas só pode trocar a senha.
        await Autenticacao.EntrarAsync(HttpContext, usuario, vm.Lembrar, usuario.TrocarSenha);

        if (usuario.TrocarSenha)
        {
            Aviso("Por segurança, crie uma senha nova antes de começar a usar o sistema.");
            return RedirectToAction(nameof(AlterarSenha));
        }
        return VoltarPara(vm.ReturnUrl, "Index", new { controller = "Painel" });
    }

    [HttpPost]
    public async Task<IActionResult> Sair()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    /// <summary>Tela de erro inesperado (usada fora do modo Development).</summary>
    [AllowAnonymous]
    public IActionResult Erro() => View();

    // ==========================================================
    // Primeiro acesso: sistema novo, sem nenhum usuário
    // ==========================================================

    /// <summary>
    /// Cria o usuário da Dani com uma senha forte escolhida por ela. Só funciona enquanto não existe NENHUM usuário:
    /// depois disso, a tela manda para o login (ninguém consegue criar outro usuário por aqui).
    /// Substitui a antiga senha inicial que ficava escrita no appsettings.json.
    /// </summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> PrimeiroAcesso()
    {
        if (await db.Usuarios.AnyAsync()) return RedirectToAction(nameof(Login));
        return View(new PrimeiroAcessoViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> PrimeiroAcesso(PrimeiroAcessoViewModel vm)
    {
        if (await db.Usuarios.AnyAsync()) return RedirectToAction(nameof(Login));

        if (!string.IsNullOrEmpty(vm.Senha) && RegraSenha.Validar(vm.Senha) is { } erroSenha)
            ModelState.AddModelError(nameof(vm.Senha), erroSenha);
        if (!ModelState.IsValid) return View(vm);

        var usuario = new Usuario
        {
            Nome = vm.Nome.Trim(),
            Login = vm.Login.Trim().ToLowerInvariant(),
            SenhaHash = SenhaHelper.Gerar(vm.Senha)
        };
        db.UsuarioFixo = usuario.Nome; // Registro de alterações: quem criou foi ela mesma
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();

        await Autenticacao.EntrarAsync(HttpContext, usuario, lembrar: false, precisaTrocarSenha: false);
        Sucesso($"Bem-vinda, {usuario.Nome}! Seu usuário foi criado. Confira os dados do atelier em Configurações.");
        return RedirectToAction("Index", "Configuracoes");
    }

    [HttpGet]
    public IActionResult AlterarSenha()
    {
        ViewBag.Obrigatoria = User.HasClaim(ClaimTrocarSenha, "1");
        return View(new AlterarSenhaViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> AlterarSenha(AlterarSenhaViewModel vm)
    {
        var obrigatoria = User.HasClaim(ClaimTrocarSenha, "1");
        ViewBag.Obrigatoria = obrigatoria;

        // Senha forte: 8+ caracteres, com letra, número e caractere especial
        if (!string.IsNullOrEmpty(vm.NovaSenha) && RegraSenha.Validar(vm.NovaSenha) is { } erroSenha)
            ModelState.AddModelError(nameof(vm.NovaSenha), erroSenha);
        // A senha nova não pode ser igual à atual
        else if (!string.IsNullOrEmpty(vm.NovaSenha) && vm.NovaSenha == vm.SenhaAtual)
            ModelState.AddModelError(nameof(vm.NovaSenha), "A nova senha precisa ser diferente da atual.");

        if (!ModelState.IsValid) return View(vm);

        var id = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var usuario = await db.Usuarios.FindAsync(id);
        if (usuario is null) return RedirectToAction(nameof(Login));

        if (!SenhaHelper.Verificar(vm.SenhaAtual, usuario.SenhaHash))
        {
            ModelState.AddModelError(nameof(vm.SenhaAtual), "A senha atual está incorreta.");
            return View(vm);
        }

        usuario.SenhaHash = SenhaHelper.Gerar(vm.NovaSenha);
        usuario.TrocarSenha = false;
        await db.SaveChangesAsync();

        // Era a troca obrigatória: refaz o login sem a "marca", liberando o resto do sistema
        if (obrigatoria)
            await Autenticacao.RenovarAsync(HttpContext, usuario);

        Sucesso("Senha alterada com sucesso!");
        return RedirectToAction("Index", "Painel");
    }
}
