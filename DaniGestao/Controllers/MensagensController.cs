using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>
/// Mensagens prontas do WhatsApp: a Dani escreve o texto de cada etapa do pedido e o de aniversário.
/// O botão do WhatsApp (pedido, orçamento em PDF e aniversário) abre com o texto cadastrado aqui.
/// </summary>
public class MensagensController(PapelariaContext db, MensagensWhatsApp mensagens) : BaseController
{
    public IActionResult Index() => View();

    /// <summary>
    /// Salva todas as mensagens. Texto vazio ou igual ao padrão = usa o texto padrão.
    /// "automaticas" = chaves das etapas com a chave "Abrir o WhatsApp sozinho" ligada
    /// (checkbox desmarcado não é enviado pelo navegador, por isso vem a lista das ligadas).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Salvar(Dictionary<string, string?> textos, List<string>? automaticas)
    {
        automaticas ??= [];
        var existentes = await db.Mensagens.ToDictionaryAsync(m => m.Chave);
        var longas = new List<string>();

        foreach (var tipo in MensagensWhatsApp.Tipos)
        {
            var texto = (textos.GetValueOrDefault(tipo.Chave) ?? "").Trim().Replace("\r\n", "\n");
            existentes.TryGetValue(tipo.Chave, out var salva);

            if (texto.Length > 1000)
            {
                longas.Add(tipo.Titulo);
                continue;
            }

            if (texto == tipo.TextoPadrao) texto = ""; // igual ao padrão = não precisa guardar

            // Abrir sozinho: só guarda quando é diferente do padrão (ligado). Null = padrão.
            bool? abrir = MensagensWhatsApp.ChavesAutomaticas.Contains(tipo.Chave) && !automaticas.Contains(tipo.Chave) ? false : null;

            if (texto == "" && abrir is null)
            {
                if (salva is not null) db.Mensagens.Remove(salva); // tudo no padrão: apaga a linha
            }
            else if (salva is null)
                db.Mensagens.Add(new MensagemWhatsApp { Chave = tipo.Chave, Texto = texto, AbrirAutomatico = abrir });
            else
            {
                salva.Texto = texto;
                salva.AbrirAutomatico = abrir;
            }
        }

        await db.SaveChangesAsync();
        mensagens.Recarregar();

        if (longas.Count > 0)
            Erro($"Não salvas (passaram de 1.000 caracteres): {string.Join(", ", longas)}. As outras foram salvas.");
        else
            Sucesso("Mensagens salvas! O WhatsApp já usa os textos e as opções novas.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Volta uma mensagem para o texto padrão do sistema.</summary>
    [HttpPost]
    public async Task<IActionResult> Restaurar(string chave)
    {
        var tipo = MensagensWhatsApp.Tipo(chave);
        if (tipo is null) return NotFound();

        var salva = await db.Mensagens.FirstOrDefaultAsync(m => m.Chave == chave);
        if (salva is not null)
        {
            // Volta só o texto; a opção "abrir sozinho" continua como estava
            if (salva.AbrirAutomatico is null) db.Mensagens.Remove(salva);
            else salva.Texto = "";
            await db.SaveChangesAsync();
            mensagens.Recarregar();
        }
        Sucesso($"Mensagem \"{tipo.Titulo}\" voltou para o texto padrão.");
        return RedirectToAction(nameof(Index), "Mensagens", null, chave);
    }
}
