using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Servicos;

/// <summary>
/// Lê e salva as regras da tela "Configurações" (tabela ConfiguracoesSistema, uma linha só).
///
/// "Singleton" (um só para o programa todo) com CACHE: as regras são lidas do banco uma vez e ficam na memória,
/// então as telas não vão ao banco toda hora. Ao salvar, o cache é trocado na hora — vale no próximo clique,
/// sem reiniciar o programa.
/// </summary>
public class ConfiguracoesServico(IServiceScopeFactory escopos, IConfiguration config)
{
    private readonly object trava = new();
    private ConfiguracaoSistema? atual;

    /// <summary>As regras em uso agora (cópia: mexer nela não muda nada no sistema).</summary>
    public ConfiguracaoSistema Atual
    {
        get
        {
            lock (trava)
            {
                if (atual is null) Carregar();
                return atual!.Copia();
            }
        }
    }

    /// <summary>Valores padrão (os de antes desta tela). A validade do orçamento respeita o appsettings.json, se tiver.</summary>
    public ConfiguracaoSistema Padrao() => new()
    {
        ValidadeOrcamentoDias = Math.Clamp(
            config.GetValue("Atelier:ValidadeOrcamentoDias", ConfiguracaoSistema.PadraoValidadeOrcamentoDias), 1, 90)
    };

    /// <summary>Lê do banco (ao abrir o programa e depois de restaurar um backup). Sem linha salva = valores padrão.</summary>
    public void Carregar()
    {
        using var escopo = escopos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<PapelariaContext>();
        var salva = db.ConfiguracoesSistema.AsNoTracking().OrderBy(c => c.Id).FirstOrDefault();
        Aplicar(salva ?? Padrao());
    }

    /// <summary>
    /// Salva as regras (usa o banco da própria tela, para o Registro de alterações saber quem mudou) e já passa a valer.
    /// </summary>
    public async Task SalvarAsync(PapelariaContext db, ConfiguracaoSistema dados)
    {
        var linha = await db.ConfiguracoesSistema.OrderBy(c => c.Id).FirstOrDefaultAsync();
        if (linha is null)
        {
            linha = Padrao();
            db.ConfiguracoesSistema.Add(linha);
        }
        linha.CopiarRegrasDe(dados);
        await db.SaveChangesAsync();
        Aplicar(linha);
    }

    /// <summary>
    /// Troca o cache e repassa as regras para quem não tem acesso a serviços
    /// (o Model Cliente, para a coroa 👑, e as contas do backup).
    /// </summary>
    private void Aplicar(ConfiguracaoSistema regras)
    {
        lock (trava)
        {
            atual = regras.Copia();
            Cliente.PedidosParaSerFiel = regras.PedidosParaSerFiel;
            BackupServico.QuantidadeGuardada = regras.BackupsGuardados;
            BackupServico.DiasParaAviso = regras.DiasAvisoBackup;
        }
    }
}
