using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Trocado.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRecurrences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "recurrence_id",
                table: "transactions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "recurrence_month",
                table: "transactions",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "recurrences",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    description = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    day_of_month = table.Column<int>(type: "integer", nullable: false),
                    category_id = table.Column<long>(type: "bigint", nullable: false),
                    start_month = table.Column<DateOnly>(type: "date", nullable: false),
                    end_month = table.Column<DateOnly>(type: "date", nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recurrences", x => x.id);
                    table.CheckConstraint("ck_recurrences_day_of_month", "day_of_month BETWEEN 1 AND 31");
                    table.ForeignKey(
                        name: "fk_recurrences_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_transactions_recurrence_id_recurrence_month",
                table: "transactions",
                columns: new[] { "recurrence_id", "recurrence_month" },
                unique: true,
                filter: "recurrence_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_recurrences_category_id",
                table: "recurrences",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_recurrences_user_id",
                table: "recurrences",
                column: "user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_transactions_recurrences_recurrence_id",
                table: "transactions",
                column: "recurrence_id",
                principalTable: "recurrences",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_transactions_recurrences_recurrence_id",
                table: "transactions");

            migrationBuilder.DropTable(
                name: "recurrences");

            migrationBuilder.DropIndex(
                name: "ix_transactions_recurrence_id_recurrence_month",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "recurrence_id",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "recurrence_month",
                table: "transactions");
        }
    }
}
