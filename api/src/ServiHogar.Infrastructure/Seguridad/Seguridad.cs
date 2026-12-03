using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Infrastructure.Seguridad;

/// <summary>Configuracion del JWT. La clave sale de la variable de entorno Jwt__Key (nunca del codigo).</summary>
public sealed class JwtConfiguracion
{
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "servihogar.hn";
    public string Audience { get; set; } = "servihogar.hn";
}

/// <summary>Hash de contrasenas con bcrypt (factor de trabajo 11: cada hash tarda ~100 ms a proposito).</summary>
public sealed class BCryptPasswordHasher : IPasswordHasher
{
    private const int FactorTrabajo = 11;

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, FactorTrabajo);

    public bool Verificar(string password, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false; // hash guardado con formato invalido
        }
    }
}

/// <summary>Genera el access token JWT, refresh tokens, codigos y hashes SHA-256.</summary>
public sealed class JwtTokenService : ITokenService
{
    // Sin 0/O ni 1/I/L para que la clave temporal sea facil de leer y escribir.
    private const string AlfabetoClave = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    private readonly JwtConfiguracion _jwt;
    private readonly ConfiguracionAuth _auth;
    private readonly TimeProvider _reloj;

    public JwtTokenService(JwtConfiguracion jwt, ConfiguracionAuth auth, TimeProvider reloj)
    {
        _jwt = jwt;
        _auth = auth;
        _reloj = reloj;
    }

    public TokenAcceso GenerarAccessToken(Usuario usuario)
    {
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        var expiracion = ahora.AddMinutes(_auth.AccessTokenMinutos);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.Nombre),
            new(ClaimTypes.Email, usuario.Correo),
            new(ClaimTypes.Role, usuario.Rol)
        };

        var credenciales = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key)), SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            notBefore: ahora,
            expires: expiracion,
            signingCredentials: credenciales);

        return new TokenAcceso(new JwtSecurityTokenHandler().WriteToken(token), expiracion);
    }

    public string GenerarTokenAleatorio() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    public string GenerarCodigoNumerico(int digitos) =>
        RandomNumberGenerator.GetInt32(0, (int)Math.Pow(10, digitos)).ToString($"D{digitos}");

    public string GenerarClaveTemporal(int longitud) =>
        RandomNumberGenerator.GetString(AlfabetoClave, longitud);

    public string CalcularHash(string valor) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(valor)));
}
