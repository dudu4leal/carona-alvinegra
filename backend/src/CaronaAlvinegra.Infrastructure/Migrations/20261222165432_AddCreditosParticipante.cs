using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CaronaAlvinegra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCreditosParticipante : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Origem",
                table: "Pagamentos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Dinheiro");

            migrationBuilder.CreateTable(
                name: "CreditosParticipante",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipanteId = table.Column<Guid>(type: "uuid", nullable: false),
                    JogoOrigemId = table.Column<Guid>(type: "uuid", nullable: true),
                    JogoUsoId = table.Column<Guid>(type: "uuid", nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CreditosParticipante", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CreditosParticipante_Jogos_JogoOrigemId",
                        column: x => x.JogoOrigemId,
                        principalTable: "Jogos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_CreditosParticipante_Jogos_JogoUsoId",
                        column: x => x.JogoUsoId,
                        principalTable: "Jogos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_CreditosParticipante_Participantes_ParticipanteId",
                        column: x => x.ParticipanteId,
                        principalTable: "Participantes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CreditosParticipante_JogoOrigemId",
                table: "CreditosParticipante",
                column: "JogoOrigemId");

            migrationBuilder.CreateIndex(
                name: "IX_CreditosParticipante_JogoUsoId",
                table: "CreditosParticipante",
                column: "JogoUsoId");

            migrationBuilder.CreateIndex(
                name: "IX_CreditosParticipante_ParticipanteId_JogoOrigemId",
                table: "CreditosParticipante",
                columns: new[] { "ParticipanteId", "JogoOrigemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CreditosParticipante_ParticipanteId_JogoUsoId",
                table: "CreditosParticipante",
                columns: new[] { "ParticipanteId", "JogoUsoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CreditosParticipante");

            migrationBuilder.DropColumn(
                name: "Origem",
                table: "Pagamentos");
        }
    }
}
