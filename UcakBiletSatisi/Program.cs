using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
{
    // GET dışındaki her istekte (POST/PUT/DELETE) anti-forgery token zorunlu (CSRF koruması).
    // Global olduğu için tek tek action'lara [ValidateAntiForgeryToken] yazmak gerekmez, unutulamaz.
    // AJAX isteklerinde token başlıkta gelir: wwwroot/js/site.js → $.ajaxSetup.
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());

    // Varsayılan kapalı yetkilendirme: her action giriş ister. Herkese açık sayfalar [AllowAnonymous] ile
    // tek tek açılır. Yetkisi yazılmamış yeni bir sayfa böylece açık değil, kapalı kalır.
    options.Filters.Add(new AuthorizeFilter());
});

// İsimli politikalar: hangi rolün neye erişeceği tek yerde tanımlanır, controller'lar sadece adı kullanır:
// [Authorize(Policy = Politikalar.YonetimEkibi)]. Rol listesi değişirse sadece burası değişir.
// Ad sabitleri: Services/KullaniciUzantilari.cs
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Politikalar.SadeceAdmin,      p => p.RequireRole(Roller.Admin))
    .AddPolicy(Politikalar.YonetimEkibi,     p => p.RequireRole(Roller.Admin, Roller.Personel))
    .AddPolicy(Politikalar.MusteriIslemleri, p => p.RequireRole(Roller.Musteri));

// Bağlantı dizesi: geliştirmede user-secrets'tan gelir (Git'te yok).
// Yoksa uygulama hemen, anlaşılır bir mesajla durur; ilk sorguda gizemli bir hata vermez.
var baglantiDizesi = builder.Configuration.GetConnectionString("UcakBilet")
    ?? throw new InvalidOperationException(
        "'UcakBilet' bağlantı dizesi bulunamadı. Kontrol: dotnet user-secrets list");

// DbContext Scoped kaydedilir: her HTTP isteği kendi context'ini alır, istek bitince atılır.
// DbContext thread-safe olmadığı için aynı nesne iki isteğe paylaştırılmaz.
builder.Services.AddDbContext<UcakBiletContext>(options => options.UseNpgsql(baglantiDizesi));

// ------------------------------------------------------------------ KOLTUK KİLİDİ
// Options deseni: appsettings.json "KoltukKilidi" bölümü → KoltukKilidiAyarlari.
// BiletController ve KilitTemizlikServisi bu değerleri IOptions<KoltukKilidiAyarlari> ile alır.
builder.Services.Configure<KoltukKilidiAyarlari>(builder.Configuration.GetSection(KoltukKilidiAyarlari.Bolum));

// Çoklu iş parçacığı T3: uygulama açık olduğu sürece arka planda çalışan kilit temizliği (Singleton yaşam süresi)
builder.Services.AddHostedService<KilitTemizlikServisi>();

// ------------------------------------------------------------------ AUTHENTICATION
// Kendi tablolarımız (kullanicilar/roller) + BCrypt + çerez. ASP.NET Identity kullanılmıyor: Identity kendi
// tablolarını code-first oluşturur; bu projede şema önce SQL ile tasarlandı (DB-First).
// Giriş/kayıt: Controllers/HesapController.cs
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath        = "/Hesap/Giris";             // giriş gerekiyorsa buraya (?ReturnUrl=... ile)
        options.AccessDeniedPath = "/Hesap/ErisimEngellendi";  // giriş var ama yetki yoksa (403)
        options.LogoutPath       = "/Hesap/Cikis";

        options.Cookie.Name         = "SkyBilet.Oturum";
        options.Cookie.HttpOnly     = true;                        // JS çereze erişemez (XSS ile çalınamaz)
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;   // sadece HTTPS'te gönderilir
        options.Cookie.SameSite     = SameSiteMode.Lax;            // başka sitelerden gelen POST'larda gönderilmez (CSRF'e ek katman)
        options.ExpireTimeSpan      = TimeSpan.FromHours(2);
        options.SlidingExpiration   = true;                        // aktif kullanıcının süresi yenilenir

        // AJAX isteğine giriş sayfasının HTML'i (302) dönmek anlamsız: jQuery bunu "başarılı" sanar.
        // jQuery her isteğe "X-Requested-With: XMLHttpRequest" ekler → AJAX ise 401/403 KODU dönülür (JS #10).
        options.Events.OnRedirectToLogin = ctx =>
        {
            if (AjaxMi(ctx.Request)) ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            else ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = ctx =>
        {
            if (AjaxMi(ctx.Request)) ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            else ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };

        // Her istekte çerezdeki rol DB ile karşılaştırılır: rol değişikliği ve hesap silinmesi
        // çerez süresinin dolmasını beklemeden etkili olur (Services/OturumDogrulayici.cs).
        options.Events.OnValidatePrincipal = OturumDogrulayici.DogrulaAsync;
    });

var app = builder.Build();

// Geliştirmede ayrıntılı hata sayfası; diğer ortamlarda kullanıcıya genel hata sayfası (Views/Shared/Error.cshtml)
// ve HSTS (tarayıcı bu siteye bir süre sadece HTTPS ile bağlanır).
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Kültür sabit tr-TR: sayı/tarih biçimleri ve model binding sunucunun Windows diline bağlı kalmasın
// (başka bir bilgisayarda İngilizce Windows'ta da aynı davranış).
app.UseRequestLocalization("tr-TR");

app.UseRouting();

// Sıra önemli: önce "kimsin?" (çerezi oku → User), sonra "yetkin var mı?" (User'ın rolüne bak).
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// jQuery'nin eklediği başlık: istek AJAX mı?
static bool AjaxMi(HttpRequest istek) => istek.Headers.XRequestedWith == "XMLHttpRequest";
