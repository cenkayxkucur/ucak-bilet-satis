using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Models.ViewModels;
using UcakBiletSatisi.Services;

namespace UcakBiletSatisi.Controllers;

// Aynı controller'da KARIŞIK erişim: sayfayı göstermek çoğu zaman açık, işlemi yapmak korumalı.
// Sınıf seviyesinde ek kural yok → global filtre: en azından giriş gerekir. Her action kendi kuralını söyler.
public partial class BiletController : Controller
{
    private readonly UcakBiletContext _db;
    private readonly ILogger<BiletController> _log;
    private readonly KoltukKilidiAyarlari _kilitAyari;

    public BiletController(UcakBiletContext db, ILogger<BiletController> log, IOptions<KoltukKilidiAyarlari> kilitAyari)
    {
        _db = db;
        _log = log;
        _kilitAyari = kilitAyari.Value;     // appsettings.json → "KoltukKilidi"
    }

    // GET /Bilet/Biletlerim → sadece Musteri; sadece KENDİ biletleri (sorgu kullanıcı id'siyle filtrelenir)
    [Authorize(Policy = Politikalar.MusteriIslemleri)]
    public async Task<IActionResult> Biletlerim()
    {
        var benimId = User.KullaniciId();
        var liste = await _db.Biletler
            .Where(b => b.KullaniciId == benimId)
            .OrderByDescending(b => b.Koltuk.Ucus.KalkisZamani)
            .Select(b => new BiletSatiri(
                b.Id, b.BiletNo, b.Koltuk.Ucus.UcusKodu, b.Koltuk.Ucus.Havayolu.Ad,
                b.Koltuk.Ucus.KalkisSehir, b.Koltuk.Ucus.VarisSehir, b.Koltuk.Ucus.KalkisZamani,
                b.Koltuk.SiraNo + b.Koltuk.Harf.ToString(), b.Koltuk.Sinif, b.YolcuAdSoyad, b.OdenenFiyat))
            .ToListAsync();

        return View(liste);
    }

    // GET /Bilet/Detay/5 → giriş gerekli (global filtre) + sahiplik kontrolü.
    // Giriş yapmış olmak yetmez: adresteki id'yi değiştiren müşteri başkasının biletini (yolcu adı, TC)
    // görememeli (IDOR açığı). Bileti sadece sahibi ve destek amaçlı Admin/Personel görür.
    public async Task<IActionResult> Detay(int id)
    {
        var bilet = await _db.Biletler
            .Where(b => b.Id == id)
            .Select(b => new BiletDetayViewModel
            {
                Id = b.Id, BiletNo = b.BiletNo, KullaniciId = b.KullaniciId, SatinAlanEmail = b.Kullanici.Email,
                YolcuAdSoyad = b.YolcuAdSoyad, YolcuTc = b.YolcuTc, OdenenFiyat = b.OdenenFiyat,
                SatinAlmaTarihi = b.SatinAlmaTarihi,
                UcusKodu = b.Koltuk.Ucus.UcusKodu, Havayolu = b.Koltuk.Ucus.Havayolu.Ad,
                KalkisSehir = b.Koltuk.Ucus.KalkisSehir, VarisSehir = b.Koltuk.Ucus.VarisSehir,
                KalkisZamani = b.Koltuk.Ucus.KalkisZamani, VarisZamani = b.Koltuk.Ucus.VarisZamani,
                UcakTipi = b.Koltuk.Ucus.UcakTipi.Ad,
                Koltuk = b.Koltuk.SiraNo + b.Koltuk.Harf.ToString(), Sinif = b.Koltuk.Sinif
            })
            .FirstOrDefaultAsync();

        if (bilet is null)
            return NotFound();

        var benim   = bilet.KullaniciId == User.KullaniciId();
        var yonetim = User.IsInRole(Roller.Admin) || User.IsInRole(Roller.Personel);
        if (!benim && !yonetim)
            return Forbid();       // 403 → Hesap/ErisimEngellendi sayfası

        return View(bilet);
    }

    // POST /Bilet/Iptal/5 → AJAX. Sadece Musteri ve sadece biletin SAHİBİ; kalkmış uçuşun bileti iptal edilemez.
    [HttpPost]
    [Authorize(Policy = Politikalar.MusteriIslemleri)]
    public async Task<IActionResult> Iptal(int id)
    {
        var benimId = User.KullaniciId();
        var bilet = await _db.Biletler
            .Where(b => b.Id == id)
            .Select(b => new { b.KullaniciId, b.Koltuk.Ucus.KalkisZamani })
            .FirstOrDefaultAsync();

        if (bilet is null)
            return NotFound(new { mesaj = "Bilet bulunamadı." });
        if (bilet.KullaniciId != benimId)
            return StatusCode(StatusCodes.Status403Forbidden, new { mesaj = "Bu bilet size ait değil." });
        if (bilet.KalkisZamani <= DateTime.UtcNow)
            return Conflict(new { mesaj = "Kalkmış bir uçuşun bileti iptal edilemez." });

        // Koşulda sahiplik tekrar var: kontrol ile silme arasında bir şey değişse bile başkasının bileti silinemez.
        // Koltuğun "dolu" bilgisi saklanmadığı için ayrıca güncellenecek bir şey yok: bilet silinince koltuk boşalır.
        var silinen = await _db.Biletler.Where(b => b.Id == id && b.KullaniciId == benimId).ExecuteDeleteAsync();
        return silinen == 1
            ? Ok(new { mesaj = "Bilet iptal edildi; koltuk yeniden satışa açıldı." })
            : NotFound(new { mesaj = "Bilet bulunamadı." });
    }
}
