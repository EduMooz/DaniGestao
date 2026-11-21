using DaniGestao.Models.ViewModels;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;

namespace DaniGestao.Controllers;

/// <summary>Backup: escolher a pasta (OneDrive, Google Drive, pendrive...), fazer, baixar e restaurar.</summary>
public class BackupController(BackupServico backup) : BaseController
{
    private const long TamanhoMaximoEnvio = 2L * 1024 * 1024 * 1024; // 2 GB

    public IActionResult Index()
    {
        var cfg = backup.LerConfiguracao();
        var vm = new BackupViewModel
        {
            Configuracao = cfg,
            PastaAtual = backup.PastaAtual,
            UsandoPadrao = string.IsNullOrWhiteSpace(cfg.Pasta),
            Backups = backup.ListarBackups(),
            Sugestoes = backup.Sugestoes(),
            Aviso = backup.Aviso()
        };
        return View(vm);
    }

    [HttpPost]
    public IActionResult DefinirPasta(string? pasta)
    {
        var erro = backup.DefinirPasta(pasta);
        if (erro is not null)
            Erro(erro);
        else
            Sucesso(string.IsNullOrWhiteSpace(pasta)
                ? "Pronto! O backup voltou a ser salvo na pasta Documentos."
                : "Pasta do backup salva. Faça um backup agora para testar.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> FazerAgora()
    {
        try
        {
            var feito = await backup.FazerBackupAsync();
            Sucesso($"Backup feito ({feito.TamanhoTexto}).");
        }
        catch (Exception ex)
        {
            Erro($"Não foi possível fazer o backup: {ex.Message}");
        }
        return RedirectToAction(nameof(Index));
    }

    public IActionResult Baixar(string nome)
    {
        var caminho = backup.CaminhoDoBackup(nome);
        if (caminho is null)
        {
            Erro("Backup não encontrado.");
            return RedirectToAction(nameof(Index));
        }
        return PhysicalFile(caminho, "application/zip", nome);
    }

    /// <summary>Restaura um backup da lista (da pasta escolhida).</summary>
    [HttpPost]
    public async Task<IActionResult> Restaurar(string nome)
    {
        var caminho = backup.CaminhoDoBackup(nome);
        if (caminho is null)
        {
            Erro("Backup não encontrado.");
            return RedirectToAction(nameof(Index));
        }
        return await RestaurarDe(caminho);
    }

    /// <summary>Restaura um .zip enviado (ex.: baixado da nuvem num computador novo).</summary>
    [HttpPost]
    [RequestSizeLimit(TamanhoMaximoEnvio)]
    [RequestFormLimits(MultipartBodyLengthLimit = TamanhoMaximoEnvio)]
    public async Task<IActionResult> RestaurarArquivo(IFormFile? arquivo, bool confirmar)
    {
        if (arquivo is null || arquivo.Length == 0)
        {
            Erro("Escolha o arquivo .zip do backup.");
            return RedirectToAction(nameof(Index));
        }
        if (!arquivo.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            Erro("O backup é um arquivo .zip (ex.: backup-2026-11-20_143000.zip).");
            return RedirectToAction(nameof(Index));
        }
        if (!confirmar)
        {
            Erro("Marque a confirmação de que os dados atuais serão substituídos.");
            return RedirectToAction(nameof(Index));
        }

        var temporario = Path.Combine(Path.GetTempPath(), $"DaniGestao-envio-{Guid.NewGuid():N}.zip");
        try
        {
            await using (var fs = System.IO.File.Create(temporario))
                await arquivo.CopyToAsync(fs);
            return await RestaurarDe(temporario);
        }
        finally
        {
            try { System.IO.File.Delete(temporario); } catch { /* temporário */ }
        }
    }

    private async Task<IActionResult> RestaurarDe(string caminho)
    {
        try
        {
            await backup.RestaurarAsync(caminho);
            Sucesso("Dados restaurados! Por precaução, o estado anterior foi guardado como um backup \"antes de restaurar\".");
        }
        catch (Exception ex)
        {
            Erro($"Não foi possível restaurar: {ex.Message}");
        }
        return RedirectToAction(nameof(Index));
    }
}
