using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CaronaAlvinegra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAdversariosECompeticoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Adversarios",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Adversarios", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Competicoes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Competicoes", x => x.Id);
                });

            migrationBuilder.CreateIndex(name: "IX_Adversarios_Nome", table: "Adversarios", column: "Nome", unique: true);
            migrationBuilder.CreateIndex(name: "IX_Competicoes_Nome", table: "Competicoes", column: "Nome", unique: true);
            migrationBuilder.CreateIndex(name: "IX_Competicoes_Codigo", table: "Competicoes", column: "Codigo", unique: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AdversarioId", table: "Jogos", type: "uuid", nullable: true);
            migrationBuilder.AddColumn<Guid>(
                name: "CompeticaoId", table: "Jogos", type: "uuid", nullable: true);

            migrationBuilder.Sql("""
                INSERT INTO "Competicoes" ("Id", "Nome", "Codigo")
                SELECT gen_random_uuid(), MIN(TRIM("CompeticaoCodigo")), MIN(TRIM("CompeticaoCodigo"))
                FROM "Jogos"
                GROUP BY LOWER(TRIM("CompeticaoCodigo"));

                INSERT INTO "Adversarios" ("Id", "Nome")
                SELECT gen_random_uuid(), MIN(TRIM("Adversario"))
                FROM "Jogos"
                GROUP BY LOWER(TRIM("Adversario"));

                UPDATE "Jogos" j
                SET "CompeticaoId" = c."Id"
                FROM "Competicoes" c
                WHERE LOWER(TRIM(j."CompeticaoCodigo")) = LOWER(c."Codigo");

                UPDATE "Jogos" j
                SET "AdversarioId" = a."Id"
                FROM "Adversarios" a
                WHERE LOWER(TRIM(j."Adversario")) = LOWER(a."Nome");
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "AdversarioId", table: "Jogos", type: "uuid", nullable: false,
                oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);
            migrationBuilder.AlterColumn<Guid>(
                name: "CompeticaoId", table: "Jogos", type: "uuid", nullable: false,
                oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Jogos_Adversarios_AdversarioId",
                table: "Jogos",
                column: "AdversarioId",
                principalTable: "Adversarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Jogos_Competicoes_CompeticaoId",
                table: "Jogos",
                column: "CompeticaoId",
                principalTable: "Competicoes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropColumn(name: "Adversario", table: "Jogos");
            migrationBuilder.DropColumn(name: "CompeticaoCodigo", table: "Jogos");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Adversario", table: "Jogos", type: "character varying(100)",
                maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<string>(
                name: "CompeticaoCodigo", table: "Jogos", type: "character varying(20)",
                maxLength: 20, nullable: true);

            migrationBuilder.Sql("""
                UPDATE "Jogos" j
                SET "Adversario" = a."Nome",
                    "CompeticaoCodigo" = c."Codigo"
                FROM "Adversarios" a, "Competicoes" c
                WHERE a."Id" = j."AdversarioId" AND c."Id" = j."CompeticaoId";
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Adversario", table: "Jogos", type: "character varying(100)",
                maxLength: 100, nullable: false, oldClrType: typeof(string), oldType: "character varying(100)",
                oldMaxLength: 100, oldNullable: true);
            migrationBuilder.AlterColumn<string>(
                name: "CompeticaoCodigo", table: "Jogos", type: "character varying(20)",
                maxLength: 20, nullable: false, oldClrType: typeof(string), oldType: "character varying(20)",
                oldMaxLength: 20, oldNullable: true);

            migrationBuilder.DropForeignKey(name: "FK_Jogos_Adversarios_AdversarioId", table: "Jogos");
            migrationBuilder.DropForeignKey(name: "FK_Jogos_Competicoes_CompeticaoId", table: "Jogos");

            migrationBuilder.DropColumn(name: "AdversarioId", table: "Jogos");
            migrationBuilder.DropColumn(name: "CompeticaoId", table: "Jogos");

            migrationBuilder.DropTable(name: "Adversarios");
            migrationBuilder.DropTable(name: "Competicoes");
        }
    }
}
