namespace ArqApp.Negocio.Comun;

public static class Calendario
{
    private static readonly TimeZoneInfo Santiago = TimeZoneInfo.FindSystemTimeZoneById("America/Santiago");

    /// El día de calendario de hoy en Chile.
    public static DateOnly Hoy(TimeProvider reloj) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Santiago).DateTime);
}
