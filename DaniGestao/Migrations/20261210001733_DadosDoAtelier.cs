using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DaniGestao.Migrations
{
    /// <inheritdoc />
    public partial class DadosDoAtelier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "TrocarSenha",
                table: "Usuarios",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ChavePix",
                table: "ConfiguracoesSistema",
                type: "TEXT",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Cidade",
                table: "ConfiguracoesSistema",
                type: "TEXT",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "ConfiguracoesSistema",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Instagram",
                table: "ConfiguracoesSistema",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NomeAtelier",
                table: "ConfiguracoesSistema",
                type: "TEXT",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppAtelier",
                table: "ConfiguracoesSistema",
                type: "TEXT",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TrocarSenha",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "ChavePix",
                table: "ConfiguracoesSistema");

            migrationBuilder.DropColumn(
                name: "Cidade",
                table: "ConfiguracoesSistema");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "ConfiguracoesSistema");

            migrationBuilder.DropColumn(
                name: "Instagram",
                table: "ConfiguracoesSistema");

            migrationBuilder.DropColumn(
                name: "NomeAtelier",
                table: "ConfiguracoesSistema");

            migrationBuilder.DropColumn(
                name: "WhatsAppAtelier",
                table: "ConfiguracoesSistema");
        }
    }
}
