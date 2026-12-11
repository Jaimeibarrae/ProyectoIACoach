using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CyclingCoach.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddNormalizedPower : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "NormalizedPowerWatts",
                table: "Activities",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NormalizedPowerWatts",
                table: "Activities");
        }
    }
}
