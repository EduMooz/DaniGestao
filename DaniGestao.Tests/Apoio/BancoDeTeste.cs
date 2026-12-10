using DaniGestao.Data;
using DaniGestao.Servicos;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DaniGestao.Tests.Apoio;

/// <summary>
/// Banco de dados de mentira para os testes: um SQLite que existe só na memória.
/// Cada teste cria o seu (com "using var banco = new BancoDeTeste();") e ele some no fim do teste,
/// então um teste nunca atrapalha o outro e o dani-gestao.db de verdade nunca é tocado.
/// </summary>
public sealed class BancoDeTeste : IDisposable
{
    // O SQLite em memória só existe enquanto a conexão estiver aberta: por isso ela fica aberta até o Dispose.
    private readonly SqliteConnection conexao;

    /// <summary>Serviços do sistema montados como no Program.cs (banco, configuração, configurações da tela e mensagens).</summary>
    public ServiceProvider Servicos { get; }

    public BancoDeTeste()
    {
        conexao = new SqliteConnection("DataSource=:memory:");
        conexao.Open();

        var configuracao = new ConfigurationBuilder()
            // Simula um appsettings.json antigo, que ainda tinha o nome do atelier (hoje ele fica na tela Configurações)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Atelier:Nome"] = "Atelier de Teste" })
            .Build();

        var servicos = new ServiceCollection();
        servicos.AddSingleton<IConfiguration>(configuracao);
        servicos.AddDbContext<PapelariaContext>(o => o.UseSqlite(conexao));
        servicos.AddSingleton<ConfiguracoesServico>();
        servicos.AddSingleton<MensagensWhatsApp>();
        Servicos = servicos.BuildServiceProvider();

        // Cria as tabelas a partir dos Models (as mesmas do sistema)
        using var db = NovoContexto();
        db.Database.EnsureCreated();
    }

    /// <summary>Um "PapelariaContext" novo apontando para o banco do teste (como cada tela recebe o seu).</summary>
    public PapelariaContext NovoContexto() =>
        new(new DbContextOptionsBuilder<PapelariaContext>().UseSqlite(conexao).Options);

    public IConfiguration Configuracao => Servicos.GetRequiredService<IConfiguration>();

    public MensagensWhatsApp Mensagens => Servicos.GetRequiredService<MensagensWhatsApp>();

    public void Dispose()
    {
        Servicos.Dispose();
        conexao.Dispose();
    }
}
