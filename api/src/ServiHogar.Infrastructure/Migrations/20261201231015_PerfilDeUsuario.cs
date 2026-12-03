using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServiHogar.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PerfilDeUsuario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Avatar",
                table: "Usuarios",
                type: "TEXT",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Direccion",
                table: "Usuarios",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Disponible",
                table: "Usuarios",
                type: "INTEGER",
                nullable: false,
                defaultValue: true); // los usuarios existentes quedan disponibles

            migrationBuilder.AddColumn<string>(
                name: "Especialidad",
                table: "Usuarios",
                type: "TEXT",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FotoPerfilId",
                table: "Usuarios",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SobreMi",
                table: "Usuarios",
                type: "TEXT",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Telefono",
                table: "Usuarios",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NotasTecnico",
                table: "Solicitudes",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            // Las cuentas eliminadas no deben aparecer como disponibles.
            migrationBuilder.Sql("UPDATE Usuarios SET Disponible = 0 WHERE Eliminado = 1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Avatar",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "Direccion",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "Disponible",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "Especialidad",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "FotoPerfilId",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "SobreMi",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "Telefono",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "NotasTecnico",
                table: "Solicitudes");
        }
    }
}
