using System.Security.Claims;

namespace UcakBiletSatisi.Services;

// Giriş yapan kullanıcının bilgileri çerezdeki claim'lerden okunur (her istekte DB'ye gitmeden).
public static class KullaniciUzantilari
{
    // Giriş yapmamışsa null. Controller'da: var id = User.KullaniciId();
    public static int? KullaniciId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}

// Rol adları ve politika adları TEK YERDE (yazım hatası "Musteri"/"Müşteri" derleme hatası olsun diye sabit)
public static class Roller
{
    public const string Admin = "Admin";
    public const string Personel = "Personel";
    public const string Musteri = "Musteri";
}

public static class Politikalar
{
    public const string SadeceAdmin = "SadeceAdmin";           // Admin
    public const string YonetimEkibi = "YonetimEkibi";         // Admin + Personel
    public const string MusteriIslemleri = "MusteriIslemleri"; // Musteri
}
