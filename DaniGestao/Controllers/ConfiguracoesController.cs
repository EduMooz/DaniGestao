using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;

namespace DaniGestao.Controllers;

/// <summary>
/// Tela "Configurações": regras do atelier que a Dani pode mudar sozinha (coroa, validade do orçamento, prazos, backup).
/// Vale na hora, sem reinstalar. Cada mudança entra no Registro de alterações (quem mudou, de quanto para quanto).
/// </summary>
public class ConfiguracoesController(PapelariaContext db, ConfiguracoesServico configuracoes) : BaseController
{
    private const string Campos =
        "PedidosParaSerFiel,ValidadeOrcamentoDias,PrazoEntregaDias,DiasProximasEntregas,DiasAniversarios,DiasAvisoBackup,BackupsGuardados";

    public IActionResult Index()
    {
        ViewBag.Padrao = configuracoes.Padrao();
        return View(configuracoes.Atual);
    }

    [HttpPost]
    public async Task<IActionResult> Index([Bind(Campos)] ConfiguracaoSistema dados)
    {
        // Os limites ([Range] do Model) impedem valores que quebrariam o sistema (ex.: 0 backups guardados)
        if (!ModelState.IsValid)
        {
            Erro("Confira os campos marcados em vermelho.");
            ViewBag.Padrao = configuracoes.Padrao();
            return View(dados);
        }

        await configuracoes.SalvarAsync(db, dados);
        Sucesso("Configurações salvas. Já estão valendo.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> VoltarAoPadrao()
    {
        await configuracoes.SalvarAsync(db, configuracoes.Padrao());
        Sucesso("Configurações voltaram para os valores padrão.");
        return RedirectToAction(nameof(Index));
    }
}
