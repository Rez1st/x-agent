using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace XAgent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPostVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Posts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Version",
                table: "Posts");
        }
    }
}
