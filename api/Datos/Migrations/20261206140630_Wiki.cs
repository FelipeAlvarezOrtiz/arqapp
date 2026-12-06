using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArqApp.Datos.Migrations;

/// <inheritdoc />
public partial class _20261206140630_Wiki : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "pagina_wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                slug = table.Column<string>(type: "text", nullable: false),
                titulo = table.Column<string>(type: "text", nullable: false),
                orden = table.Column<int>(type: "integer", nullable: false),
                vigente = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pagina_wiki", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "pagina_wiki_version",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                pagina_id = table.Column<Guid>(type: "uuid", nullable: false),
                numero = table.Column<int>(type: "integer", nullable: false),
                contenido = table.Column<string>(type: "text", nullable: false),
                creado_por = table.Column<Guid>(type: "uuid", nullable: true),
                creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pagina_wiki_version", x => x.id);
                table.ForeignKey(
                    name: "fk_pagina_wiki_version_asp_net_users_creado_por",
                    column: x => x.creado_por,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_pagina_wiki_version_pagina_wiki_pagina_id",
                    column: x => x.pagina_id,
                    principalTable: "pagina_wiki",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_pagina_wiki_slug",
            table: "pagina_wiki",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_pagina_wiki_version_creado_por",
            table: "pagina_wiki_version",
            column: "creado_por");

        migrationBuilder.CreateIndex(
            name: "ix_pagina_wiki_version_pagina_id_numero",
            table: "pagina_wiki_version",
            columns: new[] { "pagina_id", "numero" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "pagina_wiki_version");

        migrationBuilder.DropTable(
            name: "pagina_wiki");
    }
}
