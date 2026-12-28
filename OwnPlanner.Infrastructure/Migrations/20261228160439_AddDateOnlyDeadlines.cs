using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OwnPlanner.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDateOnlyDeadlines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DueAtIsDateOnly",
                table: "TaskItems",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            // Earlier deadlines do not record whether a time was given; exact midnight UTC counts as date-only.
            migrationBuilder.Sql("UPDATE TaskItems SET DueAtIsDateOnly = 1 WHERE DueAt LIKE '% 00:00:00';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DueAtIsDateOnly",
                table: "TaskItems");
        }
    }
}
