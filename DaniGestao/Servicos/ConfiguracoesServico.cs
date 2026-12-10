using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Servicos;

/// <summary>
/// Lê e salva as regras e os dados do atelier da tela "Configurações" (tabela ConfiguracoesSistema, uma linha só).
///
/// "Singleton" (um só para o programa todo) com CACHE: as configurações são lidas do banco uma vez e ficam na memória,
/// então as telas não vão ao banco toda hora. Ao salvar, o cache é trocado na hora — vale no próximo clique,
/// sem reiniciar o programa.
/// </summary>
public class ConfiguracoesServico(IServiceScopeFactory escopos, IConfiguration config)
{
    private readonly object trava = new();
    private ConfiguracaoSistema? atual;

    /// <summary>As configurações em uso agora (cópia: mexer nela não muda nada no sistema).</summary>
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

    /// <summary>
    /// Valores padrão. Se o appsettings.json ainda tiver os dados antigos (seção "Atelier"), eles são usados:
    /// é assim que os dados da Dani passam do arquivo para o banco na primeira vez que esta versão abre.
    /// </summary>
    public ConfiguracaoSistema Padrao()
    {
        var padrao = new ConfiguracaoSistema
        {
            ValidadeOrcamentoDias = Math.Clamp(
                config.GetValue("Atelier:ValidadeOrcamentoDias", ConfiguracaoSistema.PadraoValidadeOrcamentoDias), 1, 90)
        };
        CompletarComAppsettings(padrao);
        return padrao;
    }

    /// <summary>
    /// Lê do banco (ao abrir o programa e depois de restaurar um backup). Sem linha salva = valores padrão.
    /// Atelier ainda sem nenhum dado no banco + dados no appsettings.json antigo = copia e salva (uma vez só).
    /// </summary>
    public void Carregar()
    {
        using var escopo = escopos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<PapelariaContext>();
        var salva = db.ConfiguracoesSistema.OrderBy(c => c.Id).FirstOrDefault();

        var copiouDoArquivo = false;
        if (salva is null)
        {
            salva = Padrao();
            if (salva.TemDadosDoAtelier)
            {
                db.ConfiguracoesSistema.Add(salva);
                copiouDoArquivo = true;
            }
        }
        else if (!salva.TemDadosDoAtelier)
        {
            // Só enquanto o atelier não tem nenhum dado: depois que a Dani preenche (ou já veio do arquivo),
            // o appsettings.json não é mais lido — senão um campo que ela apagou de propósito voltaria sozinho.
            copiouDoArquivo = CompletarComAppsettings(salva);
        }

        if (copiouDoArquivo)
            using (db.SemRegistro()) // é o próprio sistema mudando de lugar um dado que já existia
                db.SaveChanges();

        Aplicar(salva);
    }

    /// <summary>
    /// Salva as configurações (usa o banco da própria tela, para o Registro de alterações saber quem mudou)
    /// e já passa a valer. comDadosDoAtelier = false salva só as regras (botão "Voltar ao padrão").
    /// </summary>
    public async Task SalvarAsync(PapelariaContext db, ConfiguracaoSistema dados, bool comDadosDoAtelier = true)
    {
        var linha = await db.ConfiguracoesSistema.OrderBy(c => c.Id).FirstOrDefaultAsync();
        if (linha is null)
        {
            linha = Padrao();
            db.ConfiguracoesSistema.Add(linha);
        }
        linha.CopiarRegrasDe(dados);
        if (comDadosDoAtelier) linha.CopiarAtelierDe(dados);
        await db.SaveChangesAsync();
        Aplicar(linha);
    }

    /// <summary>
    /// Preenche os dados do atelier que estiverem vazios com os do appsettings.json antigo (seção "Atelier").
    /// Devolve true se copiou alguma coisa.
    /// </summary>
    private bool CompletarComAppsettings(ConfiguracaoSistema c)
    {
        var copiou = false;

        string? Completar(string? atualValor, string chave, bool nomeVazio = false)
        {
            var doArquivo = config[$"Atelier:{chave}"]?.Trim();
            var vazio = string.IsNullOrWhiteSpace(atualValor) || nomeVazio;
            if (!vazio || string.IsNullOrEmpty(doArquivo)) return atualValor;
            copiou = true;
            return doArquivo;
        }

        c.NomeAtelier = Completar(c.NomeAtelier, "Nome", c.NomeAtelier == ConfiguracaoSistema.PadraoNomeAtelier)
                        ?? ConfiguracaoSistema.PadraoNomeAtelier;
        c.WhatsAppAtelier = Completar(c.WhatsAppAtelier, "WhatsApp");
        c.Instagram = Completar(c.Instagram, "Instagram");
        c.Email = Completar(c.Email, "Email");
        c.Cidade = Completar(c.Cidade, "Cidade");
        c.ChavePix = Completar(c.ChavePix, "ChavePix");
        return copiou;
    }

    /// <summary>
    /// Troca o cache e repassa as regras para quem não tem acesso a serviços
    /// (o Model Cliente, para a coroa 👑, e as contas do backup).
    /// </summary>
    private void Aplicar(ConfiguracaoSistema configuracao)
    {
        lock (trava)
        {
            atual = configuracao.Copia();
            if (string.IsNullOrWhiteSpace(atual.NomeAtelier)) atual.NomeAtelier = ConfiguracaoSistema.PadraoNomeAtelier;
            Cliente.PedidosParaSerFiel = configuracao.PedidosParaSerFiel;
            BackupServico.QuantidadeGuardada = configuracao.BackupsGuardados;
            BackupServico.DiasParaAviso = configuracao.DiasAvisoBackup;
        }
    }
}
