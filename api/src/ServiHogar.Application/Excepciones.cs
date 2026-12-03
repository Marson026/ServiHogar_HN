namespace ServiHogar.Application;

// Excepciones de la capa de aplicacion. Los servicios las lanzan y el GlobalExceptionHandler
// de la API las traduce al codigo HTTP correcto. Asi los servicios no dependen de ASP.NET
// y los controladores quedan muy simples (sin try/catch).
//
//   ValidacionException          -> 400 Bad Request   (datos de entrada incorrectos)
//   NoAutorizadoException        -> 401 Unauthorized  (credenciales o token invalidos)
//   AccesoDenegadoException      -> 403 Forbidden     (no tiene permiso sobre ese recurso)
//   NoEncontradoException        -> 404 Not Found
//   ReglaNegocioException        -> 409 Conflict      (definida en el Dominio)
//   ServicioNoDisponibleException-> 503 Service Unavailable (falta configurar Google, etc.)

/// <summary>Clase base: <see cref="Codigo"/> es un texto fijo que la app puede usar para decidir que pantalla mostrar.</summary>
public abstract class AplicacionException : Exception
{
    protected AplicacionException(string mensaje, string? codigo) : base(mensaje)
    {
        Codigo = codigo;
    }

    public string? Codigo { get; }
}

public class ValidacionException : AplicacionException
{
    public ValidacionException(IReadOnlyDictionary<string, string[]> errores)
        : base("Los datos enviados no son validos.", "DatosInvalidos")
    {
        Errores = errores;
    }

    public ValidacionException(string campo, string mensaje)
        : this(new Dictionary<string, string[]> { [campo] = new[] { mensaje } })
    {
    }

    public IReadOnlyDictionary<string, string[]> Errores { get; }

    /// <summary>Lanza la excepcion solo si el diccionario trae errores.</summary>
    public static void LanzarSiHayErrores(IReadOnlyDictionary<string, string[]> errores)
    {
        if (errores.Count > 0) throw new ValidacionException(errores);
    }
}

public class NoAutorizadoException : AplicacionException
{
    public NoAutorizadoException(string mensaje, string? codigo = null) : base(mensaje, codigo) { }
}

public class AccesoDenegadoException : AplicacionException
{
    public AccesoDenegadoException(string mensaje, string? codigo = null) : base(mensaje, codigo) { }
}

public class NoEncontradoException : AplicacionException
{
    public NoEncontradoException(string mensaje) : base(mensaje, "NoEncontrado") { }
}

public class ServicioNoDisponibleException : AplicacionException
{
    public ServicioNoDisponibleException(string mensaje) : base(mensaje, "ServicioNoDisponible") { }
}

/// <summary>Codigos que la app Android reconoce.</summary>
public static class CodigosError
{
    public const string CorreoNoVerificado = "CorreoNoVerificado";
    public const string TecnicoNoVerificado = "TecnicoNoVerificado";
    public const string RefreshTokenInvalido = "RefreshTokenInvalido";
}
