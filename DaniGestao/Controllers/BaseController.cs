using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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

    /// <summary>Volta para a URL informada (se for do próprio sistema) ou para a ação padrão.</summary>
    protected IActionResult VoltarPara(string? returnUrl, string acaoPadrao, object? rota = null) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(acaoPadrao, rota);
}
