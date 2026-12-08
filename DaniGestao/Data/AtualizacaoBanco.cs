using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DaniGestao.Data;

/// <summary>
/// Cria ou atualiza o banco de dados usando as Migrations do EF Core.
///
/// Migrations = o histórico de mudanças do banco, em arquivos C# na pasta "Migrations".
/// Cada mudança nos Models (coluna nova, tabela nova...) vira uma migration com "Add-Migration Nome".
/// Ao abrir, o sistema aplica sozinho as que faltam (Database.Migrate) e anota cada uma
/// na tabela "__EFMigrationsHistory" do próprio banco, para não aplicar duas vezes.
///
/// Três situações:
///  1. Banco novo (computador novo): o Migrate cria tudo do zero.
///  2. Banco de antes das Migrations (o da Dani hoje, ou um backup antigo restaurado): ele não tem o histórico.
///     Primeiro completamos as colunas pelo jeito antigo (AtualizarEsquema) e anotamos a migration "Inicial"
///     como já aplicada — o banco já tem essas tabelas. Daí em diante, só as migrations novas são aplicadas.
///  3. Banco já com histórico: o Migrate aplica só as migrations que ainda não foram aplicadas.
/// </summary>
public static class AtualizacaoBanco
{
    public static void Preparar(PapelariaContext db)
    {
        // Enquanto o banco é atualizado, a tabela do Registro de alterações pode ainda não existir: nada é registrado aqui
        using var semRegistro = db.SemRegistro();

        var migracoes = db.Database.GetMigrations().ToList(); // em ordem: a primeira é a "Inicial"

        // Projeto ainda sem a migration inicial (Add-Migration Inicial não foi rodado): mantém o jeito antigo
        if (migracoes.Count == 0)
        {
            db.Database.EnsureCreated();
            DbInicializador.AtualizarEsquema(db);
            return;
        }

        var historico = db.GetService<IHistoryRepository>();
        if (!historico.Exists() && ExisteTabela(db, "Pedidos"))
        {
            // Situação 2: banco criado antes das Migrations → "adota" o banco
            DbInicializador.AtualizarEsquema(db);
            db.Database.ExecuteSqlRaw(historico.GetCreateIfNotExistsScript());
            db.Database.ExecuteSqlRaw(historico.GetInsertScript(new HistoryRow(migracoes[0], ProductInfo.GetVersion())));
        }

        // Situações 1, 2 e 3: aplica o que faltar
        db.Database.Migrate();
    }

    /// <summary>True se a tabela existe no banco SQLite.</summary>
    public static bool ExisteTabela(PapelariaContext db, string tabela) =>
        db.Database.SqlQueryRaw<int>(
            """SELECT COUNT(*) AS "Value" FROM sqlite_master WHERE type = 'table' AND name = {0}""", tabela)
          .AsEnumerable().Single() > 0;
}
