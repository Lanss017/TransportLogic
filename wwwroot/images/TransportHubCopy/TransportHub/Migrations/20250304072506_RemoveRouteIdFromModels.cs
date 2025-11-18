using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransportHub.Migrations
{
    /// <inheritdoc />
    public partial class RemoveRouteIdFromModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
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

            migrationBuilder.DropColumn(
                name: "RouteId",
                table: "Bookings");

            migrationBuilder.AddColumn<double>(
                name: "AverageRating",
                table: "Drivers",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "CompletedDeliveries",
                table: "Drivers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TotalDeliveries",
                table: "Drivers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Routes_DriverId",
                table: "Routes",
                column: "DriverId");

            migrationBuilder.AddForeignKey(
                name: "FK_Routes_Drivers_DriverId",
                table: "Routes",
                column: "DriverId",
                principalTable: "Drivers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Routes_Drivers_DriverId",
                table: "Routes");

            migrationBuilder.DropIndex(
                name: "IX_Routes_DriverId",
                table: "Routes");

            migrationBuilder.DropColumn(
                name: "AverageRating",
                table: "Drivers");

            migrationBuilder.DropColumn(
                name: "CompletedDeliveries",
                table: "Drivers");

            migrationBuilder.DropColumn(
                name: "TotalDeliveries",
                table: "Drivers");

            migrationBuilder.AddColumn<int>(
                name: "RouteId",
                table: "Drivers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RouteId",
                table: "Bookings",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Drivers_RouteId",
                table: "Drivers",
                column: "RouteId",
                unique: true,
                filter: "[RouteId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Drivers_Routes_RouteId",
                table: "Drivers",
                column: "RouteId",
                principalTable: "Routes",
                principalColumn: "Id");
        }
    }
}
