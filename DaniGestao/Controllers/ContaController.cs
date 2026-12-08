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

/// <summary>Login, logout e troca de senha.</summary>
public class ContaController(PapelariaContext db, IConfiguration config) : BaseController
{
    /// <summary>Nome da "marca" (claim) que obriga a trocar a senha antes de usar o sistema.</summary>
    public const string ClaimTrocarSenha = "TrocarSenha";

    /// <summary>Senha inicial do appsettings.json (a que está no Readme): enquanto ela for a senha, a troca é obrigatória.</summary>
    private string SenhaInicial => config["AdminInicial:Senha"] ?? "papelaria123";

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

        // Ainda com a senha inicial (a do Readme/appsettings)? Entra, mas só pode trocar a senha.
        var usandoSenhaInicial = SenhaHelper.Verificar(SenhaInicial, usuario.SenhaHash);
        await Entrar(usuario, vm.Lembrar, usandoSenhaInicial);

        if (usandoSenhaInicial)
        {
            Aviso("Por segurança, troque a senha inicial antes de começar a usar o sistema.");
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

    /// <summary>
    /// Cria o cookie de login.
    /// Lembrar = false: o login vale até fechar o programa. Lembrar = true: vale até 8 horas sem uso (Program.cs).
    /// </summary>
    private async Task Entrar(Models.Usuario usuario, bool lembrar, bool precisaTrocarSenha)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.Nome)
        };
        if (precisaTrocarSenha)
            claims.Add(new Claim(ClaimTrocarSenha, "1"));

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = lembrar });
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
        // A senha nova não pode ser a inicial (que está escrita no Readme) nem igual à atual
        else if (vm.NovaSenha == SenhaInicial)
            ModelState.AddModelError(nameof(vm.NovaSenha), "Escolha uma senha diferente da senha inicial do sistema.");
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
        await db.SaveChangesAsync();

        // Era a troca obrigatória: refaz o login sem a "marca", liberando o resto do sistema
        if (obrigatoria)
        {
            var atual = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await Entrar(usuario, atual.Properties?.IsPersistent ?? false, precisaTrocarSenha: false);
        }

        Sucesso("Senha alterada com sucesso!");
        return RedirectToAction("Index", "Painel");
    }
}
