using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DaniGestao.Data;

/// <summary>
/// Usada SÓ pelo Visual Studio, nos comandos de Migrations (Add-Migration, Remove-Migration...).
/// Sem ela, o comando tentaria abrir o sistema inteiro (janela, trava de uma cópia só...) para descobrir o banco.
/// Com ela, o EF cria o PapelariaContext direto, apontando para o SQLite.
/// </summary>
public class FabricaContextoDesign : IDesignTimeDbContextFactory<PapelariaContext>
{
    public PapelariaContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PapelariaContext>()
            .UseSqlite("Data Source=dani-gestao.db")
            .Options);
}
