using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Valdren.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCharacterKarma : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Karma",
                table: "Characters",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Karma",
                table: "Characters");
        }
    }
}
