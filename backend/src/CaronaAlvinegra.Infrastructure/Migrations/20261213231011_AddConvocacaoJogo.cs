using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CaronaAlvinegra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddConvocacaoJogo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ParticipantesJogo",
                columns: table => new
                {
                    JogoId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipanteId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParticipantesJogo", x => new { x.JogoId, x.ParticipanteId });
                    table.ForeignKey(
                        name: "FK_ParticipantesJogo_Jogos_JogoId",
                        column: x => x.JogoId,
                        principalTable: "Jogos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ParticipantesJogo_Participantes_ParticipanteId",
                        column: x => x.ParticipanteId,
                        principalTable: "Participantes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ParticipantesJogo_ParticipanteId",
                table: "ParticipantesJogo",
                column: "ParticipanteId");

            // Backfill: quem já tinha pagamento registrado passa a estar convocado no jogo.
            migrationBuilder.Sql(
                """
                INSERT INTO "ParticipantesJogo" ("JogoId", "ParticipanteId")
                SELECT "JogoId", "ParticipanteId" FROM "Pagamentos"
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ParticipantesJogo");
        }
    }
}
