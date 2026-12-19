using Microsoft.EntityFrameworkCore;
using UcakBiletSatisi.Data;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Global filtre: GET dışındaki her istekte (POST/PUT/DELETE) anti-forgery token zorunlu.
// Her action'a [ValidateAntiForgeryToken] yazmayı unutmak artık mümkün değil.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

// Bağlantı dizesi: geliştirmede user-secrets'tan gelir (Git'te yok).
// Yoksa uygulama hemen, anlaşılır bir mesajla durur; ilk sorguda gizemli bir hata vermez.
var baglantiDizesi = builder.Configuration.GetConnectionString("UcakBilet")
    ?? throw new InvalidOperationException(
        "'UcakBilet' bağlantı dizesi bulunamadı. Kontrol: dotnet user-secrets list");

// DbContext Scoped olarak kaydedilir: her HTTP isteği kendi context'ini alır
// (DbContext thread-safe değil; Faz 1'de konuştuğumuz yaşam süresi kuralı).
builder.Services.AddDbContext<UcakBiletContext>(options => options.UseNpgsql(baglantiDizesi));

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

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
