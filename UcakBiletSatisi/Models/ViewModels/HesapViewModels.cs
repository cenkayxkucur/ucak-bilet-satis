using System.ComponentModel.DataAnnotations;

namespace UcakBiletSatisi.Models.ViewModels;

// Kayıt formu. RolId YOK: kayıt olan herkes Musteri olur; formdan rol seçilemez (overposting / yetki yükseltme yok).
public class KayitViewModel
{
    [Display(Name = "Ad soyad")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [StringLength(100, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    public string AdSoyad { get; set; } = "";

    [Display(Name = "E-posta")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [StringLength(150, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    // DB'deki ck_kullanicilar_email ile aynı desen (büyük harf kabul; sunucu küçültür)
    [RegularExpression(@"^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$", ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    public string Email { get; set; } = "";

    [Display(Name = "Şifre")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    // BCrypt en fazla 72 BAYT'ı dikkate alır; Türkçe harfler 2 bayt olabildiği için üst sınır 64 karakter.
    [StringLength(64, MinimumLength = 8, ErrorMessage = "{0} {2}-{1} karakter olmalıdır.")]
    [RegularExpression(@"^(?=.*[A-Za-zÇĞİÖŞÜçğıöşü])(?=.*\d).+$", ErrorMessage = "{0} en az bir harf ve bir rakam içermelidir.")]
    [DataType(DataType.Password)]
    public string Sifre { get; set; } = "";

    [Display(Name = "Şifre (tekrar)")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [Compare(nameof(Sifre), ErrorMessage = "Şifreler aynı değil.")]
    [DataType(DataType.Password)]
    public string SifreTekrar { get; set; } = "";
}

public class GirisViewModel
{
    [Display(Name = "E-posta")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    public string Email { get; set; } = "";

    [Display(Name = "Şifre")]
    [Required(ErrorMessage = "{0} zorunludur.")]
    [DataType(DataType.Password)]
    public string Sifre { get; set; } = "";

    [Display(Name = "Beni hatırla")]
    public bool BeniHatirla { get; set; }
}
