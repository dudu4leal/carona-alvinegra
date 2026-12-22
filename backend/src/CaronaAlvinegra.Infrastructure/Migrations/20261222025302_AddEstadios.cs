using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CaronaAlvinegra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEstadios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EstadioId",
                table: "Jogos",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Estadios",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Cidade = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Estadios", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Jogos_EstadioId",
                table: "Jogos",
                column: "EstadioId");

            migrationBuilder.CreateIndex(
                name: "IX_Estadios_Nome_Cidade",
                table: "Estadios",
                columns: new[] { "Nome", "Cidade" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Jogos_Estadios_EstadioId",
                table: "Jogos",
                column: "EstadioId",
                principalTable: "Estadios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Jogos_Estadios_EstadioId",
                table: "Jogos");

            migrationBuilder.DropTable(
                name: "Estadios");

            migrationBuilder.DropIndex(
                name: "IX_Jogos_EstadioId",
                table: "Jogos");

            migrationBuilder.DropColumn(
                name: "EstadioId",
                table: "Jogos");
        }
    }
}
