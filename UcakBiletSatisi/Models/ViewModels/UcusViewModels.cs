using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace UcakBiletSatisi.Models.ViewModels;

// Yönetim listesindeki bir satır (projeksiyon hedefi)
public record UcusSatiri(int Id, string UcusKodu, string Havayolu, string KalkisSehir, string VarisSehir,
                         DateTime KalkisZamani, string UcakTipi, int KoltukSayisi, int SatilanBilet);

// Herkese açık arama sonucu, uçuş detayı ve koltuk sayfasının üst bilgisi (UcusController.OzetSorgu doldurur)
public record UcusOzet(int Id, string UcusKodu, string Havayolu, string IataKodu,
                       string KalkisSehir, string VarisSehir, DateTime KalkisZamani, DateTime VarisZamani,
                       string UcakTipi, decimal? BusinessFiyat, decimal? EconomyFiyat,
                       int BosBusiness, int BosEconomy)
{
    public TimeSpan Sure => VarisZamani - KalkisZamani;
    public string SureMetni => $"{(int)Sure.TotalHours} sa {Sure.Minutes:00} dk";
    public decimal? EnDusukFiyat => new[] { EconomyFiyat, BusinessFiyat }.Where(f => f is not null).Min();
    public int BosKoltuk => BosBusiness + BosEconomy;
    public bool Gecmis => KalkisZamani <= DateTime.UtcNow;
}

// Ana sayfa arama formu (GET parametreleri). Hepsi isteğe bağlı: boşsa o filtre uygulanmaz.
public class UcusAramaViewModel
{
    public string? Kalkis { get; set; }
    public string? Varis { get; set; }
    public DateOnly? Tarih { get; set; }                       // Türkiye takvimine göre gün
    public string Siralama { get; set; } = "kalkis";           // kalkis | fiyat | sure
}

// Personel/Admin: bir uçuşun yolcu listesi satırı
public record YolcuSatiri(int BiletId, string BiletNo, string YolcuAdSoyad, string Koltuk, string Sinif,
                          string SatinAlanEmail, decimal OdenenFiyat, DateTime SatinAlmaTarihi);

// Uçuş ekleme/güncelleme formu. Id YOK (adresten gelir → overposting yok).
public class UcusFormViewModel : IValidatableObject
{
    [Display(Name = "Havayolu")]
    [Range(1, int.MaxValue, ErrorMessage = "{0} seçilmelidir.")]
    public int HavayoluId { get; set; }

    [Display(Name = "Uçak tipi")]
    [Range(1, int.MaxValue, ErrorMessage = "{0} seçilmelidir.")]
    public int UcakTipiId { get; set; }

    [Display(Name = "Uçuş kodu")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [RegularExpression("^[A-Za-z0-9]{2}[0-9]{1,4}$", ErrorMessage = "{0} 2 karakter + 1-4 rakam olmalıdır (ör. TK2124).")]
    public string UcusKodu { get; set; } = "";

    [Display(Name = "Kalkış şehri")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [StringLength(50, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    public string KalkisSehir { get; set; } = "";

    [Display(Name = "Varış şehri")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [StringLength(50, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    public string VarisSehir { get; set; } = "";

    // Türkiye saatiyle girilir (input type="datetime-local"); controller UTC'ye çevirir.
    [Display(Name = "Kalkış (Türkiye saati)")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    public DateTime? KalkisZamani { get; set; }

    [Display(Name = "Varış (Türkiye saati)")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    public DateTime? VarisZamani { get; set; }

    // Fiyatlar TAM SAYI TL olarak girilir (DB numeric(10,2) tutar).
    // Neden: tr-TR'de ondalık ayırıcı virgül; tarayıcı doğrulaması (jQuery Validation) nokta bekler.
    // Kuruşlu girişte iki taraf birbirini tutmaz → kuruş girişini bilerek kaldırdık.
    [Display(Name = "Business fiyatı (TL)")]
    [Range(0, 1_000_000, ErrorMessage = "{0} {1} ile {2} arasında olmalıdır.")]
    public int? BusinessFiyat { get; set; }

    [Display(Name = "Economy fiyatı (TL)")]
    [Range(0, 1_000_000, ErrorMessage = "{0} {1} ile {2} arasında olmalıdır.")]
    public int? EconomyFiyat { get; set; }

    // Sunucunun doldurduğu açılır liste seçenekleri: formdan bağlanmaz, doğrulanmaz.
    [BindNever, ValidateNever] public List<SelectListItem> Havayollari { get; set; } = [];
    [BindNever, ValidateNever] public List<SelectListItem> UcakTipleri { get; set; } = [];
    [BindNever, ValidateNever] public List<string> Sehirler { get; set; } = [];

    // Bilet satılmış uçuşta uçak tipi değiştirilemez (bilgi amaçlı; asıl kural DB'de: RESTRICT)
    [BindNever] public bool BiletVar { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        // DB'deki ck_ucuslar_sehir'in karşılığı; ama Türkçe büyük/küçük harf duyarsız ("izmir" = "İzmir")
        if (string.Compare(KalkisSehir.Trim(), VarisSehir.Trim(), tr, CompareOptions.IgnoreCase) == 0)
            yield return new ValidationResult("Kalkış ve varış şehri aynı olamaz.", [nameof(VarisSehir)]);

        // DB'deki ck_ucuslar_zaman'ın karşılığı
        if (KalkisZamani is not null && VarisZamani is not null && VarisZamani <= KalkisZamani)
            yield return new ValidationResult("Varış, kalkıştan sonra olmalıdır.", [nameof(VarisZamani)]);
    }
}
