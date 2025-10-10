using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreLink.Migrations
{
    /// <inheritdoc />
    public partial class UpdatePrice_On_Products : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "UnitPrice",
                table: "Products",
                newName: "SellingPrice");

            migrationBuilder.AddColumn<float>(
                name: "CostPrice",
                table: "Products",
                type: "real",
                nullable: false,
                defaultValue: 0f);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CostPrice",
                table: "Products");

            migrationBuilder.RenameColumn(
                name: "SellingPrice",
                table: "Products",
                newName: "UnitPrice");
        }
    }
}
