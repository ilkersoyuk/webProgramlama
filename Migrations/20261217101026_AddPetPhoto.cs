using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PatiTakip.Migrations
{
    /// <inheritdoc />
    public partial class AddPetPhoto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhotoFile",
                table: "Pets",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PhotoFile",
                table: "Pets");
        }
    }
}
