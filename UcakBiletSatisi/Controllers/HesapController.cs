using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Models.Entities;
using UcakBiletSatisi.Models.ViewModels;
using UcakBiletSatisi.Services;

namespace UcakBiletSatisi.Controllers;

// Authentication ("kimsin?"): kayıt, giriş, çıkış. Program.cs'teki global AuthorizeFilter her sayfayı kapatır;
// giriş sayfasının kendisi kapalı olamayacağı için controller'ın tamamı [AllowAnonymous].
[AllowAnonymous]
public class HesapController : Controller
{
    // Kullanıcı bulunamadığında da BCrypt doğrulaması yapmak için sahte özet (uygulama açılışında bir kez).
    // Amaç: "böyle bir e-posta yok" cevabı "şifre yanlış" cevabından DAHA HIZLI dönmesin
    // (zamanlama farkından hangi e-postaların kayıtlı olduğu anlaşılamasın).
    private static readonly string SahteOzet = BCrypt.Net.BCrypt.HashPassword("sahte-sifre-zamanlama-esitleme", 11);

    private readonly UcakBiletContext _db;

    public HesapController(UcakBiletContext db) => _db = db;

    // ------------------------------------------------------------------ KAYIT
    // GET /Hesap/Kayit?returnUrl=/Bilet/Al/5?koltuk=12A
    public IActionResult Kayit(string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new KayitViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Kayit(KayitViewModel model, string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
            return View(model);

        // Rol formdan GELMEZ: herkes Musteri olarak başlar. Rol id ile değil ADIYLA bulunur.
        var musteriRolId = await _db.Roller.Where(r => r.Ad == Roller.Musteri).Select(r => r.Id).SingleAsync();

        var kullanici = new Kullanici
        {
            AdSoyad   = model.AdSoyad.Trim(),
            Email     = model.Email.Trim().ToLowerInvariant(),     // DB kuralı: küçük harf (ToLower değil: tr-TR'de I → ı)
            // Şifre ASLA düz metin saklanmaz: BCrypt = tuz (salt) + yavaş özet. 11 = maliyet (2^11 tur).
            SifreHash = BCrypt.Net.BCrypt.HashPassword(model.Sifre, workFactor: 11),
            RolId     = musteriRolId
            // KayitTarihi: DB'nin DEFAULT now() değeri
        };
        _db.Kullanicilar.Add(kullanici);

        try
        {
            await _db.SaveChangesAsync();
        }
        // "Bu e-posta var mı?" diye önceden bakmıyoruz (iki kişi aynı anda kayıt olabilir); UNIQUE kısıtı karar verir.
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "uq_kullanicilar_email" })
        {
            ModelState.AddModelError(nameof(model.Email), "Bu e-posta ile kayıtlı bir hesap var.");
            return View(model);
        }

        // Kayıt sonrası otomatik giriş → kaldığı sayfaya dönüş (ör. seçtiği koltuk)
        await OturumAc(kullanici.Id, kullanici.AdSoyad, kullanici.Email, Roller.Musteri, kalici: false);
        TempData["Basari"] = $"Hoş geldin {kullanici.AdSoyad}! Hesabın oluşturuldu.";
        return GuvenliDonus(returnUrl);
    }

    // GET /Hesap/EmailKullaniliyor?email=... → AJAX #1 (kayıt formunda alandan çıkınca)
    // Not: bu uç nokta bir e-postanın kayıtlı olup olmadığını söyler. Kayıt formu zaten aynı bilgiyi
    // verdiği için ek bir sızıntı değil; gerçek sistemde hız sınırlama (rate limiting) eklenirdi.
    [HttpGet]
    public async Task<IActionResult> EmailKullaniliyor(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return Json(new { kullaniliyor = false });

        var normal = email.Trim().ToLowerInvariant();
        var kayitli = await _db.Kullanicilar.AnyAsync(k => k.Email == normal);
        return Json(new { kullaniliyor = kayitli });
    }

    // ------------------------------------------------------------------ GİRİŞ
    public IActionResult Giris(string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new GirisViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Giris(GirisViewModel model, string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
            return View(model);

        var email = model.Email.Trim().ToLowerInvariant();
        var kullanici = await _db.Kullanicilar
            .Where(k => k.Email == email)
            .Select(k => new { k.Id, k.AdSoyad, k.Email, k.SifreHash, RolAdi = k.Rol.Ad })
            .FirstOrDefaultAsync();

        // Kullanıcı yoksa da sahte özetle doğrulama yapılır (süre eşitlenir); sonuç yine "hatalı".
        var sifreDogru = BCrypt.Net.BCrypt.Verify(model.Sifre, kullanici?.SifreHash ?? SahteOzet);

        if (kullanici is null || !sifreDogru)
        {
            // Hangisinin yanlış olduğunu SÖYLEMİYORUZ (e-posta mı şifre mi): hesap tahmini zorlaşır.
            ModelState.AddModelError("", "E-posta veya şifre hatalı.");
            return View(model);
        }

        await OturumAc(kullanici.Id, kullanici.AdSoyad, kullanici.Email, kullanici.RolAdi, model.BeniHatirla);
        return GuvenliDonus(returnUrl);
    }

    // ------------------------------------------------------------------ ÇIKIŞ (POST: CSRF ile zorla çıkış yaptırılamasın)
    [HttpPost]
    public async Task<IActionResult> Cikis()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);   // çerezi siler
        TempData["Basari"] = "Çıkış yapıldı.";
        return RedirectToAction("Index", "Home");
    }

    // GET /Hesap/ErisimEngellendi → 403 sayfası (giriş yapmış ama yetkisi yok)
    public IActionResult ErisimEngellendi()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    // ------------------------------------------------------------------ yardımcılar

    // Kimlik = claim listesi. Çereze şifrelenip imzalanarak yazılır (HttpOnly: JS okuyamaz).
    private async Task OturumAc(int id, string adSoyad, string email, string rol, bool kalici)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, id.ToString()),
            new(ClaimTypes.Name, adSoyad),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Role, rol)          // [Authorize(Roles=...)] ve politikalar bunu okur
        };
        var kimlik = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(kimlik),
            new AuthenticationProperties { IsPersistent = kalici });   // "beni hatırla": tarayıcı kapanınca da kalsın
    }

    // Open redirect koruması: returnUrl SADECE bu sitenin içindeki bir adres olabilir.
    // "https://kotu-site.com" veya "//kotu-site.com" gelirse ana sayfaya dönülür.
    private IActionResult GuvenliDonus(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
}
