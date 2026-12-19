using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Models.Entities;
using UcakBiletSatisi.Models.ViewModels;
using UcakBiletSatisi.Services;

namespace UcakBiletSatisi.Controllers;

[Authorize(Policy = Politikalar.SadeceAdmin)]
public class UcakTipiController : Controller
{
    private readonly UcakBiletContext _db;

    public UcakTipiController(UcakBiletContext db) => _db = db;

    // GET /UcakTipi
    public async Task<IActionResult> Index()
    {
        var liste = await _db.UcakTipleri
            .OrderBy(t => t.Ad)
            .Select(t => new UcakTipiSatiri(t.Id, t.Ad, t.BusinessSira, t.BusinessDuzen,
                                            t.EconomySira, t.EconomyDuzen, t.Ucuslar.Count))
            .ToListAsync();

        return View(liste);
    }

    // GET /UcakTipi/Ekle
    public IActionResult Ekle() => View(new UcakTipiFormViewModel());

    // POST /UcakTipi/Ekle
    [HttpPost]
    public async Task<IActionResult> Ekle(UcakTipiFormViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var tip = new UcakTipi
        {
            Ad            = model.Ad.Trim(),
            BusinessSira  = model.BusinessSira,
            BusinessDuzen = Duzelt(model.BusinessDuzen),
            EconomySira   = model.EconomySira,
            EconomyDuzen  = Duzelt(model.EconomyDuzen)
        };
        _db.UcakTipleri.Add(tip);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (AdCakismasi(ex))
        {
            ModelState.AddModelError(nameof(model.Ad), "Bu adla bir uçak tipi zaten var.");
            return View(model);
        }

        TempData["Basari"] = $"{tip.Ad} eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET /UcakTipi/Guncelle/5
    public async Task<IActionResult> Guncelle(int id)
    {
        var model = await _db.UcakTipleri
            .Where(t => t.Id == id)
            .Select(t => new UcakTipiFormViewModel
            {
                Ad            = t.Ad,
                BusinessSira  = t.BusinessSira,
                BusinessDuzen = t.BusinessDuzen,
                EconomySira   = t.EconomySira,
                EconomyDuzen  = t.EconomyDuzen,
                DuzenKilitli  = t.Ucuslar.Any()          // SQL: EXISTS (SELECT 1 FROM ucuslar ...)
            })
            .FirstOrDefaultAsync();

        return model is null ? NotFound() : View(model);
    }

    // POST /UcakTipi/Guncelle/5
    [HttpPost]
    public async Task<IActionResult> Guncelle(int id, UcakTipiFormViewModel model)
    {
        var tip = await _db.UcakTipleri.FindAsync(id);
        if (tip is null)
            return NotFound();

        // Kilit bilgisi formdan değil DB'den ([BindNever]); hata durumunda view de doğru göstersin
        model.DuzenKilitli = await _db.Ucuslar.AnyAsync(u => u.UcakTipiId == id);

        if (!ModelState.IsValid)
            return View(model);

        var duzenDegisti = tip.BusinessSira  != model.BusinessSira
                        || tip.BusinessDuzen != Duzelt(model.BusinessDuzen)
                        || tip.EconomySira   != model.EconomySira
                        || tip.EconomyDuzen  != Duzelt(model.EconomyDuzen);

        // Uygulama kuralı: uçuşların koltukları bu düzenden ÜRETİLDİ; düzen değişirse koltuklar uyuşmaz.
        // Formdaki salt okunur görünüm sadece kolaylık; asıl kontrol burada.
        if (model.DuzenKilitli && duzenDegisti)
        {
            ModelState.AddModelError("", "Bu uçak tipini kullanan uçuşlar var; sadece adı değiştirilebilir.");
            return View(model);
        }

        tip.Ad            = model.Ad.Trim();
        tip.BusinessSira  = model.BusinessSira;
        tip.BusinessDuzen = Duzelt(model.BusinessDuzen);
        tip.EconomySira   = model.EconomySira;
        tip.EconomyDuzen  = Duzelt(model.EconomyDuzen);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (AdCakismasi(ex))
        {
            ModelState.AddModelError(nameof(model.Ad), "Bu adla bir uçak tipi zaten var.");
            return View(model);
        }

        TempData["Basari"] = $"{tip.Ad} güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // POST /UcakTipi/Sil/5 → AJAX (site.js'teki genel silme kodu)
    [HttpPost]
    public async Task<IActionResult> Sil(int id)
    {
        try
        {
            var silinen = await _db.UcakTipleri.Where(t => t.Id == id).ExecuteDeleteAsync();

            return silinen == 0
                ? NotFound(new { mesaj = "Uçak tipi bulunamadı." })
                : Ok(new { mesaj = "Uçak tipi silindi." });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation
                                           && ex.ConstraintName == "fk_ucuslar_ucak_tipi")
        {
            return Conflict(new { mesaj = "Bu uçak tipini kullanan uçuşlar var; silinemez." });
        }
    }

    // Boş düzen → NULL (DB kuralı: sıra 0 ise düzen NULL), dolu → boşluksuz büyük harf
    private static string? Duzelt(string? duzen) =>
        string.IsNullOrWhiteSpace(duzen) ? null : duzen.Trim().ToUpperInvariant();

    private static bool AdCakismasi(DbUpdateException ex) =>
        ex.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "uq_ucak_tipleri_ad" };
}