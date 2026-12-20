using System.ComponentModel.DataAnnotations;

namespace UcakBiletSatisi.Models.ViewModels;

// "Biletlerim" satırı
public record BiletSatiri(int Id, string BiletNo, string UcusKodu, string Havayolu,
                          string KalkisSehir, string VarisSehir, DateTime KalkisZamani,
                          string Koltuk, string Sinif, string YolcuAdSoyad, decimal OdenenFiyat)
{
    public bool Gecmis => KalkisZamani <= DateTime.UtcNow;   // kalkmış uçuşun bileti iptal edilemez
}

// Bilet detayı (sahibi veya Admin/Personel görür)
public class BiletDetayViewModel
{
    public int Id { get; set; }
    public string BiletNo { get; set; } = "";
    public int KullaniciId { get; set; }                 // sahiplik kontrolü için
    public string SatinAlanEmail { get; set; } = "";
    public string YolcuAdSoyad { get; set; } = "";
    public string YolcuTc { get; set; } = "";
    public decimal OdenenFiyat { get; set; }
    public DateTime SatinAlmaTarihi { get; set; }
    public string UcusKodu { get; set; } = "";
    public string Havayolu { get; set; } = "";
    public string KalkisSehir { get; set; } = "";
    public string VarisSehir { get; set; } = "";
    public DateTime KalkisZamani { get; set; }
    public DateTime VarisZamani { get; set; }
    public string UcakTipi { get; set; } = "";
    public string Koltuk { get; set; } = "";
    public string Sinif { get; set; } = "";

    // TC kimlik no maskeli gösterilir: 100******46 (ekranda tam kimlik numarası dolaşmasın)
    public string MaskeliTc => YolcuTc.Length == 11 ? $"{YolcuTc[..3]}******{YolcuTc[^2..]}" : "***";
}

// Satın alma isteği (AJAX POST /Bilet/SatinAl, gönderen: bilet-al.js). Fiyat ve uçuş istemciden gelmez;
// koltuk kimliği gelir ama kilidin gerçekten bu kullanıcıda olduğu sunucuda kontrol edilir.
public class SatinAlViewModel
{
    [Range(1, int.MaxValue)]
    public int KoltukId { get; set; }

    [Display(Name = "Yolcu adı soyadı")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [StringLength(100, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    public string YolcuAdSoyad { get; set; } = "";

    [Display(Name = "T.C. kimlik no")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [RegularExpression("^[1-9][0-9]{10}$", ErrorMessage = "{0} 11 rakam olmalı ve 0 ile başlamamalıdır.")]  // tarayıcıda da çalışır
    [TcKimlikNo]                                                                                             // sağlama: sadece sunucuda
    public string YolcuTc { get; set; } = "";
}

// /Bilet/Al/{ucusId} sayfası: uçuş özeti + (müşteriyse) yolcu formu
public class BiletAlViewModel
{
    public UcusOzet Ucus { get; set; } = null!;
    public SatinAlViewModel Form { get; set; } = new();
    public int KilitSuresiDakika { get; set; }
}

// TC kimlik no algoritma kontrolü. DB sadece biçimi denetler (ck_biletler_tc: 11 hane, 0 ile başlamaz);
// 10. ve 11. hanenin hesaplanması (sağlama) uygulamada.
public class TcKimlikNoAttribute : ValidationAttribute
{
    public TcKimlikNoAttribute() : base("Geçerli bir T.C. kimlik numarası girin.") { }

    public override bool IsValid(object? value)
    {
        if (value is not string tc || tc.Length != 11 || !tc.All(char.IsAsciiDigit) || tc[0] == '0')
            return false;

        var d = tc.Select(c => c - '0').ToArray();
        var hane10 = ((d[0] + d[2] + d[4] + d[6] + d[8]) * 7 - (d[1] + d[3] + d[5] + d[7])) % 10;
        if (hane10 < 0) hane10 += 10;                       // C#'ta % negatif sonuç verebilir
        var hane11 = (d.Take(10).Sum()) % 10;
        return d[9] == hane10 && d[10] == hane11;
    }
}
