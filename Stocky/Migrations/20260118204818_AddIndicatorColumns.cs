using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Stocky.Migrations
{
    /// <inheritdoc />
    public partial class AddIndicatorColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "MacdA",
                table: "Candles",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MacdAhist",
                table: "Candles",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MacdAsignal",
                table: "Candles",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MacdB",
                table: "Candles",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MacdBhist",
                table: "Candles",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MacdBsignal",
                table: "Candles",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Sma200",
                table: "Candles",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Sma50",
                table: "Candles",
                type: "REAL",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MacdA",
                table: "Candles");

            migrationBuilder.DropColumn(
                name: "MacdAhist",
                table: "Candles");

            migrationBuilder.DropColumn(
                name: "MacdAsignal",
                table: "Candles");

            migrationBuilder.DropColumn(
                name: "MacdB",
                table: "Candles");

            migrationBuilder.DropColumn(
                name: "MacdBhist",
                table: "Candles");

            migrationBuilder.DropColumn(
                name: "MacdBsignal",
                table: "Candles");

            migrationBuilder.DropColumn(
                name: "Sma200",
                table: "Candles");

            migrationBuilder.DropColumn(
                name: "Sma50",
                table: "Candles");
        }
    }
}
