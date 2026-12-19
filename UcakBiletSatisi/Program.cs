using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Global filtre: GET dışındaki her istekte (POST/PUT/DELETE) anti-forgery token zorunlu.
// Her action'a [ValidateAntiForgeryToken] yazmayı unutmak artık mümkün değil.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());

    // Faz 6 — "VARSAYILAN KAPALI": her action giriş ister. Herkese açık olanlar [AllowAnonymous] ile
    // TEK TEK açılır. Yeni bir controller yazıp yetkiyi unutursak sayfa açık kalmaz, kapalı kalır.
    options.Filters.Add(new AuthorizeFilter());
});

// Faz 6 — İsimli politikalar: kural TEK YERDE. Controller'da [Authorize(Policy = Politikalar.YonetimEkibi)].
// [Authorize(Roles = "Admin,Personel")] de aynı işi yapar; ama rol listesi her controller'a ayrı ayrı yazılır,
// değişince hepsini bulmak gerekir. Politikada sadece burası değişir.
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Politikalar.SadeceAdmin,      p => p.RequireRole(Roller.Admin))
    .AddPolicy(Politikalar.YonetimEkibi,     p => p.RequireRole(Roller.Admin, Roller.Personel))
    .AddPolicy(Politikalar.MusteriIslemleri, p => p.RequireRole(Roller.Musteri));

// Bağlantı dizesi: geliştirmede user-secrets'tan gelir (Git'te yok).
// Yoksa uygulama hemen, anlaşılır bir mesajla durur; ilk sorguda gizemli bir hata vermez.
var baglantiDizesi = builder.Configuration.GetConnectionString("UcakBilet")
    ?? throw new InvalidOperationException(
        "'UcakBilet' bağlantı dizesi bulunamadı. Kontrol: dotnet user-secrets list");

// DbContext Scoped olarak kaydedilir: her HTTP isteği kendi context'ini alır
// (DbContext thread-safe değil; Faz 1'de konuştuğumuz yaşam süresi kuralı).
builder.Services.AddDbContext<UcakBiletContext>(options => options.UseNpgsql(baglantiDizesi));

// ------------------------------------------------------------------ KOLTUK KİLİDİ (Faz 7)
// Options deseni: appsettings.json "KoltukKilidi" bölümü → KoltukKilidiAyarlari (controller'a IOptions ile gelir)
builder.Services.Configure<KoltukKilidiAyarlari>(builder.Configuration.GetSection(KoltukKilidiAyarlari.Bolum));

// 🧵 T3: uygulama açık olduğu sürece arka planda çalışan temizlik işi (Singleton yaşam süresi)
builder.Services.AddHostedService<KilitTemizlikServisi>();

// ------------------------------------------------------------------ AUTHENTICATION (Faz 5)
// Kendi tablolarımız (kullanicilar/roller) + BCrypt + çerez. ASP.NET Identity kullanılmıyor (DB-First uyumu).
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

        // Faz 8: rol değişikliği / hesap silinmesi çerez süresini beklemeden etkili olsun (Services/OturumDogrulayici.cs)
        options.Events.OnValidatePrincipal = OturumDogrulayici.DogrulaAsync;
    });

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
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
