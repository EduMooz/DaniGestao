using System.Security.Claims;
using DaniGestao.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace DaniGestao.Servicos;

/// <summary>Cria o cookie de login (usado no login, no primeiro acesso, na troca de senha e ao mudar o nome).</summary>
public static class Autenticacao
{
    /// <summary>Nome da "marca" (claim) que obriga a trocar a senha antes de usar o sistema.</summary>
    public const string ClaimTrocarSenha = "TrocarSenha";

    /// <summary>
    /// Entra no sistema com este usuário.
    /// Lembrar = false: o login vale até fechar o programa. Lembrar = true: vale até 8 horas sem uso (Program.cs).
    /// </summary>
    public static Task EntrarAsync(HttpContext http, Usuario usuario, bool lembrar, bool precisaTrocarSenha)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.Nome)
        };
        if (precisaTrocarSenha)
            claims.Add(new Claim(ClaimTrocarSenha, "1"));

        return http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = lembrar });
    }

    /// <summary>Refaz o cookie mantendo o "manter conectada" atual (ex.: depois de mudar o nome ou a senha).</summary>
    public static async Task RenovarAsync(HttpContext http, Usuario usuario, bool precisaTrocarSenha = false)
    {
        var atual = await http.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await EntrarAsync(http, usuario, atual.Properties?.IsPersistent ?? false, precisaTrocarSenha);
    }
}
