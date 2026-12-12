using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SesliAsistan.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class Hafta7_FlashcardCorrections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "flashcard_corrections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FlashcardId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    OldFront = table.Column<string>(type: "text", nullable: false),
                    OldBack = table.Column<string>(type: "text", nullable: false),
                    NewFront = table.Column<string>(type: "text", nullable: false),
                    NewBack = table.Column<string>(type: "text", nullable: false),
                    WasFlagged = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_flashcard_corrections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_flashcard_corrections_flashcards_FlashcardId",
                        column: x => x.FlashcardId,
                        principalTable: "flashcards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_flashcard_corrections_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_flashcard_corrections_CreatedAt",
                table: "flashcard_corrections",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_flashcard_corrections_FlashcardId",
                table: "flashcard_corrections",
                column: "FlashcardId");

            migrationBuilder.CreateIndex(
                name: "IX_flashcard_corrections_UserId",
                table: "flashcard_corrections",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "flashcard_corrections");
        }
    }
}
