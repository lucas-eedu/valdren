using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Valdren.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCharacterActionBar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CharacterActionBar",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Slot = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<short>(type: "smallint", nullable: false),
                    RefId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AutoUse = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CharacterActionBar", x => new { x.CharacterId, x.Slot });
                    table.ForeignKey(
                        name: "FK_CharacterActionBar_Characters_CharacterId",
                        column: x => x.CharacterId,
                        principalTable: "Characters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CharacterActionBar");
        }
    }
}
