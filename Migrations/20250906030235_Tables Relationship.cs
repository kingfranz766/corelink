using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreLink.Migrations
{
    /// <inheritdoc />
    public partial class TablesRelationship : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Inventories_Products_Product_Id",
                table: "Inventories");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Brands_Brand_Id",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Categories_Category_Id",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Stores_Store_Id",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Suppliers_Stores_Store_Id",
                table: "Suppliers");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Stores_Store_Id",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Inventories_Product_Id",
                table: "Inventories");

            migrationBuilder.RenameColumn(
                name: "Username",
                table: "Users",
                newName: "Lastname");

            migrationBuilder.RenameColumn(
                name: "Store_Id",
                table: "Users",
                newName: "StoreId");

            migrationBuilder.RenameColumn(
                name: "Role",
                table: "Users",
                newName: "Firstname");

            migrationBuilder.RenameIndex(
                name: "IX_Users_Store_Id",
                table: "Users",
                newName: "IX_Users_StoreId");

            migrationBuilder.RenameColumn(
                name: "Store_Id",
                table: "Suppliers",
                newName: "StoreId");

            migrationBuilder.RenameIndex(
                name: "IX_Suppliers_Store_Id",
                table: "Suppliers",
                newName: "IX_Suppliers_StoreId");

            migrationBuilder.RenameColumn(
                name: "Unit_Price",
                table: "Products",
                newName: "UnitPrice");

            migrationBuilder.RenameColumn(
                name: "Store_Id",
                table: "Products",
                newName: "StoreId");

            migrationBuilder.RenameColumn(
                name: "Category_Id",
                table: "Products",
                newName: "CategoryId");

            migrationBuilder.RenameColumn(
                name: "Brand_Id",
                table: "Products",
                newName: "BrandId");

            migrationBuilder.RenameIndex(
                name: "IX_Products_Store_Id",
                table: "Products",
                newName: "IX_Products_StoreId");

            migrationBuilder.RenameIndex(
                name: "IX_Products_Category_Id",
                table: "Products",
                newName: "IX_Products_CategoryId");

            migrationBuilder.RenameIndex(
                name: "IX_Products_Brand_Id",
                table: "Products",
                newName: "IX_Products_BrandId");

            migrationBuilder.RenameColumn(
                name: "Quantity_On_Hand",
                table: "Inventories",
                newName: "StoreId");

            migrationBuilder.RenameColumn(
                name: "Product_Id",
                table: "Inventories",
                newName: "QuantityOnHand");

            migrationBuilder.AddColumn<string>(
                name: "Contact",
                table: "Users",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Users",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Stores",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "ProductId",
                table: "Inventories",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Inventories_ProductId",
                table: "Inventories",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Inventories_StoreId",
                table: "Inventories",
                column: "StoreId");

            migrationBuilder.AddForeignKey(
                name: "FK_Inventories_Products_ProductId",
                table: "Inventories",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Inventories_Stores_StoreId",
                table: "Inventories",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Brands_BrandId",
                table: "Products",
                column: "BrandId",
                principalTable: "Brands",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Stores_StoreId",
                table: "Products",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Suppliers_Stores_StoreId",
                table: "Suppliers",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Stores_StoreId",
                table: "Users",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Inventories_Products_ProductId",
                table: "Inventories");

            migrationBuilder.DropForeignKey(
                name: "FK_Inventories_Stores_StoreId",
                table: "Inventories");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Brands_BrandId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Stores_StoreId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Suppliers_Stores_StoreId",
                table: "Suppliers");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Stores_StoreId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Inventories_ProductId",
                table: "Inventories");

            migrationBuilder.DropIndex(
                name: "IX_Inventories_StoreId",
                table: "Inventories");

            migrationBuilder.DropColumn(
                name: "Contact",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "ProductId",
                table: "Inventories");

            migrationBuilder.RenameColumn(
                name: "StoreId",
                table: "Users",
                newName: "Store_Id");

            migrationBuilder.RenameColumn(
                name: "Lastname",
                table: "Users",
                newName: "Username");

            migrationBuilder.RenameColumn(
                name: "Firstname",
                table: "Users",
                newName: "Role");

            migrationBuilder.RenameIndex(
                name: "IX_Users_StoreId",
                table: "Users",
                newName: "IX_Users_Store_Id");

            migrationBuilder.RenameColumn(
                name: "StoreId",
                table: "Suppliers",
                newName: "Store_Id");

            migrationBuilder.RenameIndex(
                name: "IX_Suppliers_StoreId",
                table: "Suppliers",
                newName: "IX_Suppliers_Store_Id");

            migrationBuilder.RenameColumn(
                name: "UnitPrice",
                table: "Products",
                newName: "Unit_Price");

            migrationBuilder.RenameColumn(
                name: "StoreId",
                table: "Products",
                newName: "Store_Id");

            migrationBuilder.RenameColumn(
                name: "CategoryId",
                table: "Products",
                newName: "Category_Id");

            migrationBuilder.RenameColumn(
                name: "BrandId",
                table: "Products",
                newName: "Brand_Id");

            migrationBuilder.RenameIndex(
                name: "IX_Products_StoreId",
                table: "Products",
                newName: "IX_Products_Store_Id");

            migrationBuilder.RenameIndex(
                name: "IX_Products_CategoryId",
                table: "Products",
                newName: "IX_Products_Category_Id");

            migrationBuilder.RenameIndex(
                name: "IX_Products_BrandId",
                table: "Products",
                newName: "IX_Products_Brand_Id");

            migrationBuilder.RenameColumn(
                name: "StoreId",
                table: "Inventories",
                newName: "Quantity_On_Hand");

            migrationBuilder.RenameColumn(
                name: "QuantityOnHand",
                table: "Inventories",
                newName: "Product_Id");

            migrationBuilder.CreateIndex(
                name: "IX_Inventories_Product_Id",
                table: "Inventories",
                column: "Product_Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Inventories_Products_Product_Id",
                table: "Inventories",
                column: "Product_Id",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Brands_Brand_Id",
                table: "Products",
                column: "Brand_Id",
                principalTable: "Brands",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Categories_Category_Id",
                table: "Products",
                column: "Category_Id",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Stores_Store_Id",
                table: "Products",
                column: "Store_Id",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Suppliers_Stores_Store_Id",
                table: "Suppliers",
                column: "Store_Id",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Stores_Store_Id",
                table: "Users",
                column: "Store_Id",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
