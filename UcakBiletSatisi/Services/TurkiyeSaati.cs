namespace UcakBiletSatisi.Services;

// Veritabanındaki tüm zamanlar timestamptz (bir AN, UTC olarak okunur/yazılır).
// Kullanıcı ise Türkiye saatiyle görür ve girer. Çeviri SADECE bu sınıfta yapılır
// (Ders 2.2 kararı: tek tip zaman, gösterimde Türkiye saati).
public static class TurkiyeSaati
{
    // IANA kimliği; .NET 6+ Windows'ta da çalışır. Bulunamazsa Windows'un kendi kimliği.
    private static readonly TimeZoneInfo Bolge =
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Istanbul", out var tz)
            ? tz
            : TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");

    // DB'den gelen UTC an → ekranda gösterilecek Türkiye saati
    public static DateTime UtcdenTurkiyeye(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Bolge);

    // Formdan gelen Türkiye saati (datetime-local, saat dilimi bilgisi yok) → DB'ye yazılacak UTC an.
    // Npgsql timestamptz'ye sadece Kind=Utc DateTime yazar; ConvertTimeToUtc bunu üretir.
    public static DateTime TurkiyedenUtcye(DateTime yerel) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(yerel, DateTimeKind.Unspecified), Bolge);

    // View'larda kısa kullanım: @ucus.KalkisZamani.TrSaat()
    public static string TrSaat(this DateTime utc, string bicim = "dd.MM.yyyy HH:mm") =>
        UtcdenTurkiyeye(utc).ToString(bicim);
}
