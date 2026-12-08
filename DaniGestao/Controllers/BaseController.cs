using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DaniGestao.Controllers;

/// <summary>Base de todas as telas do sistema: exige login.</summary>
[Authorize]
public abstract class BaseController : Controller
{
    /// <summary>Mostra uma mensagem verde no topo da próxima tela.</summary>
    protected void Sucesso(string mensagem) => TempData["Sucesso"] = mensagem;

    /// <summary>Mostra uma mensagem vermelha no topo da próxima tela.</summary>
    protected void Erro(string mensagem) => TempData["Erro"] = mensagem;

    /// <summary>Mostra uma mensagem amarela (atenção) no topo da próxima tela.</summary>
    protected void Aviso(string mensagem) => TempData["Aviso"] = mensagem;

    /// <summary>
    /// Roda antes de qualquer tela. Se a usuária ainda está com a senha inicial (marca "TrocarSenha" no login),
    /// manda para a troca de senha: o resto do sistema só abre depois da troca.
    /// As telas da Conta (trocar senha, sair) continuam liberadas.
    /// </summary>
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (User.HasClaim(ContaController.ClaimTrocarSenha, "1") && this is not ContaController)
        {
            Aviso("Por segurança, troque a senha inicial antes de continuar.");
            context.Result = RedirectToAction("AlterarSenha", "Conta");
            return;
        }
        base.OnActionExecuting(context);
    }

    /// <summary>Volta para a URL informada (se for do próprio sistema) ou para a ação padrão.</summary>
    protected IActionResult VoltarPara(string? returnUrl, string acaoPadrao, object? rota = null) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(acaoPadrao, rota);
}
