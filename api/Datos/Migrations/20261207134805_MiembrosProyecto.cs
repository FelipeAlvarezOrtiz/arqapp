using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArqApp.Datos.Migrations;

/// <inheritdoc />
public partial class _20261207134805_MiembrosProyecto : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "miembro_proyecto",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                proyecto_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                creado_por = table.Column<Guid>(type: "uuid", nullable: false),
                quitado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                quitado_por = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_miembro_proyecto", x => x.id);
                table.ForeignKey(
                    name: "fk_miembro_proyecto_asp_net_users_creado_por",
                    column: x => x.creado_por,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_miembro_proyecto_asp_net_users_quitado_por",
                    column: x => x.quitado_por,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_miembro_proyecto_asp_net_users_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_miembro_proyecto_proyecto_proyecto_id",
                    column: x => x.proyecto_id,
                    principalTable: "proyecto",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_miembro_proyecto_creado_por",
            table: "miembro_proyecto",
            column: "creado_por");

        migrationBuilder.CreateIndex(
            name: "ix_miembro_proyecto_proyecto_id_usuario_id",
            table: "miembro_proyecto",
            columns: new[] { "proyecto_id", "usuario_id" },
            unique: true,
            filter: "quitado_en IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_miembro_proyecto_quitado_por",
            table: "miembro_proyecto",
            column: "quitado_por");

        migrationBuilder.CreateIndex(
            name: "ix_miembro_proyecto_usuario_id",
            table: "miembro_proyecto",
            column: "usuario_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "miembro_proyecto");
    }
}
