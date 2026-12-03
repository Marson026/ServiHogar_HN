using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServiHogar.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReglasDelServicio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Conformidad",
                table: "Solicitudes",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaConformidad",
                table: "Solicitudes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaFinalizacion",
                table: "Solicitudes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProblemaReportado",
                table: "Solicitudes",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RecordatorioCalificar",
                table: "Solicitudes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RecordatorioEnCamino",
                table: "Solicitudes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RecordatorioOfertas",
                table: "Solicitudes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Vencida",
                table: "Solicitudes",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Motivo",
                table: "HistorialEstados",
                type: "TEXT",
                maxLength: 320,
                nullable: true);

            // Datos que ya existian: los servicios finalizados toman su fecha de finalizacion de la ultima
            // actualizacion, y los recordatorios se marcan como enviados para no llenar de avisos al publicar.
            migrationBuilder.Sql("UPDATE Solicitudes SET FechaFinalizacion = FechaActualizacion WHERE Estado = 'Finalizada';");
            migrationBuilder.Sql("UPDATE Solicitudes SET RecordatorioOfertas = datetime('now'), RecordatorioCalificar = datetime('now'), RecordatorioEnCamino = datetime('now');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Conformidad",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "FechaConformidad",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "FechaFinalizacion",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "ProblemaReportado",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "RecordatorioCalificar",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "RecordatorioEnCamino",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "RecordatorioOfertas",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "Vencida",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "Motivo",
                table: "HistorialEstados");
        }
    }
}
