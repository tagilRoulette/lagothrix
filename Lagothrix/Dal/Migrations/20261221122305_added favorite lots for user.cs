using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dal.Migrations
{
    /// <inheritdoc />
    public partial class addedfavoritelotsforuser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "UserEntityId",
                table: "Lots",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Lots_UserEntityId",
                table: "Lots",
                column: "UserEntityId");

            migrationBuilder.AddForeignKey(
                name: "FK_Lots_AspNetUsers_UserEntityId",
                table: "Lots",
                column: "UserEntityId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Lots_AspNetUsers_UserEntityId",
                table: "Lots");

            migrationBuilder.DropIndex(
                name: "IX_Lots_UserEntityId",
                table: "Lots");

            migrationBuilder.DropColumn(
                name: "UserEntityId",
                table: "Lots");
        }
    }
}
