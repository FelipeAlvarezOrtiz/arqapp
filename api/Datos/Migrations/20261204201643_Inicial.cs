using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ArqApp.Datos.Migrations;

/// <inheritdoc />
public partial class _20261204201643_Inicial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                normalized_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                concurrency_stamp = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_asp_net_roles", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                nombre = table.Column<string>(type: "text", nullable: false),
                user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                normalized_user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                normalized_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                password_hash = table.Column<string>(type: "text", nullable: true),
                security_stamp = table.Column<string>(type: "text", nullable: true),
                concurrency_stamp = table.Column<string>(type: "text", nullable: true),
                phone_number = table.Column<string>(type: "text", nullable: true),
                phone_number_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                two_factor_enabled = table.Column<bool>(type: "boolean", nullable: false),
                lockout_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                lockout_enabled = table.Column<bool>(type: "boolean", nullable: false),
                access_failed_count = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_asp_net_users", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "proyecto",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                nombre = table.Column<string>(type: "text", nullable: false),
                descripcion = table.Column<string>(type: "text", nullable: true),
                origen = table.Column<string>(type: "text", nullable: false),
                creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                creado_por = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_proyecto", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                role_id = table.Column<Guid>(type: "uuid", nullable: false),
                claim_type = table.Column<string>(type: "text", nullable: true),
                claim_value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_asp_net_role_claims", x => x.id);
                table.ForeignKey(
                    name: "fk_asp_net_role_claims_asp_net_roles_role_id",
                    column: x => x.role_id,
                    principalTable: "AspNetRoles",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                claim_type = table.Column<string>(type: "text", nullable: true),
                claim_value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_asp_net_user_claims", x => x.id);
                table.ForeignKey(
                    name: "fk_asp_net_user_claims_asp_net_users_user_id",
                    column: x => x.user_id,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            columns: table => new
            {
                login_provider = table.Column<string>(type: "text", nullable: false),
                provider_key = table.Column<string>(type: "text", nullable: false),
                provider_display_name = table.Column<string>(type: "text", nullable: true),
                user_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_asp_net_user_logins", x => new { x.login_provider, x.provider_key });
                table.ForeignKey(
                    name: "fk_asp_net_user_logins_asp_net_users_user_id",
                    column: x => x.user_id,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                role_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_asp_net_user_roles", x => new { x.user_id, x.role_id });
                table.ForeignKey(
                    name: "fk_asp_net_user_roles_asp_net_roles_role_id",
                    column: x => x.role_id,
                    principalTable: "AspNetRoles",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_asp_net_user_roles_asp_net_users_user_id",
                    column: x => x.user_id,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                login_provider = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_asp_net_user_tokens", x => new { x.user_id, x.login_provider, x.name });
                table.ForeignKey(
                    name: "fk_asp_net_user_tokens_asp_net_users_user_id",
                    column: x => x.user_id,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "token_mcp",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                nombre = table.Column<string>(type: "text", nullable: false),
                hash = table.Column<string>(type: "text", nullable: false),
                creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expira_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                revocado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_token_mcp", x => x.id);
                table.ForeignKey(
                    name: "fk_token_mcp_asp_net_users_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "deploy",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                proyecto_id = table.Column<Guid>(type: "uuid", nullable: false),
                codigo = table.Column<string>(type: "text", nullable: true),
                nombre = table.Column<string>(type: "text", nullable: false),
                objetivo = table.Column<string>(type: "text", nullable: true),
                estado = table.Column<string>(type: "text", nullable: false),
                fecha = table.Column<DateOnly>(type: "date", nullable: false),
                desplegado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                creado_por = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_deploy", x => x.id);
                table.ForeignKey(
                    name: "fk_deploy_proyecto_proyecto_id",
                    column: x => x.proyecto_id,
                    principalTable: "proyecto",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "pieza",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo = table.Column<string>(type: "text", nullable: false),
                proyecto_dueno_id = table.Column<Guid>(type: "uuid", nullable: false),
                creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pieza", x => x.id);
                table.ForeignKey(
                    name: "fk_pieza_proyecto_proyecto_dueno_id",
                    column: x => x.proyecto_dueno_id,
                    principalTable: "proyecto",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "operacion",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                secuencia = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                deploy_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                grupo_id = table.Column<Guid>(type: "uuid", nullable: false),
                via = table.Column<string>(type: "text", nullable: false),
                tipo = table.Column<string>(type: "text", nullable: false),
                entidad = table.Column<string>(type: "text", nullable: false),
                entidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                antes = table.Column<string>(type: "jsonb", nullable: true),
                despues = table.Column<string>(type: "jsonb", nullable: true),
                deshecha = table.Column<bool>(type: "boolean", nullable: false),
                creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_operacion", x => x.id);
                table.ForeignKey(
                    name: "fk_operacion_asp_net_users_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_operacion_deploy_deploy_id",
                    column: x => x.deploy_id,
                    principalTable: "deploy",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "componente",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                deploy_id = table.Column<Guid>(type: "uuid", nullable: false),
                pieza_id = table.Column<Guid>(type: "uuid", nullable: false),
                base_id = table.Column<Guid>(type: "uuid", nullable: true),
                parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                tipo = table.Column<string>(type: "text", nullable: false),
                nombre = table.Column<string>(type: "text", nullable: false),
                descripcion = table.Column<string>(type: "text", nullable: true),
                estado_cambio = table.Column<string>(type: "text", nullable: false),
                props = table.Column<string>(type: "jsonb", nullable: false),
                asignado_a = table.Column<Guid>(type: "uuid", nullable: true),
                orden = table.Column<int>(type: "integer", nullable: false),
                creado_por = table.Column<Guid>(type: "uuid", nullable: false),
                modificado_por = table.Column<Guid>(type: "uuid", nullable: false),
                modificado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_componente", x => x.id);
                table.ForeignKey(
                    name: "fk_componente_asp_net_users_asignado_a",
                    column: x => x.asignado_a,
                    principalTable: "AspNetUsers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_componente_componente_base_id",
                    column: x => x.base_id,
                    principalTable: "componente",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_componente_componente_parent_id",
                    column: x => x.parent_id,
                    principalTable: "componente",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_componente_deploy_deploy_id",
                    column: x => x.deploy_id,
                    principalTable: "deploy",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_componente_pieza_pieza_id",
                    column: x => x.pieza_id,
                    principalTable: "pieza",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "relacion",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                deploy_id = table.Column<Guid>(type: "uuid", nullable: false),
                origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                destino_id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo = table.Column<string>(type: "text", nullable: false),
                orden = table.Column<int>(type: "integer", nullable: true),
                props = table.Column<string>(type: "jsonb", nullable: false),
                estado_cambio = table.Column<string>(type: "text", nullable: false),
                creado_por = table.Column<Guid>(type: "uuid", nullable: false),
                modificado_por = table.Column<Guid>(type: "uuid", nullable: false),
                modificado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_relacion", x => x.id);
                table.ForeignKey(
                    name: "fk_relacion_componente_destino_id",
                    column: x => x.destino_id,
                    principalTable: "componente",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_relacion_componente_origen_id",
                    column: x => x.origen_id,
                    principalTable: "componente",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_relacion_deploy_deploy_id",
                    column: x => x.deploy_id,
                    principalTable: "deploy",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "vista",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                deploy_id = table.Column<Guid>(type: "uuid", nullable: false),
                componente_id = table.Column<Guid>(type: "uuid", nullable: true),
                layout = table.Column<string>(type: "jsonb", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vista", x => x.id);
                table.ForeignKey(
                    name: "fk_vista_componente_componente_id",
                    column: x => x.componente_id,
                    principalTable: "componente",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_vista_deploy_deploy_id",
                    column: x => x.deploy_id,
                    principalTable: "deploy",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_asp_net_role_claims_role_id",
            table: "AspNetRoleClaims",
            column: "role_id");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "AspNetRoles",
            column: "normalized_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_asp_net_user_claims_user_id",
            table: "AspNetUserClaims",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_asp_net_user_logins_user_id",
            table: "AspNetUserLogins",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_asp_net_user_roles_role_id",
            table: "AspNetUserRoles",
            column: "role_id");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "normalized_email");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "normalized_user_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_componente_asignado_a",
            table: "componente",
            column: "asignado_a");

        migrationBuilder.CreateIndex(
            name: "ix_componente_base_id",
            table: "componente",
            column: "base_id");

        migrationBuilder.CreateIndex(
            name: "ix_componente_deploy_id",
            table: "componente",
            column: "deploy_id");

        migrationBuilder.CreateIndex(
            name: "ix_componente_parent_id",
            table: "componente",
            column: "parent_id");

        migrationBuilder.CreateIndex(
            name: "ix_componente_pieza_id",
            table: "componente",
            column: "pieza_id");

        migrationBuilder.CreateIndex(
            name: "ix_deploy_codigo",
            table: "deploy",
            column: "codigo",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_deploy_proyecto_id",
            table: "deploy",
            column: "proyecto_id");

        migrationBuilder.CreateIndex(
            name: "ix_operacion_deploy_id_usuario_id_secuencia",
            table: "operacion",
            columns: new[] { "deploy_id", "usuario_id", "secuencia" });

        migrationBuilder.CreateIndex(
            name: "ix_operacion_usuario_id",
            table: "operacion",
            column: "usuario_id");

        migrationBuilder.CreateIndex(
            name: "ix_pieza_proyecto_dueno_id",
            table: "pieza",
            column: "proyecto_dueno_id");

        migrationBuilder.CreateIndex(
            name: "ix_relacion_deploy_id",
            table: "relacion",
            column: "deploy_id");

        migrationBuilder.CreateIndex(
            name: "ix_relacion_destino_id",
            table: "relacion",
            column: "destino_id");

        migrationBuilder.CreateIndex(
            name: "ix_relacion_origen_id",
            table: "relacion",
            column: "origen_id");

        migrationBuilder.CreateIndex(
            name: "ix_token_mcp_usuario_id",
            table: "token_mcp",
            column: "usuario_id");

        migrationBuilder.CreateIndex(
            name: "ix_vista_componente_id",
            table: "vista",
            column: "componente_id");

        migrationBuilder.CreateIndex(
            name: "ix_vista_deploy_id",
            table: "vista",
            column: "deploy_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AspNetRoleClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens");

        migrationBuilder.DropTable(
            name: "operacion");

        migrationBuilder.DropTable(
            name: "relacion");

        migrationBuilder.DropTable(
            name: "token_mcp");

        migrationBuilder.DropTable(
            name: "vista");

        migrationBuilder.DropTable(
            name: "AspNetRoles");

        migrationBuilder.DropTable(
            name: "componente");

        migrationBuilder.DropTable(
            name: "AspNetUsers");

        migrationBuilder.DropTable(
            name: "deploy");

        migrationBuilder.DropTable(
            name: "pieza");

        migrationBuilder.DropTable(
            name: "proyecto");
    }
}
