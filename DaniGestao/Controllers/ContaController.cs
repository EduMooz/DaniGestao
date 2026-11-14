using System.Security.Claims;
using DaniGestao.Data;
using DaniGestao.Models.ViewModels;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>Login, logout e troca de senha.</summary>
public class ContaController(PapelariaContext db) : BaseController
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Painel");

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var login = vm.Login.Trim().ToLowerInvariant();
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Login == login);

        if (usuario is null || !SenhaHelper.Verificar(vm.Senha, usuario.SenhaHash))
        {
            ModelState.AddModelError(string.Empty, "Usuário ou senha incorretos.");
            return View(vm);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.Nome)
        };
        var identidade = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identidade),
            new AuthenticationProperties { IsPersistent = vm.Lembrar });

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

    [HttpGet]
    public IActionResult AlterarSenha() => View(new AlterarSenhaViewModel());

    [HttpPost]
    public async Task<IActionResult> AlterarSenha(AlterarSenhaViewModel vm)
    {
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
        await db.SaveChangesAsync();

        Sucesso("Senha alterada com sucesso!");
        return RedirectToAction("Index", "Painel");
    }
}
