using ServiHogar.Domain;

namespace ServiHogar.Application;

public sealed record ContenidoArchivo(Stream Contenido, string ContentType, string NombreArchivo);

/// <summary>
/// Guarda y entrega archivos (fotos del problema, evidencias y documentos del tecnico).
/// Seguridad:
///  - Se valida tamano (5 MB) y tipo.
///  - Se revisan los primeros bytes del archivo ("firma") para confirmar que de verdad es una imagen,
///    porque el Content-Type lo manda el cliente y se puede falsificar.
///  - El nombre en disco es aleatorio; nunca se usa el nombre que manda el cliente.
///  - Al descargar se revisa que el usuario tenga permiso sobre ese archivo.
/// </summary>
public class ArchivoService
{
    private readonly IArchivoRepository _archivos;
    private readonly IAlmacenamientoArchivos _almacenamiento;
    private readonly TimeProvider _reloj;

    public ArchivoService(IArchivoRepository archivos, IAlmacenamientoArchivos almacenamiento, TimeProvider reloj)
    {
        _archivos = archivos;
        _almacenamiento = almacenamiento;
        _reloj = reloj;
    }

    /// <summary>Valida todas las imagenes antes de guardar ninguna (asi no quedan archivos a medias).</summary>
    public static void ValidarImagenes(string campo, IReadOnlyList<ArchivoEntrada> imagenes)
    {
        for (var i = 0; i < imagenes.Count; i++)
        {
            var imagen = imagenes[i];
            var nombreCampo = imagenes.Count == 1 ? campo : $"{campo}[{i}]";
            ValidacionException.LanzarSiHayErrores(
                SolicitudReglas.ValidarArchivo(nombreCampo, imagen.ContentType, imagen.TamanoBytes));

            using var stream = imagen.AbrirLectura();
            if (DetectarTipoImagen(stream) is null)
                throw new ValidacionException(nombreCampo, "El archivo no es una imagen JPG, PNG o WEBP valida.");
        }
    }

    /// <summary>Guarda la imagen en disco y devuelve la entidad Archivo (sin guardar todavia en la BD).</summary>
    public async Task<Archivo> GuardarImagenAsync(
        ArchivoEntrada imagen, string tipo, int propietarioId, string carpeta, CancellationToken ct = default)
    {
        await using var original = imagen.AbrirLectura();
        Stream stream = original;
        if (!original.CanSeek)
        {
            // Se copia a memoria para poder leer la firma y luego volver al inicio.
            var copia = new MemoryStream();
            await original.CopyToAsync(copia, ct);
            stream = copia;
        }

        stream.Position = 0;
        var (contentType, extension) = DetectarTipoImagen(stream)
            ?? throw new ValidacionException(tipo, "El archivo no es una imagen valida.");

        stream.Position = 0;
        var ruta = await _almacenamiento.GuardarAsync(stream, extension, carpeta, ct);

        return new Archivo
        {
            Tipo = tipo,
            NombreOriginal = Path.GetFileName(imagen.NombreOriginal),
            ContentType = contentType,
            TamanoBytes = imagen.TamanoBytes,
            RutaRelativa = ruta,
            FechaSubida = _reloj.GetUtcNow().UtcDateTime,
            PropietarioId = propietarioId
        };
    }

    public async Task<ContenidoArchivo> ObtenerAsync(int id, UsuarioActual usuario, CancellationToken ct = default)
    {
        var archivo = await _archivos.ObtenerPorIdAsync(id, ct)
            ?? throw new NoEncontradoException("Archivo no encontrado.");

        if (!PuedeVer(archivo, usuario))
            throw new AccesoDenegadoException("No tienes permiso para ver este archivo.");

        var contenido = await _almacenamiento.AbrirAsync(archivo.RutaRelativa, ct)
            ?? throw new NoEncontradoException("El archivo ya no existe en el servidor.");

        return new ContenidoArchivo(contenido, archivo.ContentType, archivo.NombreOriginal);
    }

    public static bool PuedeVer(Archivo archivo, UsuarioActual usuario)
    {
        if (usuario.EsAdmin || archivo.PropietarioId == usuario.Id)
            return true;

        // Fotos de perfil: las ve cualquier usuario con sesion (aparecen en ofertas, chat y perfil publico).
        if (archivo.Tipo == TiposArchivo.FotoPerfil)
            return true;

        // Documentos del tecnico: solo el mismo tecnico y el administrador.
        if (TiposArchivo.EsDocumentoTecnico(archivo.Tipo) || archivo.Solicitud is null)
            return false;

        var solicitud = archivo.Solicitud;
        if (solicitud.EsDelCliente(usuario.Id) || solicitud.EsDelTecnico(usuario.Id))
            return true;

        // Los tecnicos pueden ver las fotos del problema de solicitudes pendientes para poder cotizar.
        return usuario.EsTecnico &&
               archivo.Tipo == TiposArchivo.FotoProblema &&
               solicitud.Estado == EstadosSolicitud.Pendiente;
    }

    /// <summary>Revisa la "firma" (magic bytes) del archivo. Devuelve null si no es JPG, PNG ni WEBP.</summary>
    public static (string ContentType, string Extension)? DetectarTipoImagen(Stream stream)
    {
        var cabecera = new byte[12];
        var leidos = 0;
        while (leidos < cabecera.Length)
        {
            var n = stream.Read(cabecera, leidos, cabecera.Length - leidos);
            if (n == 0) break;
            leidos += n;
        }

        if (leidos >= 3 && cabecera[0] == 0xFF && cabecera[1] == 0xD8 && cabecera[2] == 0xFF)
            return ("image/jpeg", ".jpg");

        if (leidos >= 8 && cabecera[0] == 0x89 && cabecera[1] == 0x50 && cabecera[2] == 0x4E && cabecera[3] == 0x47)
            return ("image/png", ".png");

        if (leidos >= 12 && cabecera[0] == 'R' && cabecera[1] == 'I' && cabecera[2] == 'F' && cabecera[3] == 'F' &&
            cabecera[8] == 'W' && cabecera[9] == 'E' && cabecera[10] == 'B' && cabecera[11] == 'P')
            return ("image/webp", ".webp");

        return null;
    }
}
