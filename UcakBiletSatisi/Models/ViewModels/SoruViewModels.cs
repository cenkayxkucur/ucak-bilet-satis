using System.ComponentModel.DataAnnotations;

namespace UcakBiletSatisi.Models.ViewModels;

// SSS ve yönetim listesindeki bir soru
public record SoruSatiri(int Id, string SoranAd, string SoruMetni, DateTime SorulmaTarihi,
                         string? CevapMetni, DateTime? CevapTarihi, string? CevaplayanAd);

// Müşterinin soru formu
public class SoruSorViewModel
{
    [Display(Name = "Sorunuz")]
    [Required(ErrorMessage = "{0} boş olamaz.")]
    [StringLength(1000, MinimumLength = 10, ErrorMessage = "{0} {2}-{1} karakter olmalıdır.")]   // DB: varchar(1000)
    public string SoruMetni { get; set; } = "";
}

// Personel/Admin cevap formu
public class CevapViewModel
{
    [Display(Name = "Cevap")]
    [Required(ErrorMessage = "{0} boş olamaz.")]
    [StringLength(2000, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]                  // DB: varchar(2000)
    public string CevapMetni { get; set; } = "";
}
