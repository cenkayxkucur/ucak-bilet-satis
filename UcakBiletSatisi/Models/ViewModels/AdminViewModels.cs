namespace UcakBiletSatisi.Models.ViewModels;

// Admin paneli (dashboard) sayıları. Hepsi sorgu anında hesaplanır; ayrı bir "istatistik" tablosu yok.
public class AdminPanelViewModel
{
    public int ToplamUcus { get; set; }
    public int YaklasanUcus { get; set; }
    public int SatilanBilet { get; set; }
    public decimal Ciro { get; set; }
    public int CevapsizSoru { get; set; }
    public int AktifKilit { get; set; }
    public List<RolSayisi> RolDagilimi { get; set; } = [];
    public List<UcusDoluluk> Doluluk { get; set; } = [];
    public List<SonSatis> SonSatislar { get; set; } = [];
}

public record RolSayisi(string Rol, int Adet);

public record UcusDoluluk(int Id, string UcusKodu, string KalkisSehir, string VarisSehir,
                          DateTime KalkisZamani, int Satilan, int Kapasite)
{
    public int Yuzde => Kapasite == 0 ? 0 : (int)Math.Round(100.0 * Satilan / Kapasite);
}

public record SonSatis(int BiletId, string BiletNo, string UcusKodu, string Koltuk, decimal Fiyat, DateTime Tarih);

// Kullanıcı yönetimi satırı
public record KullaniciSatiri(int Id, string AdSoyad, string Email, string Rol, DateTime KayitTarihi, int BiletSayisi);
