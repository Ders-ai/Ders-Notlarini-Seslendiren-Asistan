using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SesliAsistan.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class Hafta5_FlashcardsAndQuizzes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SectionId",
                table: "quizzes",
                type: "uuid",
                nullable: true);

            // Var olan testler "Pending" ile başlar; boş değer QuizStatus enum'una dönüştürülemez.
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "quizzes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pending");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SectionId",
                table: "quizzes");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "quizzes");
        }
    }
}
