using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dal.Migrations
{
    /// <inheritdoc />
    public partial class addfavoritelots2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FavoriteLotsEntityUserEntity");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_AspNetUsers_Email",
                table: "AspNetUsers");

            migrationBuilder.AddColumn<DateTime>(
                name: "AddedAt",
                table: "FavoriteLots",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "AspNetUsers",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256);

            migrationBuilder.CreateIndex(
                name: "IX_FavoriteLots_UserId",
                table: "FavoriteLots",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_Email",
                table: "AspNetUsers",
                column: "Email",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_FavoriteLots_AspNetUsers_UserId",
                table: "FavoriteLots",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FavoriteLots_AspNetUsers_UserId",
                table: "FavoriteLots");

            migrationBuilder.DropIndex(
                name: "IX_FavoriteLots_UserId",
                table: "FavoriteLots");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_Email",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "AddedAt",
                table: "FavoriteLots");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "AspNetUsers",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_AspNetUsers_Email",
                table: "AspNetUsers",
                column: "Email");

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
    }
}
