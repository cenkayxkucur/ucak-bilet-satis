using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Models.Entities;
using UcakBiletSatisi.Models.ViewModels;
using UcakBiletSatisi.Services;

namespace UcakBiletSatisi.Controllers;

// Soru-Cevap CRUD'u: Create = Musteri sorar · Read = SSS herkese açık · Update = Personel/Admin cevaplar · Delete = Admin
public class SoruController : Controller
{
    private readonly UcakBiletContext _db;

    public SoruController(UcakBiletContext db) => _db = db;

    // GET /Soru → SSS: sadece cevaplanmış sorular, herkese açık
    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        // Sıralama projeksiyondan önce (entity üzerinde) yapılır: EF, kurucuyla oluşturulan record'un
        // özelliklerini SQL'e çeviremez ("could not be translated" hatası).
        var liste = await Sorgu(_db.Sorular.Where(s => s.CevapMetni != null)
                                           .OrderByDescending(s => s.CevapTarihi))
            .ToListAsync();
        return View(liste);
    }

    // GET /Soru/Sor → form + müşterinin kendi soruları (cevaplanmış/bekleyen)
    [Authorize(Policy = Politikalar.MusteriIslemleri)]
    public async Task<IActionResult> Sor()
    {
        ViewData["Sorularim"] = await Sorularim();
        return View(new SoruSorViewModel());
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.MusteriIslemleri)]
    public async Task<IActionResult> Sor(SoruSorViewModel model)
    {
        if (!ModelState.IsValid)
        {
            ViewData["Sorularim"] = await Sorularim();
            return View(model);
        }

        _db.Sorular.Add(new Soru
        {
            KullaniciId = User.KullaniciId()!.Value,     // soran = giriş yapan; formdan gelmez
            SoruMetni   = model.SoruMetni.Trim()
            // SorulmaTarihi: DB DEFAULT now()
        });
        await _db.SaveChangesAsync();

        TempData["Basari"] = "Sorun alındı. Cevaplandığında burada ve SSS sayfasında görünecek.";
        return RedirectToAction(nameof(Sor));
    }

    // GET /Soru/Yonetim → Personel/Admin: önce cevap bekleyenler
    [Authorize(Policy = Politikalar.YonetimEkibi)]
    public async Task<IActionResult> Yonetim()
    {
        var liste = await Sorgu(_db.Sorular
                .OrderBy(s => s.CevapMetni != null)      // false (cevapsız) önce
                .ThenByDescending(s => s.SorulmaTarihi))
            .ToListAsync();
        return View(liste);
    }

    // POST /Soru/Cevapla/5 → Personel/Admin. Tek UPDATE; cevap_tarihi DB saatiyle (DateTime.UtcNow → now()).
    [HttpPost]
    [Authorize(Policy = Politikalar.YonetimEkibi)]
    public async Task<IActionResult> Cevapla(int id, CevapViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
            return RedirectToAction(nameof(Yonetim));
        }

        var cevaplayanId = User.KullaniciId();
        var metin = model.CevapMetni.Trim();
        // ExecuteUpdate: önce SELECT yok, tek UPDATE. ck_sorular_cevap (cevap varsa tarih de var) kısıtı, iki alan
        // aynı sorguda dolduğu için sağlanır. Daha önce cevaplanmış soruda cevap ve cevaplayan güncellenir.
        var guncellenen = await _db.Sorular.Where(s => s.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.CevapMetni, metin)
                .SetProperty(x => x.CevapTarihi, DateTime.UtcNow)
                .SetProperty(x => x.CevaplayanId, cevaplayanId));

        if (guncellenen == 0)
            return NotFound();

        TempData["Basari"] = "Cevap kaydedildi; soru SSS sayfasında yayında.";
        return RedirectToAction(nameof(Yonetim));
    }

    // POST /Soru/Sil/5 → sadece Admin, AJAX (site.js genel silme)
    [HttpPost]
    [Authorize(Policy = Politikalar.SadeceAdmin)]
    public async Task<IActionResult> Sil(int id)
    {
        var silinen = await _db.Sorular.Where(s => s.Id == id).ExecuteDeleteAsync();
        return silinen == 0 ? NotFound(new { mesaj = "Soru bulunamadı." }) : Ok(new { mesaj = "Soru silindi." });
    }

    // ------------------------------------------------------------------ yardımcılar

    // Ortak projeksiyon: soran ve cevaplayanın adı (iki ayrı FK → iki navigasyon: Kullanici, Cevaplayan)
    private static IQueryable<SoruSatiri> Sorgu(IQueryable<Soru> kaynak) =>
        kaynak.Select(s => new SoruSatiri(s.Id, s.Kullanici.AdSoyad, s.SoruMetni, s.SorulmaTarihi,
                                          s.CevapMetni, s.CevapTarihi,
                                          s.Cevaplayan != null ? s.Cevaplayan.AdSoyad : null));

    private Task<List<SoruSatiri>> Sorularim()
    {
        var benimId = User.KullaniciId();
        return Sorgu(_db.Sorular.Where(s => s.KullaniciId == benimId)
                                .OrderByDescending(s => s.SorulmaTarihi))
            .ToListAsync();
    }
}
