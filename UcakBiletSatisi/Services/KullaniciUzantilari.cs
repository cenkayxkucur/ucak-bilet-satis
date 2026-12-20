using System.Security.Claims;

namespace UcakBiletSatisi.Services;

// Giriş yapan kullanıcının bilgileri çerezdeki claim'lerden okunur (claim'ler girişte yazılır: HesapController.OturumAc).
public static class KullaniciUzantilari
{
    // Giriş yapmamışsa null. Controller'da: var id = User.KullaniciId();
    public static int? KullaniciId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}

// Rol ve politika adları sabit: "Musteri" yerine "Müşteri" gibi bir yazım hatası çalışma zamanında sessizce
// yetkisizlik değil, derleme hatası olur. Rol adları roller tablosundaki değerlerle aynıdır (02_seed.sql).
public static class Roller
{
    public const string Admin = "Admin";
    public const string Personel = "Personel";
    public const string Musteri = "Musteri";
}

// Politikaların hangi rolleri kapsadığı Program.cs'te tanımlanır (AddAuthorizationBuilder)
public static class Politikalar
{
    public const string SadeceAdmin = "SadeceAdmin";           // Admin
    public const string YonetimEkibi = "YonetimEkibi";         // Admin + Personel
    public const string MusteriIslemleri = "MusteriIslemleri"; // Musteri
}
