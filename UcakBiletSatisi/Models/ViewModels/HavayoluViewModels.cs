using System.ComponentModel.DataAnnotations;

namespace UcakBiletSatisi.Models.ViewModels;

// Listeleme satırı: sadece ekranda gösterilecek alanlar (projeksiyon hedefi).
// record: değeri değişmeyen, kısa veri taşıyıcısı.
public record HavayoluSatiri(int Id, string Ad, string IataKodu, int UcusSayisi);

// Ekleme/güncelleme formu. Id YOK: formdan gelen veri Id'yi değiştiremez (overposting).
// Kurallar 01_schema.sql ile aynı; DB de aynı kuralları ayrıca koruyor.
public class HavayoluFormViewModel
{
    [Display(Name = "Havayolu adı")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [StringLength(100, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]   // varchar(100)
    public string Ad { get; set; } = "";

    [Display(Name = "IATA kodu")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [RegularExpression("^[A-Za-z0-9]{2}$",
        ErrorMessage = "{0} 2 harf veya rakam olmalıdır (ör. TK).")]           // küçük harf kabul; sunucu büyütür
    public string IataKodu { get; set; } = "";
}