using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KingsKictchen.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderItemSelections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SelectionsJson",
                table: "OrderItems",
                type: "json",
                maxLength: 255,
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SelectionsJson",
                table: "OrderItems");
        }
    }
}
