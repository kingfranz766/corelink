using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreLink.Migrations
{
    /// <inheritdoc />
    public partial class TokensOnUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordResetExpiry",
                table: "Users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PasswordResetToken",
                table: "Users",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AlterColumn<float>(
                name: "Total",
                table: "PurchaseOrders",
                type: "real",
                nullable: false,
                computedColumnSql: "CASE WHEN [Status] = 'Cancelled' THEN 0 ELSE [Quantity] * [UnitPrice] END",
                stored: true,
                oldClrType: typeof(float),
                oldType: "real",
                oldComputedColumnSql: "[Quantity] * [UnitPrice]",
                oldStored: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PasswordResetExpiry",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PasswordResetToken",
                table: "Users");

            migrationBuilder.AlterColumn<float>(
                name: "Total",
                table: "PurchaseOrders",
                type: "real",
                nullable: false,
                computedColumnSql: "[Quantity] * [UnitPrice]",
                stored: true,
                oldClrType: typeof(float),
                oldType: "real",
                oldComputedColumnSql: "CASE WHEN [Status] = 'Cancelled' THEN 0 ELSE [Quantity] * [UnitPrice] END",
                oldStored: true);
        }
    }
}
