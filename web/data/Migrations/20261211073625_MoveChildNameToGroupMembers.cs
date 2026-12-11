using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace web.data.Migrations
{
    /// <inheritdoc />
    public partial class MoveChildNameToGroupMembers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChildName",
                table: "GroupMembers",
                type: "TEXT",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            // Tilføjet i hånden (step 27, bevidst afvigelse fra dbcontext.md regel 9): barnets navn fra profilen kopieres
            // til alle brugerens medlemskaber, før kolonnen på profilen fjernes, så intet går tabt.
            migrationBuilder.Sql(
                "UPDATE \"GroupMembers\" SET \"ChildName\" = COALESCE((SELECT \"Profiles\".\"ChildName\" FROM \"Profiles\" " +
                "WHERE \"Profiles\".\"UserId\" = \"GroupMembers\".\"UserId\"), '');");

            migrationBuilder.DropColumn(
                name: "ChildName",
                table: "Profiles");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChildName",
                table: "Profiles",
                type: "TEXT",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            // Tilføjet i hånden (step 27): det første barn med navn (efter gruppenavn) kopieres tilbage til profilen.
            migrationBuilder.Sql(
                "UPDATE \"Profiles\" SET \"ChildName\" = COALESCE((SELECT \"m\".\"ChildName\" FROM \"GroupMembers\" AS \"m\" " +
                "JOIN \"Groups\" AS \"g\" ON \"g\".\"Id\" = \"m\".\"GroupId\" " +
                "WHERE \"m\".\"UserId\" = \"Profiles\".\"UserId\" AND \"m\".\"ChildName\" <> '' " +
                "ORDER BY \"g\".\"Name\" LIMIT 1), '');");

            migrationBuilder.DropColumn(
                name: "ChildName",
                table: "GroupMembers");
        }
    }
}
