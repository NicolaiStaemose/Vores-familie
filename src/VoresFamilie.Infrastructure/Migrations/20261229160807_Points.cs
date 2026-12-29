using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoresFamilie.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Points : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CanUndo",
                table: "CleaningTasks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Points",
                table: "CleaningTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PreviousDoneByMemberId",
                table: "CleaningTasks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PreviousDoneOn",
                table: "CleaningTasks",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Points",
                table: "ChecklistItems",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PointEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false),
                    SourceKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedByMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<long>(type: "bigint", nullable: false),
                    IsRevoked = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PointEntries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PointEntries_FamilyId_MemberId",
                table: "PointEntries",
                columns: new[] { "FamilyId", "MemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_PointEntries_FamilyId_SourceKey",
                table: "PointEntries",
                columns: new[] { "FamilyId", "SourceKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PointEntries");

            migrationBuilder.DropColumn(
                name: "CanUndo",
                table: "CleaningTasks");

            migrationBuilder.DropColumn(
                name: "Points",
                table: "CleaningTasks");

            migrationBuilder.DropColumn(
                name: "PreviousDoneByMemberId",
                table: "CleaningTasks");

            migrationBuilder.DropColumn(
                name: "PreviousDoneOn",
                table: "CleaningTasks");

            migrationBuilder.DropColumn(
                name: "Points",
                table: "ChecklistItems");
        }
    }
}
