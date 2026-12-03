namespace ServiHogar.Domain;

/// <summary>Calculos geograficos usados para encontrar solicitudes cercanas al tecnico.</summary>
public static class Geo
{
    private const double RadioTierraKm = 6371.0;

    /// <summary>Distancia en kilometros entre dos coordenadas usando la formula de Haversine.</summary>
    public static double DistanciaKm(double lat1, double lng1, double lat2, double lng2)
    {
        var dLat = ARadianes(lat2 - lat1);
        var dLng = ARadianes(lng2 - lng1);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ARadianes(lat1)) * Math.Cos(ARadianes(lat2)) *
                Math.Sin(dLng / 2) * Math.Sin(dLng / 2);

        return RadioTierraKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    public static bool CoordenadasValidas(double? lat, double? lng) =>
        lat is >= -90 and <= 90 && lng is >= -180 and <= 180;

    private static double ARadianes(double grados) => grados * Math.PI / 180.0;
}
