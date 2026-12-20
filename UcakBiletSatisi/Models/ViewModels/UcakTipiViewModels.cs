using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace UcakBiletSatisi.Models.ViewModels;

// Kabin düzeni yardımcıları: harf = koltuk, '-' = koridor
public static class KabinDuzeni
{
    // 01_schema.sql ile aynı desen; küçük harf de kabul (sunucu büyütür)
    public const string Desen = "^[A-Ka-k]+(-[A-Ka-k]+){1,2}$";

    public static int SiraBasinaKoltuk(string? duzen) => duzen?.Count(char.IsLetter) ?? 0;  // "AC-DF" → 4
}

// Listeleme satırı. Kapasite SQL'de değil C#'ta hesaplanır (harf sayımı).
public record UcakTipiSatiri(int Id, string Ad, int BusinessSira, string? BusinessDuzen,
                             int EconomySira, string? EconomyDuzen, int UcusSayisi)
{
    public int Kapasite => BusinessSira * KabinDuzeni.SiraBasinaKoltuk(BusinessDuzen)
                         + EconomySira  * KabinDuzeni.SiraBasinaKoltuk(EconomyDuzen);
}

public class UcakTipiFormViewModel : IValidatableObject
{
    [Display(Name = "Uçak tipi adı")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [StringLength(60, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = "";

    [Display(Name = "Business sıra sayısı")]
    [Range(0, 20, ErrorMessage = "{0} {1} ile {2} arasında olmalıdır.")]              // DB: BETWEEN 0 AND 20
    public int BusinessSira { get; set; }

    [Display(Name = "Business düzeni")]
    [StringLength(15, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [RegularExpression(KabinDuzeni.Desen, ErrorMessage = "{0} harf ve koridor (-) içermeli, ör. AC-DF.")]
    public string? BusinessDuzen { get; set; }

    [Display(Name = "Economy sıra sayısı")]
    [Range(0, 70, ErrorMessage = "{0} {1} ile {2} arasında olmalıdır.")]              // DB: BETWEEN 0 AND 70
    public int EconomySira { get; set; }

    [Display(Name = "Economy düzeni")]
    [StringLength(15, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [RegularExpression(KabinDuzeni.Desen, ErrorMessage = "{0} harf ve koridor (-) içermeli, ör. ABC-DEF.")]
    public string? EconomyDuzen { get; set; }

    // Sunucu hesaplar (bu tipi kullanan uçuş var mı?). [BindNever]: formdan gönderilse bile bağlanmaz.
    [BindNever]
    public bool DuzenKilitli { get; set; }

    // Birden fazla alana bakan kurallar. Sadece sunucuda, attribute kuralları geçtikten sonra çalışır.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BusinessSira + EconomySira == 0)
            yield return new ValidationResult("Uçakta en az bir sıra olmalıdır.");   // alan yok → özet kutusunda

        foreach (var hata in SinifKontrol(BusinessSira, BusinessDuzen, nameof(BusinessDuzen), "Business"))
            yield return hata;
        foreach (var hata in SinifKontrol(EconomySira, EconomyDuzen, nameof(EconomyDuzen), "Economy"))
            yield return hata;
    }

    private static IEnumerable<ValidationResult> SinifKontrol(int sira, string? duzen, string alan, string sinif)
    {
        var duzenVar = !string.IsNullOrWhiteSpace(duzen);

        // DB'deki ck_ucak_tipleri_business / _economy kuralının karşılığı
        if (sira > 0 && !duzenVar)
            yield return new ValidationResult($"{sinif} sırası varsa düzeni de girilmelidir.", [alan]);
        if (sira == 0 && duzenVar)
            yield return new ValidationResult($"{sinif} sırası yoksa düzen boş bırakılmalıdır.", [alan]);

        // DB'nin CHECK ile denetleyemediği kural: aynı harf iki kez yazılırsa koltuklari_uret aynı koltuğu iki kez
        // üretmeye çalışır ve uq_koltuklar_ucus_sira_harf hatası verirdi
        if (duzenVar)
        {
            var harfler = duzen!.ToUpperInvariant().Where(char.IsLetter).ToList();
            if (harfler.Count != harfler.Distinct().Count())
                yield return new ValidationResult($"{sinif} düzeninde aynı harf iki kez kullanılamaz.", [alan]);
        }
    }
}