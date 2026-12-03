using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServiHogar.Infrastructure.Migrations
{
    /// <summary>
    /// Antes las fotos se guardaban en Base64 dentro de Solicitudes (FotoBase64 y FotoEvidenciaBase64).
    /// La siguiente migracion elimina esas columnas, asi que ANTES se copian a una tabla temporal
    /// "FotosLegado". Al iniciar la API, DatosIniciales.MigrarFotosAntiguasAsync convierte cada foto
    /// en un archivo + registro en la tabla Archivos y vacia FotosLegado. Asi no se pierde ninguna foto.
    /// </summary>
    public partial class PreservarFotosAntiguas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"CREATE TABLE IF NOT EXISTS FotosLegado (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                SolicitudId INTEGER NOT NULL,
                Tipo TEXT NOT NULL,
                Base64 TEXT NOT NULL);");

            migrationBuilder.Sql(@"INSERT INTO FotosLegado (SolicitudId, Tipo, Base64)
                SELECT Id, 'FotoProblema', FotoBase64 FROM Solicitudes
                WHERE FotoBase64 IS NOT NULL AND length(trim(FotoBase64)) > 0;");

            migrationBuilder.Sql(@"INSERT INTO FotosLegado (SolicitudId, Tipo, Base64)
                SELECT Id, 'Evidencia', FotoEvidenciaBase64 FROM Solicitudes
                WHERE FotoEvidenciaBase64 IS NOT NULL AND length(trim(FotoEvidenciaBase64)) > 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE IF EXISTS FotosLegado;");
        }
    }
}
