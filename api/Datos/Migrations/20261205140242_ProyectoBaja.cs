using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArqApp.Datos.Migrations;

/// <inheritdoc />
public partial class _20261205140242_ProyectoBaja : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "dado_de_baja_en",
            table: "proyecto",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "dado_de_baja_por",
            table: "proyecto",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "obsolescencia_el",
            table: "proyecto",
            type: "date",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_proyecto_dado_de_baja_por",
            table: "proyecto",
            column: "dado_de_baja_por");

        migrationBuilder.AddForeignKey(
            name: "fk_proyecto_asp_net_users_dado_de_baja_por",
            table: "proyecto",
            column: "dado_de_baja_por",
            principalTable: "AspNetUsers",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_proyecto_asp_net_users_dado_de_baja_por",
            table: "proyecto");

        migrationBuilder.DropIndex(
            name: "ix_proyecto_dado_de_baja_por",
            table: "proyecto");

        migrationBuilder.DropColumn(
            name: "dado_de_baja_en",
            table: "proyecto");

        migrationBuilder.DropColumn(
            name: "dado_de_baja_por",
            table: "proyecto");

        migrationBuilder.DropColumn(
            name: "obsolescencia_el",
            table: "proyecto");
    }
}
