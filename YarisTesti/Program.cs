// =====================================================================
// YarisTesti — çoklu iş parçacığı T4: N görev aynı anda aynı koltuğa saldırır; veritabanı kısıtı sadece 1'ine izin verir.
// Çalıştırma (repo kökünde):  dotnet run --project YarisTesti -- 20
//
// Neyi kanıtlar?
//  - Uygulamada C# lock / static sözlük YOK; yarışları PostgreSQL'in UNIQUE kısıtları çözüyor.
//  - Her görev kendi DbContext'i ve kendi bağlantısıyla çalışır (DbContext thread-safe değildir).
//  - Görevler bir "başlama kapısı" (TaskCompletionSource) önünde bekletilip aynı anda salınır → gerçek yarış.
//
// Senaryo 1 — KİLİT yarışı:  N farklı müşteri aynı koltuğu kilitlemeye çalışır → uq_koltuk_kilitleri_koltuk
// Senaryo 2 — SATIŞ yarışı:  N farklı müşteri aynı koltuğa bilet yazmaya çalışır → uq_biletler_koltuk
// Test için geçici kullanıcılar (yaris.N@ucakbilet.test) oluşturulur; test verisinin tamamı sonunda silinir.
// =====================================================================
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Models.Entities;

var n = args.Length > 0 && int.TryParse(args[0], out var a) && a >= 2 ? a : 20;

// Web projesiyle aynı user-secrets kaydı (aynı UserSecretsId). typeof(Program) değil: web projesinde de bir Program var.
var ayarlar = new ConfigurationBuilder().AddUserSecrets(System.Reflection.Assembly.GetExecutingAssembly()).Build();
var baglanti = ayarlar.GetConnectionString("UcakBilet")
    ?? throw new InvalidOperationException("UcakBilet bağlantı dizesi yok (dotnet user-secrets list --project UcakBiletSatisi)");
var secenekler = new DbContextOptionsBuilder<UcakBiletContext>().UseNpgsql(baglanti).Options;

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine($"=== YarisTesti: {n} eş zamanlı görev ===\n");

await using var hazirlik = new UcakBiletContext(secenekler);

// Hedef: kalkışı ilerideki ilk uçuşta, bileti ve geçerli kilidi olmayan ilk koltuk
var koltuk = await hazirlik.Koltuklar
    .Where(k => k.Ucus.KalkisZamani > DateTime.UtcNow && k.Bilet == null
             && (k.KoltukKilidi == null || k.KoltukKilidi.BitisZamani <= DateTime.UtcNow))
    .OrderBy(k => k.Ucus.KalkisZamani).ThenBy(k => k.SiraNo).ThenBy(k => k.Harf)
    .Select(k => new { k.Id, Etiket = k.SiraNo + k.Harf.ToString(), k.Ucus.UcusKodu })
    .FirstAsync();
Console.WriteLine($"Hedef koltuk: {koltuk.UcusKodu} {koltuk.Etiket} (id {koltuk.Id})");

// Geçici test müşterileri (kilit tablosunda kullanici_id de UNIQUE: her görevin ayrı kullanıcısı olmalı)
var musteriRolId = await hazirlik.Roller.Where(r => r.Ad == "Musteri").Select(r => r.Id).SingleAsync();
var kullanicilar = Enumerable.Range(1, n).Select(i => new Kullanici
{
    AdSoyad = $"Yarış Testi {i}",
    Email = $"yaris.{i}@ucakbilet.test",
    SifreHash = "-",                         // giriş yapılmayacak geçici hesap
    RolId = musteriRolId
}).ToList();
hazirlik.Kullanicilar.AddRange(kullanicilar);
await hazirlik.SaveChangesAsync();
var kullaniciIdleri = kullanicilar.Select(k => k.Id).ToList();

try
{
    await Yaris("Senaryo 1 — KİLİT yarışı", kullaniciIdleri, async (db, kullaniciId) =>
    {
        db.KoltukKilitleri.Add(new KoltukKilidi
        {
            KoltukId = koltuk.Id,
            KullaniciId = kullaniciId,
            BitisZamani = DateTime.UtcNow.AddMinutes(10)
        });
        await db.SaveChangesAsync();
    });

    // Satış yarışından önce kilidi kaldır (gerçek akışta satın alan, kilidi tüketen kişidir;
    // burada sadece biletler.koltuk_id UNIQUE kısıtını ayrıca kanıtlıyoruz)
    await hazirlik.KoltukKilitleri.Where(k => k.KoltukId == koltuk.Id).ExecuteDeleteAsync();

    await Yaris("Senaryo 2 — SATIŞ yarışı", kullaniciIdleri, async (db, kullaniciId) =>
    {
        db.Biletler.Add(new Bilet
        {
            BiletNo = "YR" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(),
            KullaniciId = kullaniciId,
            KoltukId = koltuk.Id,
            YolcuAdSoyad = "Yarış Testi",
            YolcuTc = "10000000146",
            OdenenFiyat = 1
        });
        await db.SaveChangesAsync();
    });

    var kilitSayisi = await hazirlik.KoltukKilitleri.CountAsync(k => k.KoltukId == koltuk.Id);
    var biletSayisi = await hazirlik.Biletler.CountAsync(b => b.KoltukId == koltuk.Id);
    Console.WriteLine($"DB son durum: bu koltukta {biletSayisi} bilet (beklenen 1), {kilitSayisi} kilit (beklenen 0)");
}
finally
{
    // Temizlik: test biletleri, sonra test kullanıcıları (kilitleri CASCADE ile gider)
    await hazirlik.Biletler.Where(b => kullaniciIdleri.Contains(b.KullaniciId)).ExecuteDeleteAsync();
    var silinen = await hazirlik.Kullanicilar.Where(k => kullaniciIdleri.Contains(k.Id)).ExecuteDeleteAsync();
    Console.WriteLine($"\nTemizlik: {silinen} geçici test kullanıcısı ve test verisi silindi.");
}

// ---------------------------------------------------------------------
async Task Yaris(string baslik, List<int> idler, Func<UcakBiletContext, int, Task> islem)
{
    Console.WriteLine($"\n--- {baslik} ---");
    var kapi = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var hazir = 0;

    var gorevler = idler.Select((kullaniciId, sira) => Task.Run(async () =>
    {
        // Her görev KENDİ DbContext'i ve KENDİ bağlantısı (DbContext thread-safe değil)
        await using var db = new UcakBiletContext(secenekler);
        await db.Database.OpenConnectionAsync();        // bağlantı yarıştan ÖNCE açılsın
        Interlocked.Increment(ref hazir);
        await kapi.Task;                                // herkes burada bekler…

        var sure = Stopwatch.StartNew();
        try
        {
            await islem(db, kullaniciId);
            return new Sonuc(sira + 1, Environment.CurrentManagedThreadId, true, "kabul edildi", sure.ElapsedMilliseconds);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } p)
        {
            return new Sonuc(sira + 1, Environment.CurrentManagedThreadId, false, $"23505 {p.ConstraintName}", sure.ElapsedMilliseconds);
        }
    })).ToList();

    while (Volatile.Read(ref hazir) < idler.Count) await Task.Delay(10);   // tüm bağlantılar açıldı
    var toplam = Stopwatch.StartNew();
    kapi.SetResult();                                                     // …ve aynı anda salınır
    var sonuclar = await Task.WhenAll(gorevler);
    toplam.Stop();

    foreach (var s in sonuclar.OrderBy(s => s.Gorev))
        Console.WriteLine($"  görev {s.Gorev,2} · thread {s.Thread,3} · {s.Sure,4} ms · {(s.Basarili ? "✔" : "✘")} {s.Aciklama}");

    var kazanan = sonuclar.Count(s => s.Basarili);
    var farkliThread = sonuclar.Select(s => s.Thread).Distinct().Count();
    Console.WriteLine($"  SONUÇ: {kazanan} başarılı, {sonuclar.Length - kazanan} reddedildi · {farkliThread} farklı thread · toplam {toplam.ElapsedMilliseconds} ms");
    Console.WriteLine(kazanan == 1 ? "  ✔ Beklenen: tam olarak 1 kazanan." : "  ✘ BEKLENMEYEN sonuç!");
}

record Sonuc(int Gorev, int Thread, bool Basarili, string Aciklama, long Sure);
