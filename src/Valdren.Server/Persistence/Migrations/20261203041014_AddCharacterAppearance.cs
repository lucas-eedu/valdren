using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Valdren.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCharacterAppearance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GenderId",
                table: "Characters",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "masculino");

            migrationBuilder.AddColumn<string>(
                name: "HairColorId",
                table: "Characters",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "cabelo-castanho");

            migrationBuilder.AddColumn<string>(
                name: "HairstyleId",
                table: "Characters",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "penteado-liso");

            migrationBuilder.AddColumn<string>(
                name: "SkinToneId",
                table: "Characters",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "pele-clara");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GenderId",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "HairColorId",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "HairstyleId",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "SkinToneId",
                table: "Characters");
        }
    }
}
