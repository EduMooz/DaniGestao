using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DaniGestao.Migrations
{
    /// <inheritdoc />
    public partial class RegistroAlteracoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RegistrosAlteracao",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Data = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Usuario = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Acao = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Entidade = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    EntidadeId = table.Column<int>(type: "INTEGER", nullable: true),
                    PedidoId = table.Column<int>(type: "INTEGER", nullable: true),
                    Descricao = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Detalhe = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosAlteracao", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosAlteracao_Data",
                table: "RegistrosAlteracao",
                column: "Data");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosAlteracao_PedidoId",
                table: "RegistrosAlteracao",
                column: "PedidoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegistrosAlteracao");
        }
    }
}
