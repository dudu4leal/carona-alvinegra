using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CaronaAlvinegra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddParticipanteRotaEAlocacaoPorParticipante : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Rota do participante: entra anulável, é preenchida a partir do grupo e vira obrigatória.
            migrationBuilder.AddColumn<string>(
                name: "Rota",
                table: "Participantes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "Participantes" p
                   SET "Rota" = g."Rota"
                  FROM "Grupos" g
                 WHERE p."GrupoId" = g."Id";
                """);

            migrationBuilder.Sql(
                """UPDATE "Participantes" SET "Rota" = 'Quitandinha' WHERE "Rota" IS NULL;""");

            migrationBuilder.AlterColumn<string>(
                name: "Rota",
                table: "Participantes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            // 2. Grupo deixa de ser obrigatório.
            migrationBuilder.AlterColumn<Guid>(
                name: "GrupoId",
                table: "Participantes",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            // 3. Alocações são derivadas e mudam de granularidade: apaga antes de trocar as colunas.
            migrationBuilder.Sql("""DELETE FROM "Alocacoes";""");

            migrationBuilder.DropColumn(
                name: "GrupoIds",
                table: "VansAlocadas");

            migrationBuilder.DropColumn(
                name: "Ocupacao",
                table: "VansAlocadas");

            migrationBuilder.AddColumn<string>(
                name: "ParticipanteIds",
                table: "VansAlocadas",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.Sql(
                """ALTER TABLE "VansAlocadas" ALTER COLUMN "ParticipanteIds" DROP DEFAULT;""");

            migrationBuilder.DropColumn(
                name: "GrupoIds",
                table: "SpinsAlocados");

            migrationBuilder.DropColumn(
                name: "Ocupacao",
                table: "SpinsAlocados");

            migrationBuilder.AddColumn<string>(
                name: "ParticipanteIds",
                table: "SpinsAlocados",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.Sql(
                """ALTER TABLE "SpinsAlocados" ALTER COLUMN "ParticipanteIds" DROP DEFAULT;""");

            migrationBuilder.RenameColumn(
                name: "GruposEscalados",
                table: "Alocacoes",
                newName: "ParticipantesEscalados");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ParticipantesEscalados",
                table: "Alocacoes",
                newName: "GruposEscalados");

            migrationBuilder.Sql("""DELETE FROM "Alocacoes";""");

            migrationBuilder.DropColumn(
                name: "ParticipanteIds",
                table: "VansAlocadas");

            migrationBuilder.AddColumn<string>(
                name: "GrupoIds",
                table: "VansAlocadas",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.Sql(
                """ALTER TABLE "VansAlocadas" ALTER COLUMN "GrupoIds" DROP DEFAULT;""");

            migrationBuilder.AddColumn<int>(
                name: "Ocupacao",
                table: "VansAlocadas",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(
                """ALTER TABLE "VansAlocadas" ALTER COLUMN "Ocupacao" DROP DEFAULT;""");

            migrationBuilder.DropColumn(
                name: "ParticipanteIds",
                table: "SpinsAlocados");

            migrationBuilder.AddColumn<string>(
                name: "GrupoIds",
                table: "SpinsAlocados",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.Sql(
                """ALTER TABLE "SpinsAlocados" ALTER COLUMN "GrupoIds" DROP DEFAULT;""");

            migrationBuilder.AddColumn<int>(
                name: "Ocupacao",
                table: "SpinsAlocados",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(
                """ALTER TABLE "SpinsAlocados" ALTER COLUMN "Ocupacao" DROP DEFAULT;""");

            // Participantes sem grupo recebem o grupo de menor Id da própria rota.
            migrationBuilder.Sql(
                """
                UPDATE "Participantes" p
                   SET "GrupoId" = (SELECT g."Id" FROM "Grupos" g
                                     WHERE g."Rota" = p."Rota" ORDER BY g."Id" LIMIT 1)
                 WHERE p."GrupoId" IS NULL;
                """);

            migrationBuilder.Sql(
                """
                UPDATE "Participantes"
                   SET "GrupoId" = (SELECT "Id" FROM "Grupos" ORDER BY "Id" LIMIT 1)
                 WHERE "GrupoId" IS NULL;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "GrupoId",
                table: "Participantes",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "Rota",
                table: "Participantes");
        }
    }
}
