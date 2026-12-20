using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Models.Entities;
using UcakBiletSatisi.Models.ViewModels;
using UcakBiletSatisi.Services;

namespace UcakBiletSatisi.Controllers;

// Ekle/Guncelle/Sil sadece Admin. Liste (Index) [AllowAnonymous] ile herkese açık:
// [AllowAnonymous] sınıf seviyesindeki [Authorize]'ı o action için geçersiz kılar.
[Authorize(Policy = Politikalar.SadeceAdmin)]
public class HavayoluController : Controller
{
    private readonly UcakBiletContext _db;

    // DI: her istek kendi (Scoped) context'ini alır; context'i biz new'lemeyiz.
    public HavayoluController(UcakBiletContext db) => _db = db;

    // GET /Havayolu (herkese açık)
    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        var liste = await _db.Havayollari
            .OrderBy(h => h.Ad)                                   // ICU tr-TR: Türkçe alfabetik sıra
            .Select(h => new HavayoluSatiri(h.Id, h.Ad, h.IataKodu,
                                            h.Ucuslar.Count))     // SQL'de alt sorgu: uçuş sayısı
            .ToListAsync();                                       // T1: beklerken thread serbest

        return View(liste);
    }

    // GET /Havayolu/Ekle → boş form
    public IActionResult Ekle() => View(new HavayoluFormViewModel());

    // POST /Havayolu/Ekle
    [HttpPost]
    public async Task<IActionResult> Ekle(HavayoluFormViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var havayolu = new Havayolu
        {
            Ad       = model.Ad.Trim(),
            IataKodu = model.IataKodu.Trim().ToUpperInvariant()  // ToUpper() değil: tr-TR kültüründe "i" → "İ" olur
        };
        _db.Havayollari.Add(havayolu);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IataCakismasi(ex))
        {
            ModelState.AddModelError(nameof(model.IataKodu), "Bu IATA kodu başka bir havayoluna ait.");
            return View(model);
        }

        TempData["Basari"] = $"{havayolu.Ad} ({havayolu.IataKodu}) eklendi.";
        return RedirectToAction(nameof(Index));                   // PRG
    }

    // GET /Havayolu/Guncelle/5 → dolu form
    public async Task<IActionResult> Guncelle(int id)
    {
        var model = await _db.Havayollari
            .Where(h => h.Id == id)
            .Select(h => new HavayoluFormViewModel { Ad = h.Ad, IataKodu = h.IataKodu })
            .FirstOrDefaultAsync();

        return model is null ? NotFound() : View(model);          // olmayan id → 404
    }

    // POST /Havayolu/Guncelle/5 → id adresten, alanlar formdan gelir
    [HttpPost]
    public async Task<IActionResult> Guncelle(int id, HavayoluFormViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        // Yükle → değiştir → kaydet: kayıt yoksa 404 döner; _db.Update(...) gibi tüm kolonları körlemesine
        // yazmak yerine EF sadece değişen kolonları UPDATE eder.
        var havayolu = await _db.Havayollari.FindAsync(id);
        if (havayolu is null)
            return NotFound();

        havayolu.Ad       = model.Ad.Trim();
        havayolu.IataKodu = model.IataKodu.Trim().ToUpperInvariant();

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IataCakismasi(ex))
        {
            ModelState.AddModelError(nameof(model.IataKodu), "Bu IATA kodu başka bir havayoluna ait.");
            return View(model);
        }

        TempData["Basari"] = $"{havayolu.Ad} güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // POST /Havayolu/Sil/5 → AJAX (JS #6). Sonuç HTTP koduyla: 200 / 404 / 409.
    [HttpPost]
    public async Task<IActionResult> Sil(int id)
    {
        try
        {
            // Önce SELECT yok: tek "DELETE ... WHERE id = @id" sorgusu; kaç satır silindiğini döndürür.
            var silinen = await _db.Havayollari.Where(h => h.Id == id).ExecuteDeleteAsync();

            return silinen == 0
                ? NotFound(new { mesaj = "Havayolu bulunamadı (başka biri silmiş olabilir)." })
                : Ok(new { mesaj = "Havayolu silindi." });
        }
        // "Uçuşu var mı?" diye önceden bakmıyoruz: ON DELETE RESTRICT reddederse 23503 gelir.
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation
                                           && ex.ConstraintName == "fk_ucuslar_havayolu")
        {
            return Conflict(new { mesaj = "Bu havayolunun uçuşları var; önce uçuşları silinmeli." });  // 409
        }
    }

    // 23505 + kısıt adı = aynı IATA kodu zaten var (Ekle ve Guncelle ortak kullanır)
    private static bool IataCakismasi(DbUpdateException ex) =>
        ex.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "uq_havayollari_iata" };
}