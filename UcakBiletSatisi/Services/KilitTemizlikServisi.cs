using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UcakBiletSatisi.Data;

namespace UcakBiletSatisi.Services;

// Çoklu iş parçacığı T3 — BackgroundService: HTTP isteklerinden bağımsız, uygulama açık olduğu sürece
// arka planda çalışan iş. Görevi sadece tablo temizliği: süresi dolmuş koltuk kilitlerini siler.
// Doğruluk bu servise bağlı değil: kilidi okuyan her sorgu "bitis_zamani > now()" koşuluyla süresi dolmuş
// kilidi zaten geçersiz sayar (BiletController.Koltuk.cs). Servis hiç çalışmasa da sistem doğru çalışır;
// sadece tabloda eski satırlar birikir. Kayıt: Program.cs → AddHostedService.
public class KilitTemizlikServisi : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<KilitTemizlikServisi> _log;
    private readonly KoltukKilidiAyarlari _ayarlar;

    // BackgroundService Singleton'dır, DbContext ise Scoped. Singleton'a DbContext enjekte edilirse tek bir
    // context uygulama boyunca yaşar ve farklı thread'lerden kullanılır ("captive dependency").
    // Bu yüzden context her turda IServiceScopeFactory ile kısa ömürlü bir scope içinde alınır.
    public KilitTemizlikServisi(IServiceScopeFactory scopeFactory, ILogger<KilitTemizlikServisi> log,
                                IOptions<KoltukKilidiAyarlari> ayarlar)
    {
        _scopeFactory = scopeFactory;
        _log = log;
        _ayarlar = ayarlar.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken durdurma)
    {
        _log.LogInformation("Kilit temizlik servisi başladı: her {Saniye} sn (thread {Thread})",
            _ayarlar.TemizlikSaniye, Environment.CurrentManagedThreadId);

        // PeriodicTimer: thread'i uyutmadan (await) belirli aralıkla tetiklenir; uygulama kapanınca durdurma token'ı ile biter.
        using var zamanlayici = new PeriodicTimer(TimeSpan.FromSeconds(_ayarlar.TemizlikSaniye));
        try
        {
            while (await zamanlayici.WaitForNextTickAsync(durdurma))
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<UcakBiletContext>();

                    // EF, sorgu içindeki DateTime.UtcNow'ı SQL'de now()'a çevirir: karar DB saatiyle verilir.
                    var silinen = await db.KoltukKilitleri
                        .Where(k => k.BitisZamani <= DateTime.UtcNow)
                        .ExecuteDeleteAsync(durdurma);

                    if (silinen > 0)
                        _log.LogInformation("Kilit temizliği: {Adet} süresi dolmuş kilit silindi (thread {Thread})",
                            silinen, Environment.CurrentManagedThreadId);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Bir turdaki hata (ör. DB kısa süre kapalı) servisi öldürmesin; sonraki turda tekrar denenir.
                    _log.LogWarning(ex, "Kilit temizliği başarısız; sonraki turda tekrar denenecek.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanıyor: normal çıkış
        }
    }
}
