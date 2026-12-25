using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OwnPlanner.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTaskColors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ClassificationAtCompletion",
                table: "TaskOccurrenceFacts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GoalIdAtCompletion",
                table: "TaskOccurrenceFacts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Classification",
                table: "TaskItems",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ClassificationAtCompletion",
                table: "TaskItems",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GoalIdAtCompletion",
                table: "TaskItems",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClassificationAtCompletion",
                table: "TaskOccurrenceFacts");

            migrationBuilder.DropColumn(
                name: "GoalIdAtCompletion",
                table: "TaskOccurrenceFacts");

            migrationBuilder.DropColumn(
                name: "Classification",
                table: "TaskItems");

            migrationBuilder.DropColumn(
                name: "ClassificationAtCompletion",
                table: "TaskItems");

            migrationBuilder.DropColumn(
                name: "GoalIdAtCompletion",
                table: "TaskItems");
        }
    }
}
