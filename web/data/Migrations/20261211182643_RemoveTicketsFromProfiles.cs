using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace web.data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveTicketsFromProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Tilføjet i hånden (step 33, bevidst afvigelse fra dbcontext.md regel 9): størrelserne er nu S–5XL.
            // XXL hedder 2XL, og XS findes ikke længere, så den bliver til S. Så forbliver alle profiler gyldige.
            migrationBuilder.Sql("""UPDATE "Profiles" SET "ShirtSize" = '2XL' WHERE "ShirtSize" = 'XXL';""");
            migrationBuilder.Sql("""UPDATE "Profiles" SET "ShirtSize" = 'S' WHERE "ShirtSize" = 'XS';""");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Profiles_DrinkTickets",
                table: "Profiles");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Profiles_TivoliSheets",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "DrinkTickets",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "TivoliSheets",
                table: "Profiles");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DrinkTickets",
                table: "Profiles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TivoliSheets",
                table: "Profiles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Profiles_DrinkTickets",
                table: "Profiles",
                sql: "\"DrinkTickets\" BETWEEN 0 AND 50");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Profiles_TivoliSheets",
                table: "Profiles",
                sql: "\"TivoliSheets\" BETWEEN 0 AND 2");

            // Tilføjet i hånden (step 33): tilbage til de gamle størrelser XS–3XL. Hvem der havde XS, kan ikke genskabes.
            migrationBuilder.Sql("""UPDATE "Profiles" SET "ShirtSize" = 'XXL' WHERE "ShirtSize" = '2XL';""");
            migrationBuilder.Sql("""UPDATE "Profiles" SET "ShirtSize" = '3XL' WHERE "ShirtSize" IN ('4XL', '5XL');""");
        }
    }
}
