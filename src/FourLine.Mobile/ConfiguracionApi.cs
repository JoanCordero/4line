namespace FourLine.Mobile;

/// <summary>
/// Direccion HTTPS de FourLine.Api que usa el APK.
/// Para probar contra el servidor publicado, reemplazar por su URL HTTPS
/// (Android no permite HTTP sin cifrar por defecto).
/// </summary>
public static class ConfiguracionApi
{
    // 10.0.2.2 es el equipo anfitrion visto desde el emulador de Android.
    public const string UrlApi = "https://10.0.2.2:7052/";
}
