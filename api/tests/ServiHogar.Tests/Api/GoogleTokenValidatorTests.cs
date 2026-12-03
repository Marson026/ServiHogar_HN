using Microsoft.Extensions.Logging.Abstractions;
using ServiHogar.Infrastructure.Servicios;

namespace ServiHogar.Tests.Api;

/// <summary>Un id_token de Google basura o mal formado debe rechazarse (null => 401), nunca romper la API.</summary>
public class GoogleTokenValidatorTests
{
    private static GoogleTokenValidator Crear() => new(
        new GoogleConfiguracion { ClientIds = new[] { "122409666060-obsqtm7i10f005uno1mfn7spgrgb11hm.apps.googleusercontent.com" } },
        NullLogger<GoogleTokenValidator>.Instance);

    [Fact]
    public void ConClientId_EstaConfigurado()
    {
        Assert.True(Crear().EstaConfigurado);
        Assert.False(new GoogleTokenValidator(new GoogleConfiguracion(), NullLogger<GoogleTokenValidator>.Instance).EstaConfigurado);
    }

    [Theory]
    [InlineData("no-es-un-jwt")]
    [InlineData("eyJhbGciOiJSUzI1NiJ9.eyJzdWIiOiIxIn0.firma")]
    [InlineData("a.b.c")]
    [InlineData("%%%.%%%.%%%")]
    public async Task TokenMalFormado_DevuelveNull(string token)
    {
        Assert.Null(await Crear().ValidarAsync(token));
    }
}
