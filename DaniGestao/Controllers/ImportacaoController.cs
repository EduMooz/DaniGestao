using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;

namespace DaniGestao.Controllers;

/// <summary>
/// Importar planilha: clientes e pedidos antigos a partir da planilha de controle da Dani (.xlsx).
/// Fluxo em 2 passos, para nada entrar errado sem ela ver:
///   1. Enviar  → o arquivo fica guardado numa pasta temporária e o sistema mostra a PRÉVIA (nada é gravado).
///   2. Confirmar → faz um backup e só então importa de verdade.
/// </summary>
public class ImportacaoController(PapelariaContext db, BackupServico backup, ILogger<ImportacaoController> log) : BaseController
{
    private const long TamanhoMaximo = 20L * 1024 * 1024; // 20 MB

    /// <summary>Pasta temporária do Windows onde a planilha espera a confirmação.</summary>
    private static string PastaTemporaria => Path.Combine(Path.GetTempPath(), "DaniGestao-importacao");

    public IActionResult Index() => View();

    // Passo 1: recebe o arquivo e mostra a prévia
    [HttpPost]
    [RequestSizeLimit(TamanhoMaximo)]
    public async Task<IActionResult> Enviar(IFormFile? arquivo)
    {
        if (arquivo is null || arquivo.Length == 0)
        {
            Erro("Escolha a planilha (.xlsx) para importar.");
            return RedirectToAction(nameof(Index));
        }
        if (!Path.GetExtension(arquivo.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            Erro("O arquivo precisa ser uma planilha do Excel no formato .xlsx. No Excel: Arquivo → Salvar como → Pasta de Trabalho do Excel (.xlsx).");
            return RedirectToAction(nameof(Index));
        }

        // Guarda uma cópia com um nome aleatório (o "token") até a Dani confirmar
        Directory.CreateDirectory(PastaTemporaria);
        LimparArquivosAntigos();
        var token = Guid.NewGuid().ToString("N");
        var caminho = CaminhoDoToken(token)!;
        await using (var destino = System.IO.File.Create(caminho))
            await arquivo.CopyToAsync(destino);

        try
        {
            await using var leitura = System.IO.File.OpenRead(caminho);
            var previa = await new ImportacaoPlanilha(db).ImportarAsync(leitura, simular: true);
            ViewBag.Token = token;
            ViewBag.NomeArquivo = arquivo.FileName;
            return View("Previa", previa);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Não foi possível ler a planilha enviada");
            System.IO.File.Delete(caminho);
            Erro(ex is InvalidDataException ? ex.Message : "Não consegui ler o arquivo. Confira se é uma planilha .xlsx e se ela não está protegida por senha.");
            return RedirectToAction(nameof(Index));
        }
    }

    // Passo 2: importa de verdade
    [HttpPost]
    public async Task<IActionResult> Confirmar(string? token, string? nomeArquivo)
    {
        var caminho = CaminhoDoToken(token);
        if (caminho is null || !System.IO.File.Exists(caminho))
        {
            Erro("A prévia expirou. Envie a planilha de novo.");
            return RedirectToAction(nameof(Index));
        }

        // Backup antes de importar: se algo sair diferente do esperado, dá para voltar pela tela de Backup
        string? avisoBackup = null;
        try
        {
            await backup.FazerBackupAsync("antes-de-importar");
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Backup antes da importação falhou");
            avisoBackup = " (Atenção: não foi possível fazer o backup antes de importar — confira a pasta na tela de Backup.)";
        }

        try
        {
            ResultadoImportacao resultado;
            // Sem registro linha a linha (seriam centenas): no fim entra UMA linha de resumo no Registro de alterações
            await using (var leitura = System.IO.File.OpenRead(caminho))
            using (db.SemRegistro())
                resultado = await new ImportacaoPlanilha(db).ImportarAsync(leitura, simular: false);
            System.IO.File.Delete(caminho);

            await db.RegistrarAsync(AcaoRegistro.Importou, "Planilha", $"Planilha {nomeArquivo ?? "(sem nome)"}",
                $"Clientes novos: {resultado.ClientesNovos + resultado.ClientesCriadosPeloPedido} · " +
                $"clientes atualizados: {resultado.ClientesAtualizados} · pedidos novos: {resultado.PedidosNovos} · " +
                $"pedidos atualizados: {resultado.PedidosAtualizados}");

            var atualizados = resultado.ClientesAtualizados + resultado.PedidosAtualizados > 0
                ? $" Atualizados: {resultado.ClientesAtualizados} cliente(s) e {resultado.PedidosAtualizados} pedido(s)."
                : "";
            Sucesso($"Importação concluída: {resultado.ClientesNovos + resultado.ClientesCriadosPeloPedido} cliente(s) e " +
                    $"{resultado.PedidosNovos} pedido(s) antigo(s) cadastrados.{atualizados} O estoque não foi alterado.{avisoBackup}");
            ViewBag.NomeArquivo = nomeArquivo;
            return View("Previa", resultado);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Erro ao importar a planilha");
            Erro($"A importação não foi feita (nada foi gravado): {ex.GetBaseException().Message}");
            return RedirectToAction(nameof(Index));
        }
    }

    /// <summary>Só aceita token no formato de Guid: assim ninguém consegue apontar para outro arquivo do computador.</summary>
    private static string? CaminhoDoToken(string? token) =>
        Guid.TryParseExact(token, "N", out _) ? Path.Combine(PastaTemporaria, $"{token}.xlsx") : null;

    /// <summary>Apaga prévias esquecidas há mais de 1 dia.</summary>
    private static void LimparArquivosAntigos()
    {
        foreach (var arquivo in Directory.EnumerateFiles(PastaTemporaria, "*.xlsx"))
        {
            try
            {
                if (System.IO.File.GetLastWriteTime(arquivo) < DateTime.Now.AddDays(-1))
                    System.IO.File.Delete(arquivo);
            }
            catch (IOException) { /* arquivo em uso: fica para a próxima */ }
        }
    }
}
