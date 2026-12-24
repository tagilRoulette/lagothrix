using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dal.Migrations
{
    /// <inheritdoc />
    public partial class addfavoritelots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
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

            migrationBuilder.CreateTable(
                name: "FavoriteLots",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    LotId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FavoriteLots", x => new { x.LotId, x.UserId });
                    table.ForeignKey(
                        name: "FK_FavoriteLots_Lots_LotId",
                        column: x => x.LotId,
                        principalTable: "Lots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FavoriteLotsEntityUserEntity",
                columns: table => new
                {
                    UsersId = table.Column<Guid>(type: "uuid", nullable: false),
                    FavoriteLotsLotId = table.Column<Guid>(type: "uuid", nullable: false),
                    FavoriteLotsUserId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FavoriteLotsEntityUserEntity", x => new { x.UsersId, x.FavoriteLotsLotId, x.FavoriteLotsUserId });
                    table.ForeignKey(
                        name: "FK_FavoriteLotsEntityUserEntity_AspNetUsers_UsersId",
                        column: x => x.UsersId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FavoriteLotsEntityUserEntity_FavoriteLots_FavoriteLotsLotId~",
                        columns: x => new { x.FavoriteLotsLotId, x.FavoriteLotsUserId },
                        principalTable: "FavoriteLots",
                        principalColumns: new[] { "LotId", "UserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FavoriteLotsEntityUserEntity_FavoriteLotsLotId_FavoriteLots~",
                table: "FavoriteLotsEntityUserEntity",
                columns: new[] { "FavoriteLotsLotId", "FavoriteLotsUserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FavoriteLotsEntityUserEntity");

            migrationBuilder.DropTable(
                name: "FavoriteLots");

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
    }
}
