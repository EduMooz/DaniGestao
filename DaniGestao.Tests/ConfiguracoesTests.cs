using System.ComponentModel.DataAnnotations;
using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using DaniGestao.Tests.Apoio;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DaniGestao.Tests;

/// <summary>
/// Tela "Configurações": regras do atelier editáveis (coroa, validade do orçamento, prazos, backup).
/// Os testes não mudam a quantidade de pedidos da coroa (ela vale para o sistema todo e outros testes usam o padrão 3).
/// </summary>
public class ConfiguracoesTests
{
    private static ConfiguracoesServico Servico(BancoDeTeste banco, IConfiguration? config = null) =>
        new(banco.Servicos.GetRequiredService<IServiceScopeFactory>(), config ?? banco.Configuracao);

    private static bool Valida(ConfiguracaoSistema c) =>
        Validator.TryValidateObject(c, new ValidationContext(c), [], validateAllProperties: true);

    [Fact]
    public void Sem_nada_salvo_usa_os_valores_de_antes()
    {
        using var banco = new BancoDeTeste();
        var atual = Servico(banco).Atual;

        Assert.Equal(3, atual.PedidosParaSerFiel);
        Assert.Equal(7, atual.ValidadeOrcamentoDias);
        Assert.Equal(7, atual.PrazoEntregaDias);
        Assert.Equal(7, atual.DiasProximasEntregas);
        Assert.Equal(7, atual.DiasAniversarios);
        Assert.Equal(3, atual.DiasAvisoBackup);
        Assert.Equal(30, atual.BackupsGuardados);
    }

    [Fact]
    public void Padrao_respeita_a_validade_do_appsettings()
    {
        using var banco = new BancoDeTeste();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Atelier:ValidadeOrcamentoDias"] = "10" })
            .Build();

        Assert.Equal(10, Servico(banco, config).Padrao().ValidadeOrcamentoDias);
    }

    [Fact]
    public async Task Salvar_vale_na_hora_e_fica_guardado_no_banco()
    {
        using var banco = new BancoDeTeste();
        var servico = Servico(banco);
        var novas = servico.Atual;
        novas.ValidadeOrcamentoDias = 15;
        novas.PrazoEntregaDias = 10;

        using (var db = banco.NovoContexto())
            await servico.SalvarAsync(db, novas);

        Assert.Equal(15, servico.Atual.ValidadeOrcamentoDias);    // na hora (cache trocado)
        var outroServico = Servico(banco);                          // como abrir o programa de novo
        Assert.Equal(15, outroServico.Atual.ValidadeOrcamentoDias);
        Assert.Equal(10, outroServico.Atual.PrazoEntregaDias);
    }

    [Fact]
    public async Task Salvar_de_novo_atualiza_a_mesma_linha()
    {
        using var banco = new BancoDeTeste();
        var servico = Servico(banco);
        using (var db = banco.NovoContexto())
        {
            await servico.SalvarAsync(db, new ConfiguracaoSistema { ValidadeOrcamentoDias = 12 });
            await servico.SalvarAsync(db, new ConfiguracaoSistema { ValidadeOrcamentoDias = 20 });
        }

        using var leitura = banco.NovoContexto();
        Assert.Equal(20, Assert.Single(leitura.ConfiguracoesSistema).ValidadeOrcamentoDias);
    }

    [Fact]
    public void Mexer_na_copia_nao_muda_o_sistema()
    {
        using var banco = new BancoDeTeste();
        var servico = Servico(banco);
        servico.Atual.ValidadeOrcamentoDias = 99;
        Assert.Equal(7, servico.Atual.ValidadeOrcamentoDias);
    }

    [Fact]
    public async Task Mudanca_entra_no_registro_de_alteracoes()
    {
        using var banco = new BancoDeTeste();
        var servico = Servico(banco);
        using (var db = banco.NovoContexto())
            await servico.SalvarAsync(db, servico.Atual);            // primeira vez: cria a linha com o padrão
        using (var db = banco.NovoContexto())
        {
            db.UsuarioFixo = "dani";
            var novas = servico.Atual;
            novas.ValidadeOrcamentoDias = 15;
            await servico.SalvarAsync(db, novas);
        }

        using var leitura = banco.NovoContexto();
        var registro = leitura.RegistrosAlteracao.OrderBy(r => r.Id).Last();
        Assert.Equal(AcaoRegistro.Alterou, registro.Acao);
        Assert.Equal("Configurações", registro.Entidade);
        Assert.Equal("Validade do orçamento (dias): 7 → 15", registro.Detalhe);
        Assert.Equal("dani", registro.Usuario);
    }

    [Theory]
    [InlineData(0, 30)]     // coroa com 0 pedidos: todo mundo seria fiel
    [InlineData(51, 30)]
    [InlineData(3, 1)]      // guardar só 1 backup: perigoso
    [InlineData(3, 400)]
    public void Valores_fora_do_limite_sao_recusados(int pedidosFiel, int backups)
    {
        var c = new ConfiguracaoSistema { PedidosParaSerFiel = pedidosFiel, BackupsGuardados = backups };
        Assert.False(Valida(c));
    }

    [Fact]
    public void Valores_padrao_sao_validos()
    {
        Assert.True(Valida(new ConfiguracaoSistema()));
    }

    [Fact]
    public void Coroa_segue_a_quantidade_configurada()
    {
        var cliente = new Cliente { Nome = "Maya", QuantidadePedidos = 4 };
        Assert.True(cliente.FielCom(3));
        Assert.True(cliente.FielCom(4));
        Assert.False(cliente.FielCom(5));                      // com a regra em 5, 4 pedidos não bastam
        Assert.True(new Cliente { Recorrente = true, QuantidadePedidos = 0 }.FielCom(5)); // marcada à mão: sempre fiel
    }

    // ==========================================================
    // Dados do atelier (antes no appsettings.json)
    // ==========================================================

    private static IConfiguration ConfigSemAtelier() => new ConfigurationBuilder().Build();

    private static IConfiguration ConfigAntiga() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Atelier:Nome"] = "Atelier Antigo",
            ["Atelier:Instagram"] = "@antigo",
            ["Atelier:ChavePix"] = "16999990000"
        })
        .Build();

    [Fact]
    public void Dados_do_appsettings_antigo_passam_para_o_banco_na_primeira_vez()
    {
        using var banco = new BancoDeTeste();
        var atual = Servico(banco, ConfigAntiga()).Atual;

        Assert.Equal("Atelier Antigo", atual.NomeAtelier);
        Assert.Equal("@antigo", atual.Instagram);
        using var db = banco.NovoContexto();
        var salva = Assert.Single(db.ConfiguracoesSistema);              // ficou guardado no banco
        Assert.Equal("16999990000", salva.ChavePix);
        Assert.Empty(db.RegistrosAlteracao);                             // mudança de lugar não entra no registro
    }

    [Fact]
    public async Task Depois_de_preenchido_o_appsettings_nao_e_lido_de_novo()
    {
        using var banco = new BancoDeTeste();
        var servico = Servico(banco, ConfigAntiga());
        var dados = servico.Atual;
        dados.NomeAtelier = "Atelier Novo";
        dados.Instagram = null;                                          // apagado de propósito
        using (var db = banco.NovoContexto())
            await servico.SalvarAsync(db, dados);

        var reaberto = Servico(banco, ConfigAntiga()).Atual;            // o arquivo antigo continua lá
        Assert.Equal("Atelier Novo", reaberto.NomeAtelier);
        Assert.Null(reaberto.Instagram);                                 // não voltou sozinho
    }

    [Fact]
    public void Sistema_novo_sem_dados_usa_um_nome_generico_e_nao_grava_nada()
    {
        using var banco = new BancoDeTeste();
        var atual = Servico(banco, ConfigSemAtelier()).Atual;

        Assert.Equal(ConfiguracaoSistema.PadraoNomeAtelier, atual.NomeAtelier);
        Assert.Null(atual.ChavePix);
        using var db = banco.NovoContexto();
        Assert.Empty(db.ConfiguracoesSistema);
    }

    [Fact]
    public async Task Voltar_ao_padrao_nao_apaga_os_dados_do_atelier()
    {
        using var banco = new BancoDeTeste();
        var servico = Servico(banco, ConfigSemAtelier());
        var dados = servico.Atual;
        dados.NomeAtelier = "Atelier da Dani";
        dados.ChavePix = "pix@atelier.com";
        dados.ValidadeOrcamentoDias = 20;
        using (var db = banco.NovoContexto())
        {
            await servico.SalvarAsync(db, dados);
            await servico.SalvarAsync(db, servico.Padrao(), comDadosDoAtelier: false);
        }

        Assert.Equal(7, servico.Atual.ValidadeOrcamentoDias);             // regra voltou
        Assert.Equal("Atelier da Dani", servico.Atual.NomeAtelier);       // dados ficaram
        Assert.Equal("pix@atelier.com", servico.Atual.ChavePix);
    }

    [Fact]
    public void Email_invalido_e_nome_vazio_sao_recusados()
    {
        Assert.False(Valida(new ConfiguracaoSistema { Email = "dani.atelier" }));
        Assert.False(Valida(new ConfiguracaoSistema { NomeAtelier = "" }));
        Assert.False(Valida(new ConfiguracaoSistema { WhatsAppAtelier = "liga pra mim" }));
        Assert.True(Valida(new ConfiguracaoSistema { Email = "dani@atelier.com", WhatsAppAtelier = "+55 (16) 99999-0000" }));
    }

    [Fact]
    public async Task Mensagem_do_WhatsApp_usa_o_nome_e_o_pix_da_tela()
    {
        using var banco = new BancoDeTeste();
        var servico = banco.Servicos.GetRequiredService<ConfiguracoesServico>();
        var dados = servico.Atual;
        dados.NomeAtelier = "Atelier Lilás";
        dados.ChavePix = "pix@lilas.com";
        using (var db = banco.NovoContexto())
        {
            await servico.SalvarAsync(db, dados);
            // Mensagem personalizada só com as duas variáveis
            db.Mensagens.Add(new MensagemWhatsApp { Chave = "OrcamentoPdf", Texto = "{atelier} · {pix}" });
            await db.SaveChangesAsync();
        }
        banco.Mensagens.Recarregar();

        var texto = banco.Mensagens.OrcamentoPdf(Dados.NovoPedido(Dados.NovoCliente(), preco: 10m));
        Assert.Equal("Atelier Lilás · pix@lilas.com", texto);
    }

    // ==========================================================
    // Senha inicial (antes no appsettings.json)
    // ==========================================================

    [Fact]
    public void Quem_ainda_usa_a_senha_inicial_antiga_e_obrigada_a_trocar()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
        using (db.SemRegistro())
        {
            db.Usuarios.Add(new Usuario { Nome = "Dani", Login = "dani", SenhaHash = SenhaHelper.Gerar("8991") });
            db.Usuarios.Add(new Usuario { Nome = "Ajudante", Login = "ajudante", SenhaHash = SenhaHelper.Gerar("Outra#Senha1") });
            db.SaveChanges();
        }
        var configAntiga = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AdminInicial:Senha"] = "8991" })
            .Build();

        using (var db = banco.NovoContexto())
            DbInicializador.MarcarSenhaInicialAntiga(db, configAntiga);

        using var leitura = banco.NovoContexto();
        Assert.True(leitura.Usuarios.Single(u => u.Login == "dani").TrocarSenha);
        Assert.False(leitura.Usuarios.Single(u => u.Login == "ajudante").TrocarSenha);
    }

    [Fact]
    public void Sem_a_senha_antiga_no_appsettings_ninguem_e_marcado()
    {
        using var banco = new BancoDeTeste();
        using (var db = banco.NovoContexto())
        using (db.SemRegistro())
        {
            db.Usuarios.Add(new Usuario { Nome = "Dani", Login = "dani", SenhaHash = SenhaHelper.Gerar("8991") });
            db.SaveChanges();
        }

        using (var db = banco.NovoContexto())
            DbInicializador.MarcarSenhaInicialAntiga(db, ConfigSemAtelier());

        using var leitura = banco.NovoContexto();
        Assert.False(leitura.Usuarios.Single().TrocarSenha);
    }
}
