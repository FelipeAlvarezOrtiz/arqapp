using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArqApp.Datos.Migrations;

/// <inheritdoc />
public partial class _20261207154609_VistaUnica : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_vista_deploy_id",
            table: "vista");

        migrationBuilder.CreateIndex(
            name: "ix_vista_deploy_id_componente_id",
            table: "vista",
            columns: new[] { "deploy_id", "componente_id" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_vista_deploy_id_componente_id",
            table: "vista");

        migrationBuilder.CreateIndex(
            name: "ix_vista_deploy_id",
            table: "vista",
            column: "deploy_id");
    }
}
