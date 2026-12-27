using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgendaFotografo.Infra.Data.Migrations
{
    /// <inheritdoc />
    public partial class BloqueioAcesso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ASN_CONFERIDA_EM",
                table: "ASSINATURAS",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ASN_ESTORNADA",
                table: "ASSINATURAS",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ASS_TESTE_USADO",
                table: "ASSINANTES",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ASS_ULTIMO_AVISO",
                table: "ASSINANTES",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ASN_CONFERIDA_EM",
                table: "ASSINATURAS");

            migrationBuilder.DropColumn(
                name: "ASN_ESTORNADA",
                table: "ASSINATURAS");

            migrationBuilder.DropColumn(
                name: "ASS_TESTE_USADO",
                table: "ASSINANTES");

            migrationBuilder.DropColumn(
                name: "ASS_ULTIMO_AVISO",
                table: "ASSINANTES");
        }
    }
}
