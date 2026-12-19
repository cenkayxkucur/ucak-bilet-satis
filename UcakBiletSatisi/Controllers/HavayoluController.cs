using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Models.Entities;
using UcakBiletSatisi.Models.ViewModels;

namespace UcakBiletSatisi.Controllers;

public class HavayoluController : Controller
{
    private readonly UcakBiletContext _db;

    // DI: her istek kendi (Scoped) context'ini alır; context'i biz new'lemeyiz.
    public HavayoluController(UcakBiletContext db) => _db = db;

    // GET /Havayolu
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

    // POST /Havayolu/Ekle → kaydet (CSRF token'ı global filtre kontrol eder)
    [HttpPost]
    public async Task<IActionResult> Ekle(HavayoluFormViewModel model)
    {
        if (!ModelState.IsValid)                 // sunucu tarafı doğrulama (JS atlatılabilir)
            return View(model);                  // hatalarla aynı form; girilenler kaybolmaz

        var havayolu = new Havayolu
        {
            Ad       = model.Ad.Trim(),
            IataKodu = model.IataKodu.Trim().ToUpperInvariant()  // ToUpper() DEĞİL: tr-TR'de "i" → "İ"
        };
        _db.Havayollari.Add(havayolu);

        try
        {
            await _db.SaveChangesAsync();
        }
        // Önceden "var mı?" diye bakmıyoruz (yarışa açık). DB'nin UNIQUE kısıtı tek doğru kaynak:
        // ihlal olursa 23505 + kısıt adı gelir, kullanıcıya alan hatası olarak gösteririz.
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "uq_havayollari_iata" })
        {
            ModelState.AddModelError(nameof(model.IataKodu), "Bu IATA kodu başka bir havayoluna ait.");
            return View(model);
        }

        TempData["Basari"] = $"{havayolu.Ad} ({havayolu.IataKodu}) eklendi.";
        return RedirectToAction(nameof(Index));  // PRG: yenilemede form tekrar gönderilmez
    }
}