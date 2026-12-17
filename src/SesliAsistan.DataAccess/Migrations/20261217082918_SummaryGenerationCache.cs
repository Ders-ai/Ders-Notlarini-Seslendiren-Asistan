using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SesliAsistan.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class SummaryGenerationCache : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_summaries_OwnerId",
                table: "summaries");

            migrationBuilder.AddColumn<Guid>(
                name: "SectionId",
                table: "summaries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "summaries",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceHash",
                table: "summaries",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_summaries_OwnerId_SectionId_Length_SourceHash",
                table: "summaries",
                columns: new[] { "OwnerId", "SectionId", "Length", "SourceHash" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_summaries_OwnerId_SectionId_Length_SourceHash",
                table: "summaries");

            migrationBuilder.DropColumn(
                name: "SectionId",
                table: "summaries");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "summaries");

            migrationBuilder.DropColumn(
                name: "SourceHash",
                table: "summaries");

            migrationBuilder.CreateIndex(
                name: "IX_summaries_OwnerId",
                table: "summaries",
                column: "OwnerId");
        }
    }
}
