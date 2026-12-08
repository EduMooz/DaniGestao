using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DaniGestao.Tests;

/// <summary>
/// Migrations: o banco é criado e atualizado pelas migrations da pasta "Migrations".
/// Atenção: estes testes precisam da migration "Inicial" (Add-Migration Inicial, uma vez só).
/// </summary>
public class MigracoesTests
{
    /// <summary>Banco SQLite vazio na memória (a conexão precisa ficar aberta enquanto o teste usa o banco).</summary>
    private static (SqliteConnection Conexao, PapelariaContext Db) BancoVazio()
    {
        var conexao = new SqliteConnection("DataSource=:memory:");
        conexao.Open();
        return (conexao, new PapelariaContext(new DbContextOptionsBuilder<PapelariaContext>().UseSqlite(conexao).Options));
    }

    [Fact]
    public void Projeto_tem_a_migration_inicial()
    {
        var (conexao, db) = BancoVazio();
        using (conexao) using (db)
        {
            var migracoes = db.Database.GetMigrations().ToList();

            Assert.NotEmpty(migracoes); // se falhar: rode "Add-Migration Inicial" no Console do Gerenciador de Pacotes
            Assert.EndsWith("_Inicial", migracoes[0]);
        }
    }

    [Fact]
    public void Banco_novo_e_criado_pelas_migrations()
    {
        var (conexao, db) = BancoVazio();
        using (conexao) using (db)
        {
            AtualizacaoBanco.Preparar(db);

            Assert.True(AtualizacaoBanco.ExisteTabela(db, "Pedidos"));
            Assert.True(AtualizacaoBanco.ExisteTabela(db, "__EFMigrationsHistory"));
            Assert.Empty(db.Database.GetPendingMigrations());           // todas aplicadas
            Assert.Equal(db.Database.GetMigrations(), db.Database.GetAppliedMigrations());
        }
    }

    [Fact]
    public void Banco_de_antes_das_migrations_e_adotado_sem_perder_dados()
    {
        var (conexao, db) = BancoVazio();
        using (conexao) using (db)
        {
            // Simula o banco da Dani de antes das migrations: só as tabelas da migration "Inicial"
            // (as tabelas criadas por migrations mais novas ainda não existem nele) e sem a tabela de histórico.
            // Não dá para usar o EnsureCreated aqui: ele criaria TODAS as tabelas de hoje, inclusive as das
            // migrations novas (ex.: RegistrosAlteracao), e o Migrate tentaria criá-las de novo.
            var inicial = db.Database.GetMigrations().First();
            db.GetService<IMigrator>().Migrate(inicial);
            db.Database.ExecuteSqlRaw("""DROP TABLE "__EFMigrationsHistory" """);
            using (db.SemRegistro()) // o banco antigo ainda não tem a tabela do Registro de alterações
            {
                db.Clientes.Add(new Cliente { Nome = "Maya Lima", Telefone = "(16) 99218-4614" });
                db.SaveChanges();
            }
            Assert.False(AtualizacaoBanco.ExisteTabela(db, "__EFMigrationsHistory"));
            Assert.False(AtualizacaoBanco.ExisteTabela(db, "RegistrosAlteracao"));

            AtualizacaoBanco.Preparar(db);

            Assert.Contains(db.Database.GetMigrations().First(), db.Database.GetAppliedMigrations()); // "Inicial" anotada
            Assert.Empty(db.Database.GetPendingMigrations());
            Assert.Equal("Maya Lima", db.Clientes.Single().Nome);                                     // dados intactos
            Assert.True(AtualizacaoBanco.ExisteTabela(db, "RegistrosAlteracao"));                      // migrations novas aplicadas
        }
    }

    [Fact]
    public void Preparar_de_novo_nao_muda_nada()
    {
        var (conexao, db) = BancoVazio();
        using (conexao) using (db)
        {
            AtualizacaoBanco.Preparar(db);
            var antes = db.Database.GetAppliedMigrations().ToList();

            AtualizacaoBanco.Preparar(db); // como abrir o programa de novo

            Assert.Equal(antes, db.Database.GetAppliedMigrations());
        }
    }
}
