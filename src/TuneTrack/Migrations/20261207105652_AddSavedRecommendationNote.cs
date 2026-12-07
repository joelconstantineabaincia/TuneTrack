using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuneTrack.Migrations
{
    /// <inheritdoc />
    public partial class AddSavedRecommendationNote : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "SavedRecommendations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Note",
                table: "SavedRecommendations");
        }
    }
}
