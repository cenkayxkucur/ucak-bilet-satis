using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Models.ViewModels;
using UcakBiletSatisi.Services;

namespace UcakBiletSatisi.Controllers;

// Faz 8 — Admin paneli: dashboard + kullanıcı/rol yönetimi. Tamamı sadece Admin.
[Authorize(Policy = Politikalar.SadeceAdmin)]
public class AdminController : Controller
{
    private readonly UcakBiletContext _db;

    public AdminController(UcakBiletContext db) => _db = db;

    // GET /Admin → dashboard. Sayılar LINQ Count/Sum ile SQL'de hesaplanır (veri belleğe çekilmez).
    public async Task<IActionResult> Index()
    {
        var model = new AdminPanelViewModel
        {
            ToplamUcus   = await _db.Ucuslar.CountAsync(),
            YaklasanUcus = await _db.Ucuslar.CountAsync(u => u.KalkisZamani > DateTime.UtcNow),
            SatilanBilet = await _db.Biletler.CountAsync(),
            Ciro         = await _db.Biletler.SumAsync(b => (decimal?)b.OdenenFiyat) ?? 0,   // hiç bilet yoksa NULL → 0
            CevapsizSoru = await _db.Sorular.CountAsync(s => s.CevapMetni == null),
            AktifKilit   = await _db.KoltukKilitleri.CountAsync(k => k.BitisZamani > DateTime.UtcNow),

            RolDagilimi = await _db.Roller
                .OrderBy(r => r.Id)
                .Select(r => new RolSayisi(r.Ad, r.Kullanicilar.Count))
                .ToListAsync(),

            Doluluk = await _db.Ucuslar
                .Where(u => u.KalkisZamani > DateTime.UtcNow)
                .OrderBy(u => u.KalkisZamani)
                .Select(u => new UcusDoluluk(u.Id, u.UcusKodu, u.KalkisSehir, u.VarisSehir, u.KalkisZamani,
                                             u.Koltuklar.Count(k => k.Bilet != null), u.Koltuklar.Count))
                .ToListAsync(),

            SonSatislar = await _db.Biletler
                .OrderByDescending(b => b.SatinAlmaTarihi)
                .Take(5)
                .Select(b => new SonSatis(b.Id, b.BiletNo, b.Koltuk.Ucus.UcusKodu,
                                          b.Koltuk.SiraNo + b.Koltuk.Harf.ToString(), b.OdenenFiyat, b.SatinAlmaTarihi))
                .ToListAsync()
        };

        return View(model);
    }

    // GET /Admin/Kullanicilar → liste + rol açılır listesi (AJAX ile kaydedilir)
    public async Task<IActionResult> Kullanicilar()
    {
        var liste = await _db.Kullanicilar
            .OrderBy(k => k.RolId).ThenBy(k => k.AdSoyad)
            .Select(k => new KullaniciSatiri(k.Id, k.AdSoyad, k.Email, k.Rol.Ad, k.KayitTarihi, k.Biletler.Count))
            .ToListAsync();

        ViewData["BenimId"] = User.KullaniciId();
        return View(liste);
    }

    // POST /Admin/RolDegistir/5  (rol=Personel) → AJAX. Sonuç HTTP koduyla: 200 / 400 / 404 / 409.
    [HttpPost]
    public async Task<IActionResult> RolDegistir(int id, string rol)
    {
        // Rol adı formdan geliyor → güvenmiyoruz: sadece DB'deki rollerden biri olabilir
        var rolId = await _db.Roller.Where(r => r.Ad == rol).Select(r => (int?)r.Id).FirstOrDefaultAsync();
        if (rolId is null)
            return BadRequest(new { mesaj = "Geçersiz rol." });

        var hedef = await _db.Kullanicilar.Where(k => k.Id == id)
            .Select(k => new { k.AdSoyad, MevcutRol = k.Rol.Ad })
            .FirstOrDefaultAsync();
        if (hedef is null)
            return NotFound(new { mesaj = "Kullanıcı bulunamadı." });
        if (hedef.MevcutRol == rol)
            return Ok(new { mesaj = "Rol zaten bu." });

        // Sistem adminsiz kalmasın: Admin'likten çıkarılan kişi son Admin olamaz (kendisi de dahil)
        if (hedef.MevcutRol == Roller.Admin)
        {
            var adminSayisi = await _db.Kullanicilar.CountAsync(k => k.Rol.Ad == Roller.Admin);
            if (adminSayisi <= 1)
                return Conflict(new { mesaj = "Sistemdeki son Admin'in rolü değiştirilemez." });
            if (id == User.KullaniciId())
                return Conflict(new { mesaj = "Kendi Admin yetkini kaldıramazsın; başka bir Admin yapmalı." });
        }

        await _db.Kullanicilar.Where(k => k.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(k => k.RolId, rolId.Value));

        // Kişi yeniden giriş yapmadan da etkili: OturumDogrulayici bir sonraki isteğinde çerezini yeni rolle yeniler.
        return Ok(new { mesaj = $"{hedef.AdSoyad} artık {rol}." });
    }
}
