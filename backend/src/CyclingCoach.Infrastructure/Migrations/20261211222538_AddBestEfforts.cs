using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CyclingCoach.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBestEfforts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BestEffortsJson",
                table: "Activities",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BestEffortsJson",
                table: "Activities");
        }
    }
}
