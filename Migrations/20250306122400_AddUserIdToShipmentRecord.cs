using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransportHub.Migrations
{
    /// <inheritdoc />
    public partial class AddUserIdToShipmentRecord : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "ShipmentRecords",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UserId",
                table: "ShipmentRecords");
        }
    }
}
