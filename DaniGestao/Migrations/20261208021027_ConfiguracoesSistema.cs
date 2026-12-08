using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DaniGestao.Migrations
{
    /// <inheritdoc />
    public partial class ConfiguracoesSistema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConfiguracoesSistema",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PedidosParaSerFiel = table.Column<int>(type: "INTEGER", nullable: false),
                    ValidadeOrcamentoDias = table.Column<int>(type: "INTEGER", nullable: false),
                    PrazoEntregaDias = table.Column<int>(type: "INTEGER", nullable: false),
                    DiasProximasEntregas = table.Column<int>(type: "INTEGER", nullable: false),
                    DiasAniversarios = table.Column<int>(type: "INTEGER", nullable: false),
                    DiasAvisoBackup = table.Column<int>(type: "INTEGER", nullable: false),
                    BackupsGuardados = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConfiguracoesSistema", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConfiguracoesSistema");
        }
    }
}
