using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransportHub.Migrations
{
    /// <inheritdoc />
    public partial class AddRouteAssignmentToDriver : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RouteId",
                table: "Drivers",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Drivers_RouteId",
                table: "Drivers",
                column: "RouteId");

            migrationBuilder.AddForeignKey(
                name: "FK_Drivers_Routes_RouteId",
                table: "Drivers",
                column: "RouteId",
                principalTable: "Routes",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Drivers_Routes_RouteId",
                table: "Drivers");

            migrationBuilder.DropIndex(
                name: "IX_Drivers_RouteId",
                table: "Drivers");

            migrationBuilder.DropColumn(
                name: "RouteId",
                table: "Drivers");
        }
    }
}
