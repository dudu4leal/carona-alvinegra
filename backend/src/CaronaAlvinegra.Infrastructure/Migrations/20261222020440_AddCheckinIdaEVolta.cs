using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CaronaAlvinegra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCheckinIdaEVolta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Embarcou",
                table: "CheckinsEmbarque",
                newName: "EmbarcouIda");

            migrationBuilder.RenameColumn(
                name: "HorarioCheckin",
                table: "CheckinsEmbarque",
                newName: "HorarioIda");

            migrationBuilder.AddColumn<bool>(
                name: "EmbarcouVolta",
                table: "CheckinsEmbarque",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "HorarioVolta",
                table: "CheckinsEmbarque",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EmbarcouVolta",
                table: "CheckinsEmbarque");

            migrationBuilder.DropColumn(
                name: "HorarioVolta",
                table: "CheckinsEmbarque");

            migrationBuilder.RenameColumn(
                name: "HorarioIda",
                table: "CheckinsEmbarque",
                newName: "HorarioCheckin");

            migrationBuilder.RenameColumn(
                name: "EmbarcouIda",
                table: "CheckinsEmbarque",
                newName: "Embarcou");
        }
    }
}
