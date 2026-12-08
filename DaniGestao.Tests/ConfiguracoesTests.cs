using System.ComponentModel.DataAnnotations;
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
}
