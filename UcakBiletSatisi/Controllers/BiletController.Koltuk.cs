using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UcakBiletSatisi.Models.Entities;
using UcakBiletSatisi.Models.ViewModels;
using UcakBiletSatisi.Services;

namespace UcakBiletSatisi.Controllers;

// BiletController'ın ikinci yarısı (partial): koltuk haritası, süreli koltuk kilidi ve satın alma.
// İstemci tarafı: wwwroot/js/bilet-al.js · Süre ayarı: appsettings.json "KoltukKilidi"
// Kurallar:
//  - Koltuğun durumu saklanmaz, her sorguda hesaplanır: bilet varsa dolu; geçerli kilit varsa kilitli; yoksa boş.
//  - Kilidin geçerliliği "bitis_zamani > now()" (DB saati). Süresi dolan kilit, silinmemiş olsa da geçersizdir.
//  - Aynı anda gelen isteklerin yarışını C# lock değil, DB'nin UNIQUE kısıtları çözer: uygulama birden fazla
//    süreçte çalışsa da tek doğru kaynak veritabanıdır (kanıt: YarisTesti projesi).
public partial class BiletController
{
    // ------------------------------------------------------------------ SAYFA
    // GET /Bilet/Al/5 → koltuk haritası. Herkese açık: ziyaretçi koltuk seçip fiyatı görebilir, satın almak için
    // giriş yapar. Sayfayı göstermek açık; işlemi yapmak (Kilitle/SatinAl) MusteriIslemleri politikasıyla korumalı.
    [AllowAnonymous]
    public async Task<IActionResult> Al(int id)
    {
        var ucus = await UcusController.OzetSorgu(_db.Ucuslar.Where(u => u.Id == id)).FirstOrDefaultAsync();
        if (ucus is null)
            return NotFound();

        return View(new BiletAlViewModel { Ucus = ucus, KilitSuresiDakika = _kilitAyari.SureDakika });
    }

    // ------------------------------------------------------------------ AJAX #3 ve #12
    // GET /Bilet/KoltukDurumlari/5 → ilk çizim ve 3 sn'lik polling. Herkese açık.
    // Kimin kilitlediğini söylemez (sadece "kilitli" / "benim"): başka yolcunun kimliği sızmaz.
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]   // tarayıcı eski durumu önbellekten göstermesin
    public async Task<IActionResult> KoltukDurumlari(int id)
    {
        var ucus = await _db.Ucuslar.Where(u => u.Id == id)
            .Select(u => new
            {
                u.KalkisZamani, u.BusinessFiyat, u.EconomyFiyat,
                u.UcakTipi.BusinessDuzen, u.UcakTipi.EconomyDuzen
            })
            .FirstOrDefaultAsync();
        if (ucus is null)
            return NotFound(new { mesaj = "Uçuş bulunamadı." });

        var benimId = User.KullaniciId();      // ziyaretçide null
        var simdi = DateTime.UtcNow;

        var koltuklar = await _db.Koltuklar
            .Where(k => k.UcusId == id)
            .OrderBy(k => k.SiraNo).ThenBy(k => k.Harf)
            .Select(k => new
            {
                k.Id, k.SiraNo, k.Harf, k.Sinif,
                Dolu = k.Bilet != null,
                // Geçerli kilit: kayıt var VE bitis_zamani > now()  (DateTime.UtcNow → SQL now())
                KilitSahibi = k.KoltukKilidi != null && k.KoltukKilidi.BitisZamani > DateTime.UtcNow
                    ? (int?)k.KoltukKilidi.KullaniciId : null,
                KilitBitis = k.KoltukKilidi != null ? (DateTime?)k.KoltukKilidi.BitisZamani : null
            })
            .ToListAsync();

        var benimKilit = benimId is null ? null : koltuklar.FirstOrDefault(k => k.KilitSahibi == benimId);

        return Json(new
        {
            gecmis = ucus.KalkisZamani <= simdi,
            businessDuzen = ucus.BusinessDuzen,
            economyDuzen = ucus.EconomyDuzen,
            businessFiyat = ucus.BusinessFiyat,
            economyFiyat = ucus.EconomyFiyat,
            koltuklar = koltuklar.Select(k => new
            {
                id = k.Id,
                sira = k.SiraNo,
                harf = k.Harf.ToString(),
                sinif = k.Sinif,
                durum = k.Dolu ? "dolu"
                      : k.KilitSahibi is null ? "bos"
                      : k.KilitSahibi == benimId ? "benim"
                      : "kilitli"
            }),
            benimKilit = benimKilit is null ? null : new
            {
                koltukId = benimKilit.Id,
                // Uygulama ve DB aynı bilgisayarda: saatler aynı. Geri sayım için kalan saniye.
                kalanSaniye = (int)Math.Max(0, (benimKilit.KilitBitis!.Value - simdi).TotalSeconds)
            }
        });
    }

    // ------------------------------------------------------------------ AJAX #11: kilit al
    // POST /Bilet/Kilitle/123 → sadece Musteri (ziyaretçi 401, Personel/Admin 403)
    [HttpPost]
    [Authorize(Policy = Politikalar.MusteriIslemleri)]
    public async Task<IActionResult> Kilitle(int id)
    {
        var benimId = User.KullaniciId()!.Value;
        // Çoklu iş parçacığı T2: iki tarayıcıdan gelen istekler terminal logunda farklı thread numaralarıyla görünür
        _log.LogInformation("Kilitle BAŞLADI koltuk={Koltuk} kullanıcı={Kullanici} thread={Thread}",
            id, benimId, Environment.CurrentManagedThreadId);

        var koltuk = await _db.Koltuklar.Where(k => k.Id == id)
            .Select(k => new { k.Ucus.KalkisZamani, Dolu = k.Bilet != null, Etiket = k.SiraNo + k.Harf.ToString() })
            .FirstOrDefaultAsync();
        if (koltuk is null)
            return NotFound(new { mesaj = "Koltuk bulunamadı." });
        if (koltuk.KalkisZamani <= DateTime.UtcNow)
            return Conflict(new { mesaj = "Bu uçuş kalktı; koltuk seçilemez." });
        if (koltuk.Dolu)
            return Conflict(new { mesaj = $"{koltuk.Etiket} satılmış." });

        // Üç adım tek transaction: ya hepsi ya hiçbiri.
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            // 1) Kullanıcının başka bir koltuktaki eski kilidi bırakılır (kullanıcı başına tek kilit: uq_..._kullanici)
            await _db.KoltukKilitleri.Where(k => k.KullaniciId == benimId).ExecuteDeleteAsync();

            // 2) Bu koltukta süresi dolmuş bir kilit kaldıysa silinir (KilitTemizlikServisi henüz silmemiş olabilir)
            await _db.KoltukKilitleri.Where(k => k.KoltukId == id && k.BitisZamani <= DateTime.UtcNow).ExecuteDeleteAsync();

            // 3) Yeni kilit. Bitiş zamanı DB saatiyle: now() + N dakika. {..} değerleri SQL parametresidir (enjeksiyon yok).
            //    Aynı anda başka biri bu koltuğu kilitlediyse uq_koltuk_kilitleri_koltuk (23505) burada reddeder.
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO koltuk_kilitleri (koltuk_id, kullanici_id, bitis_zamani) VALUES ({id}, {benimId}, now() + make_interval(mins => {_kilitAyari.SureDakika}))");

            await tx.CommitAsync();
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation
                                           && ex.ConstraintName == "uq_koltuk_kilitleri_koltuk")
        {
            await tx.RollbackAsync();       // eski kilidim de geri gelir (1. adım geri alınır)
            _log.LogInformation("Kilitle REDDEDİLDİ (23505) koltuk={Koltuk} kullanıcı={Kullanici} thread={Thread}",
                id, benimId, Environment.CurrentManagedThreadId);
            return Conflict(new { mesaj = $"Başka bir yolcu {koltuk.Etiket} koltuğunu şu an seçiyor." });
        }

        _log.LogInformation("Kilitle BİTTİ koltuk={Koltuk} kullanıcı={Kullanici} thread={Thread}",
            id, benimId, Environment.CurrentManagedThreadId);   // await sonrası thread değişmiş olabilir (T1)

        return Ok(new
        {
            mesaj = $"{koltuk.Etiket} {_kilitAyari.SureDakika} dakika boyunca senin için ayrıldı.",
            koltukId = id,
            kalanSaniye = _kilitAyari.SureDakika * 60
        });
    }

    // ------------------------------------------------------------------ AJAX #11 / JS #14: kilidi bırak
    // POST /Bilet/KilidiBirak → "seçimi iptal" düğmesi veya sayfadan ayrılırken navigator.sendBeacon.
    // sendBeacon başlık ekleyemez: token FormData içinde __RequestVerificationToken alanı olarak gelir.
    [HttpPost]
    [Authorize(Policy = Politikalar.MusteriIslemleri)]
    public async Task<IActionResult> KilidiBirak()
    {
        var benimId = User.KullaniciId()!.Value;
        var silinen = await _db.KoltukKilitleri.Where(k => k.KullaniciId == benimId).ExecuteDeleteAsync();
        return Ok(new { mesaj = silinen > 0 ? "Koltuk seçimi bırakıldı." : "Bırakılacak seçim yoktu." });
    }

    // ------------------------------------------------------------------ AJAX #5: satın al
    // POST /Bilet/SatinAl → sadece Musteri. İstemciden sadece koltuk ve yolcu bilgisi gelir; kilit, fiyat ve
    // uçuş zamanı sunucuda yeniden kontrol edilir (JS'teki durum değiştirilebilir, güvenilmez).
    [HttpPost]
    [Authorize(Policy = Politikalar.MusteriIslemleri)]
    public async Task<IActionResult> SatinAl(SatinAlViewModel model)
    {
        var benimId = User.KullaniciId()!.Value;
        _log.LogInformation("SatinAl BAŞLADI koltuk={Koltuk} kullanıcı={Kullanici} thread={Thread}",
            model.KoltukId, benimId, Environment.CurrentManagedThreadId);

        if (!ModelState.IsValid)
            return BadRequest(new { mesaj = ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage });

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            // 1) Kilidi tüket: sadece bana ait ve süresi dolmamış kilit silinebilir. Silinen 0 ise kilit yok,
            //    başkasında ya da süresi doldu. Kontrol + silme tek SQL olduğu için arada başka bir istek araya giremez.
            var tuketilen = await _db.KoltukKilitleri
                .Where(k => k.KullaniciId == benimId && k.KoltukId == model.KoltukId && k.BitisZamani > DateTime.UtcNow)
                .ExecuteDeleteAsync();
            if (tuketilen == 0)
            {
                await tx.RollbackAsync();
                return Conflict(new { mesaj = "Koltuk seçiminin süresi doldu ya da koltuk sende değil. Lütfen koltuğu yeniden seç." });
            }

            // 2) Fiyat formdan değil, koltuğun sınıfına göre uçuştan okunur
            var koltuk = await _db.Koltuklar.Where(k => k.Id == model.KoltukId)
                .Select(k => new { k.Sinif, k.Ucus.BusinessFiyat, k.Ucus.EconomyFiyat, k.Ucus.KalkisZamani })
                .SingleAsync();
            var fiyat = koltuk.Sinif == "Business" ? koltuk.BusinessFiyat : koltuk.EconomyFiyat;
            if (koltuk.KalkisZamani <= DateTime.UtcNow || fiyat is null)
            {
                await tx.RollbackAsync();
                return Conflict(new { mesaj = "Bu uçuş için satış kapalı." });
            }

            // 3) Bilet
            var bilet = new Bilet
            {
                BiletNo      = YeniBiletNo(),
                KullaniciId  = benimId,
                KoltukId     = model.KoltukId,
                YolcuAdSoyad = model.YolcuAdSoyad.Trim(),
                YolcuTc      = model.YolcuTc,
                OdenenFiyat  = fiyat.Value          // satış anındaki fiyatın kaydı (bilinçli kopya)
            };
            _db.Biletler.Add(bilet);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            _log.LogInformation("SatinAl BİTTİ bilet={BiletNo} thread={Thread}", bilet.BiletNo, Environment.CurrentManagedThreadId);
            return Ok(new
            {
                mesaj = $"Biletin hazır! Bilet no: {bilet.BiletNo}",
                biletId = bilet.Id,
                biletNo = bilet.BiletNo,
                detayUrl = Url.Action(nameof(Detay), new { id = bilet.Id })
            });
        }
        // Son güvence: koltuğa aynı anda iki bilet yazılmaya çalışılırsa UNIQUE reddeder (kapasite aşılamaz)
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { ConstraintName: "uq_biletler_koltuk" })
        {
            await tx.RollbackAsync();
            return Conflict(new { mesaj = "Bu koltuk az önce satıldı." });
        }
        // Rastgele bilet numarası çakıştı (çok düşük olasılık). Geri alma kilidi de geri getirir; kullanıcı tekrar deneyebilir.
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { ConstraintName: "uq_biletler_bilet_no" })
        {
            await tx.RollbackAsync();
            return Conflict(new { mesaj = "Bilet numarası üretilemedi; lütfen Satın al düğmesine tekrar bas." });
        }
    }

    // UB + 10 karakter; karışan harfler (0/O, 1/I) yok. Kriptografik rastgele (tahmin edilemez).
    // 32^10 ≈ 10^15 olasılık; çakışırsa uq_biletler_bilet_no reddeder ve SatinAl 409 döner.
    private static string YeniBiletNo() =>
        "UB" + new string(RandomNumberGenerator.GetItems<char>("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 10));
}
