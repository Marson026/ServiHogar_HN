using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServiHogar.Infrastructure.Migrations
{
    /// <summary>
    /// Corrige los datos que ya existian en el servidor y luego crea los indices unicos.
    /// Va separada de la migracion anterior porque SQLite reconstruye tablas completas y
    /// EF Core recomienda no mezclar SQL manual con esas reconstrucciones.
    /// </summary>
    public partial class CorreccionDatosEIndicesUnicos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Resenas: guardar el tecnico calificado.
            migrationBuilder.Sql("UPDATE Resenas SET TecnicoId = COALESCE((SELECT TecnicoId FROM Solicitudes WHERE Solicitudes.Id = Resenas.SolicitudId), 0);");
            // Ofertas: deja una sola oferta por tecnico y solicitud (conserva la aceptada o la primera).
            migrationBuilder.Sql(@"DELETE FROM Ofertas WHERE Aceptada = 0 AND EXISTS (
                SELECT 1 FROM Ofertas o2 WHERE o2.SolicitudId = Ofertas.SolicitudId AND o2.TecnicoId = Ofertas.TecnicoId
                AND o2.Id <> Ofertas.Id AND (o2.Aceptada = 1 OR o2.Id < Ofertas.Id));");
            // Categorias: nombres repetidos se renombran para poder crear el indice unico.
            migrationBuilder.Sql("UPDATE Categorias SET Nombre = Nombre || ' (' || Id || ')' WHERE Id NOT IN (SELECT MIN(Id) FROM Categorias GROUP BY Nombre);");
            // Fecha de registro aproximada para usuarios antiguos.
            migrationBuilder.Sql("UPDATE Usuarios SET FechaRegistro = datetime('now') WHERE FechaRegistro = '0001-01-01 00:00:00';");

            // El indice compuesto (SolicitudId, TecnicoId) reemplaza al indice simple por SolicitudId.
            migrationBuilder.DropIndex(
                name: "IX_Ofertas_SolicitudId",
                table: "Ofertas");

            migrationBuilder.CreateIndex(
                name: "IX_Ofertas_SolicitudId_TecnicoId",
                table: "Ofertas",
                columns: new[] { "SolicitudId", "TecnicoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Categorias_Nombre",
                table: "Categorias",
                column: "Nombre",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Ofertas_SolicitudId_TecnicoId",
                table: "Ofertas");

            migrationBuilder.DropIndex(
                name: "IX_Categorias_Nombre",
                table: "Categorias");

            migrationBuilder.CreateIndex(
                name: "IX_Ofertas_SolicitudId",
                table: "Ofertas",
                column: "SolicitudId");
        }
    }
}
