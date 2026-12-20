using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Models.Entities;
using UcakBiletSatisi.Models.ViewModels;
using UcakBiletSatisi.Services;

namespace UcakBiletSatisi.Controllers;

// Uçuş yönetimi (CRUD, yolcu listesi): Admin + Personel. Herkese açık arama/detay action'ları [AllowAnonymous].
[Authorize(Policy = Politikalar.YonetimEkibi)]
public class UcusController : Controller
{
    private readonly UcakBiletContext _db;

    public UcusController(UcakBiletContext db) => _db = db;

    // GET /Ucus → yönetim listesi (kalkışa göre)
    public async Task<IActionResult> Index()
    {
        var liste = await _db.Ucuslar
            .OrderBy(u => u.KalkisZamani)
            .Select(u => new UcusSatiri(
                u.Id, u.UcusKodu, u.Havayolu.Ad, u.KalkisSehir, u.VarisSehir, u.KalkisZamani,
                u.UcakTipi.Ad,
                u.Koltuklar.Count,                          // kapasite = üretilmiş koltuk satırı sayısı
                u.Koltuklar.Count(k => k.Bilet != null)))   // satılan = bileti olan koltuk (türetilmiş)
            .ToListAsync();

        return View(liste);
    }

    // GET /Ucus/Ekle
    public async Task<IActionResult> Ekle()
    {
        // Varsayılan: yarın 08:00 → 09:00 (Türkiye saati)
        var yarin = TurkiyeSaati.UtcdenTurkiyeye(DateTime.UtcNow).Date.AddDays(1);
        var model = new UcusFormViewModel { KalkisZamani = yarin.AddHours(8), VarisZamani = yarin.AddHours(9) };
        await SecenekleriDoldur(model);
        return View(model);
    }

    // POST /Ucus/Ekle → uçuş + koltuklar TEK TRANSACTION içinde
    [HttpPost]
    public async Task<IActionResult> Ekle(UcusFormViewModel model)
    {
        var tip = await _db.UcakTipleri.FindAsync(model.UcakTipiId);
        FiyatKurallariniDenetle(model, tip);              // uçakta olmayan sınıfa fiyat girilemez / olan sınıf fiyatsız olamaz
        await HavayoluDenetle(model);

        if (!ModelState.IsValid)
        {
            await SecenekleriDoldur(model);
            return View(model);
        }

        var ucus = new Ucus();
        FormuEntityeAktar(model, ucus);

        // Uçuş eklendi ama koltuk üretimi patladı → yarım kayıt kalmasın: ikisi birlikte ya olur ya olmaz.
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            _db.Ucuslar.Add(ucus);
            await _db.SaveChangesAsync();                 // INSERT ucuslar → ucus.Id dolar

            // Koltuklar DB'deki koltuklari_uret fonksiyonuyla üretilir (01_schema.sql); seed de aynı fonksiyonu
            // kullanır, kabin düzeninden koltuk çıkarma kuralı tek yerde durur.
            var uretilen = await KoltuklariUret(ucus.Id);

            await tx.CommitAsync();
            TempData["Basari"] = $"{ucus.UcusKodu} eklendi, {uretilen} koltuk üretildi.";
            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateException ex) when (KisitIhlali(ex, "uq_ucuslar_kod_zaman"))
        {
            // PostgreSQL'de hata alan transaction "iptal" durumundadır (25P02): ROLLBACK gelene kadar
            // her sorguyu reddeder. Aşağıdaki SecenekleriDoldur sorgu attığı için önce açıkça geri alıyoruz.
            await tx.RollbackAsync();
            ModelState.AddModelError(nameof(model.UcusKodu), "Bu uçuş kodu bu kalkış saatinde zaten var.");
            await SecenekleriDoldur(model);
            return View(model);
        }
    }

    // GET /Ucus/Guncelle/5
    public async Task<IActionResult> Guncelle(int id)
    {
        var ucus = await _db.Ucuslar.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (ucus is null)
            return NotFound();

        var model = new UcusFormViewModel
        {
            HavayoluId    = ucus.HavayoluId,
            UcakTipiId    = ucus.UcakTipiId,
            UcusKodu      = ucus.UcusKodu,
            KalkisSehir   = ucus.KalkisSehir,
            VarisSehir    = ucus.VarisSehir,
            KalkisZamani  = TurkiyeSaati.UtcdenTurkiyeye(ucus.KalkisZamani),
            VarisZamani   = TurkiyeSaati.UtcdenTurkiyeye(ucus.VarisZamani),
            BusinessFiyat = (int?)ucus.BusinessFiyat,
            EconomyFiyat  = (int?)ucus.EconomyFiyat,
            BiletVar      = await _db.Biletler.AnyAsync(b => b.Koltuk.UcusId == id)
        };
        await SecenekleriDoldur(model);
        return View(model);
    }

    // POST /Ucus/Guncelle/5
    [HttpPost]
    public async Task<IActionResult> Guncelle(int id, UcusFormViewModel model)
    {
        var ucus = await _db.Ucuslar.FindAsync(id);
        if (ucus is null)
            return NotFound();

        model.BiletVar = await _db.Biletler.AnyAsync(b => b.Koltuk.UcusId == id);
        var tip = await _db.UcakTipleri.FindAsync(model.UcakTipiId);
        FiyatKurallariniDenetle(model, tip);
        await HavayoluDenetle(model);

        if (!ModelState.IsValid)
        {
            await SecenekleriDoldur(model);
            return View(model);
        }

        var tipDegisti = ucus.UcakTipiId != model.UcakTipiId;
        FormuEntityeAktar(model, ucus);

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            if (tipDegisti)
            {
                // Uçak değişti → eski koltuklar silinir, yenileri üretilir.
                // Bilet satılmışsa ON DELETE RESTRICT (fk_biletler_koltuk) silmeyi reddeder → hepsi geri alınır.
                // "Bilet var mı?" kontrolü burada if ile değil, DB kısıtıyla yapılır: kontrol ile silme
                // arasında satılan bir bilet de yakalanır.
                await _db.Koltuklar.Where(k => k.UcusId == id).ExecuteDeleteAsync();
            }

            await _db.SaveChangesAsync();
            var uretilen = tipDegisti ? await KoltuklariUret(id) : 0;
            await tx.CommitAsync();

            TempData["Basari"] = tipDegisti
                ? $"{ucus.UcusKodu} güncellendi, uçak değişti: {uretilen} koltuk yeniden üretildi."
                : $"{ucus.UcusKodu} güncellendi.";
            return RedirectToAction(nameof(Index));
        }
        catch (PostgresException ex) when (ex.ConstraintName == "fk_biletler_koltuk")
        {
            ModelState.AddModelError(nameof(model.UcakTipiId), "Bu uçuşta satılmış bilet var; uçak tipi değiştirilemez.");
        }
        catch (DbUpdateException ex) when (KisitIhlali(ex, "uq_ucuslar_kod_zaman"))
        {
            ModelState.AddModelError(nameof(model.UcusKodu), "Bu uçuş kodu bu kalkış saatinde zaten var.");
        }

        // Buraya sadece hata durumunda gelinir. Transaction PostgreSQL'de "iptal" durumunda (25P02):
        // yeni sorgu atmadan önce açıkça geri alınmalı. Değiştirilmiş entity de takipten çıkarılır.
        await tx.RollbackAsync();
        _db.ChangeTracker.Clear();
        await SecenekleriDoldur(model);
        return View(model);
    }

    // POST /Ucus/Sil/5 → AJAX (site.js genel silme). Koltuklar CASCADE ile gider; bilet varsa RESTRICT → 409.
    [HttpPost]
    public async Task<IActionResult> Sil(int id)
    {
        try
        {
            var silinen = await _db.Ucuslar.Where(u => u.Id == id).ExecuteDeleteAsync();
            return silinen == 0
                ? NotFound(new { mesaj = "Uçuş bulunamadı." })
                : Ok(new { mesaj = "Uçuş ve koltukları silindi." });
        }
        catch (PostgresException ex) when (ex.ConstraintName == "fk_biletler_koltuk")
        {
            return Conflict(new { mesaj = "Bu uçuşta satılmış bilet var; uçuş silinemez." });
        }
    }

    // GET /Ucus/Yolcular/5 → bir uçuşun yolcu listesi (Personel/Admin: sınıf seviyesindeki politika)
    public async Task<IActionResult> Yolcular(int id)
    {
        var ucus = await _db.Ucuslar.Where(u => u.Id == id)
            .Select(u => new { u.UcusKodu, u.KalkisSehir, u.VarisSehir, u.KalkisZamani })
            .FirstOrDefaultAsync();
        if (ucus is null)
            return NotFound();

        ViewData["Baslik"] = $"{ucus.UcusKodu} · {ucus.KalkisSehir} → {ucus.VarisSehir} · {ucus.KalkisZamani.TrSaat()}";

        var yolcular = await _db.Biletler
            .Where(b => b.Koltuk.UcusId == id)
            .OrderBy(b => b.Koltuk.SiraNo).ThenBy(b => b.Koltuk.Harf)
            .Select(b => new YolcuSatiri(b.Id, b.BiletNo, b.YolcuAdSoyad,
                                         b.Koltuk.SiraNo + b.Koltuk.Harf.ToString(), b.Koltuk.Sinif,
                                         b.Kullanici.Email, b.OdenenFiyat, b.SatinAlmaTarihi))
            .ToListAsync();

        return View(yolcular);
    }

    // ================================================================ HERKESE AÇIK

    // GET /Ucus/Ara?kalkis=ist&varis=ank&tarih=2026-12-20&siralama=fiyat → AJAX #2
    // Tam sayfa değil, sadece sonuç listesinin HTML'i (PartialView) döner; JS onu #sonuclar içine koyar.
    [AllowAnonymous]
    public async Task<IActionResult> Ara(UcusAramaViewModel arama)
    {
        // Geçmiş uçuşlar aramada çıkmaz (DateTime.UtcNow → SQL now())
        var sorgu = _db.Ucuslar.Where(u => u.KalkisZamani > DateTime.UtcNow);

        // ILIKE büyük/küçük harf duyarsız; veritabanı ICU tr-TR ile kurulduğu için "ist" → "İstanbul" eşleşir.
        // Başı eşleşmesi: "ank" → Ankara. Kullanıcının yazdığı % ve _ joker sayılmasın diye kaçışlanır (LikeKalibi).
        if (!string.IsNullOrWhiteSpace(arama.Kalkis))
            sorgu = sorgu.Where(u => EF.Functions.ILike(u.KalkisSehir, LikeKalibi(arama.Kalkis)));
        if (!string.IsNullOrWhiteSpace(arama.Varis))
            sorgu = sorgu.Where(u => EF.Functions.ILike(u.VarisSehir, LikeKalibi(arama.Varis)));

        if (arama.Tarih is { } gun)
        {
            // Seçilen gün Türkiye takvimine göre: [o gün 00:00 TR, ertesi gün 00:00 TR) aralığı UTC'ye çevrilir
            var bas = TurkiyeSaati.TurkiyedenUtcye(gun.ToDateTime(TimeOnly.MinValue));
            var son = TurkiyeSaati.TurkiyedenUtcye(gun.AddDays(1).ToDateTime(TimeOnly.MinValue));
            sorgu = sorgu.Where(u => u.KalkisZamani >= bas && u.KalkisZamani < son);
        }

        sorgu = arama.Siralama switch
        {
            "fiyat" => sorgu.OrderBy(u => u.EconomyFiyat ?? u.BusinessFiyat).ThenBy(u => u.KalkisZamani),
            "sure"  => sorgu.OrderBy(u => u.VarisZamani - u.KalkisZamani).ThenBy(u => u.KalkisZamani),
            _       => sorgu.OrderBy(u => u.KalkisZamani)
        };

        var sonuclar = await OzetSorgu(sorgu).ToListAsync();
        return PartialView("_UcusSonuclari", sonuclar);
    }

    // GET /Ucus/Detay/5 → herkese açık uçuş detayı
    [AllowAnonymous]
    public async Task<IActionResult> Detay(int id)
    {
        var ucus = await OzetSorgu(_db.Ucuslar.Where(u => u.Id == id)).FirstOrDefaultAsync();
        return ucus is null ? NotFound() : View(ucus);
    }

    // Arama/detay/bilet sayfalarının ortak projeksiyonu. Boş koltuk = bileti olmayan koltuk (türetilmiş, saklanmıyor).
    internal static IQueryable<UcusOzet> OzetSorgu(IQueryable<Ucus> kaynak) =>
        kaynak.Select(u => new UcusOzet(
            u.Id, u.UcusKodu, u.Havayolu.Ad, u.Havayolu.IataKodu,
            u.KalkisSehir, u.VarisSehir, u.KalkisZamani, u.VarisZamani,
            u.UcakTipi.Ad, u.BusinessFiyat, u.EconomyFiyat,
            u.Koltuklar.Count(k => k.Sinif == "Business" && k.Bilet == null),
            u.Koltuklar.Count(k => k.Sinif == "Economy" && k.Bilet == null)));

    private static string LikeKalibi(string metin) =>
        metin.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";

    // ---------------------------------------------------------------- yardımcılar

    // SELECT koltuklari_uret(@p0) → üretilen koltuk sayısı. EF tek kolonlu sonucu "Value" adıyla bekler.
    private Task<int> KoltuklariUret(int ucusId) =>
        _db.Database.SqlQuery<int>($"SELECT koltuklari_uret({ucusId}) AS \"Value\"").SingleAsync();

    private static void FormuEntityeAktar(UcusFormViewModel m, Ucus u)
    {
        u.HavayoluId    = m.HavayoluId;
        u.UcakTipiId    = m.UcakTipiId;
        u.UcusKodu      = m.UcusKodu.Trim().ToUpperInvariant();     // tr-TR tuzağı yok
        u.KalkisSehir   = m.KalkisSehir.Trim();
        u.VarisSehir    = m.VarisSehir.Trim();
        u.KalkisZamani  = TurkiyeSaati.TurkiyedenUtcye(m.KalkisZamani!.Value);   // form: Türkiye saati → DB: UTC an
        u.VarisZamani   = TurkiyeSaati.TurkiyedenUtcye(m.VarisZamani!.Value);
        u.BusinessFiyat = m.BusinessFiyat;                          // int? → decimal? (numeric(10,2))
        u.EconomyFiyat  = m.EconomyFiyat;
    }

    // Uçak tipiyle fiyatların tutarlılığı (iki tabloya bakan kural: CHECK ile yazılamaz → uygulamada)
    private void FiyatKurallariniDenetle(UcusFormViewModel m, UcakTipi? tip)
    {
        if (tip is null)
        {
            if (m.UcakTipiId > 0)   // 0 = "seçin" satırı; onun mesajını [Range] zaten veriyor
                ModelState.AddModelError(nameof(m.UcakTipiId), "Geçerli bir uçak tipi seçilmelidir.");
            return;
        }
        if (tip.BusinessSira > 0 && m.BusinessFiyat is null)
            ModelState.AddModelError(nameof(m.BusinessFiyat), "Bu uçakta Business var; fiyatı girilmelidir.");
        if (tip.BusinessSira == 0 && m.BusinessFiyat is not null)
            ModelState.AddModelError(nameof(m.BusinessFiyat), "Bu uçakta Business yok; fiyat boş bırakılmalıdır.");
        if (tip.EconomySira > 0 && m.EconomyFiyat is null)
            ModelState.AddModelError(nameof(m.EconomyFiyat), "Bu uçakta Economy var; fiyatı girilmelidir.");
        if (tip.EconomySira == 0 && m.EconomyFiyat is not null)
            ModelState.AddModelError(nameof(m.EconomyFiyat), "Bu uçakta Economy yok; fiyat boş bırakılmalıdır.");
    }

    // Listede olmayan bir id (form elle değiştirilmiş) INSERT'te fk_ucuslar_havayolu hatasıyla 500'e düşmesin,
    // formda anlaşılır bir mesaj olarak dönsün.
    private async Task HavayoluDenetle(UcusFormViewModel m)
    {
        if (m.HavayoluId > 0 && !await _db.Havayollari.AnyAsync(h => h.Id == m.HavayoluId))
            ModelState.AddModelError(nameof(m.HavayoluId), "Geçerli bir havayolu seçilmelidir.");
    }

    private async Task SecenekleriDoldur(UcusFormViewModel m)
    {
        m.Havayollari = await _db.Havayollari.OrderBy(h => h.Ad)
            .Select(h => new SelectListItem($"{h.Ad} ({h.IataKodu})", h.Id.ToString()))
            .ToListAsync();

        var tipler = await _db.UcakTipleri.OrderBy(t => t.Ad)
            .Select(t => new UcakTipiSatiri(t.Id, t.Ad, t.BusinessSira, t.BusinessDuzen,
                                            t.EconomySira, t.EconomyDuzen, t.Ucuslar.Count))
            .ToListAsync();
        // Kapasite C#'ta hesaplanır (UcakTipiSatiri.Kapasite) → liste metni: "Airbus A321 · 172 koltuk, Business var"
        m.UcakTipleri = tipler.Select(t => new SelectListItem(
            $"{t.Ad} · {t.Kapasite} koltuk{(t.BusinessSira > 0 ? ", Business var" : ", tek sınıf")}",
            t.Id.ToString())).ToList();

        // Şehir önerileri (datalist): var olan şehirlerden, Türkçe sıralı
        m.Sehirler = await _db.Ucuslar.Select(u => u.KalkisSehir)
            .Union(_db.Ucuslar.Select(u => u.VarisSehir))
            .OrderBy(s => s)
            .ToListAsync();
    }

    private static bool KisitIhlali(DbUpdateException ex, string kisit) =>
        ex.InnerException is PostgresException p && p.ConstraintName == kisit;
}
