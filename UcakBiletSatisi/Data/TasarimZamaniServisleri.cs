using Microsoft.EntityFrameworkCore.Design;

namespace UcakBiletSatisi.Data;

// Sadece "dotnet ef" komutları çalışırken kullanılır; uygulama çalışırken devreye girmez.
// EF araçları, projede IDesignTimeServices'i uygulayan sınıfı kendisi bulur.
public class TasarimZamaniServisleri : IDesignTimeServices
{
    public void ConfigureDesignTimeServices(IServiceCollection services)
        => services.AddSingleton<IPluralizer, TurkcePluralizer>();   // İngilizce kural yerine bizimki
}

// Tablo adlarımız Türkçe çoğul; EF'nin varsayılan kuralı İngilizce olduğu için bunları doğru tekilleştiremez.
// Scaffold sınıf ve koleksiyon adlarını bu sınıfa sorar:
//   Singularize("Biletler") → "Bilet"     (sınıf adı: tek bir bilet)
//   Pluralize("Bilet")      → "Biletler"  (DbSet ve koleksiyon adı)
public class TurkcePluralizer : IPluralizer
{
    private static readonly Dictionary<string, string> CogulTekil = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Roller"]          = "Rol",
        ["Kullanicilar"]    = "Kullanici",
        ["Havayollari"]     = "Havayolu",
        ["UcakTipleri"]     = "UcakTipi",
        ["Ucuslar"]         = "Ucus",
        ["Koltuklar"]       = "Koltuk",
        ["KoltukKilitleri"] = "KoltukKilidi",
        ["Biletler"]        = "Bilet",
        ["Sorular"]         = "Soru",
        // sorular tablosunda kullanicilar'a giden iki FK var (soran, cevaplayan); Kullanici sınıfındaki
        // iki koleksiyonun ayırt edilebilir adları:
        ["SorduguSorular"]     = "SoruKullanici",
        ["CevapladigiSorular"] = "SoruCevaplayan",
    };

    // Aynı sözlüğün ters yönü (tekil → çoğul); iki kez yazmamak için üretiliyor
    private static readonly Dictionary<string, string> TekilCogul =
        CogulTekil.ToDictionary(x => x.Value, x => x.Key, StringComparer.OrdinalIgnoreCase);

    public string Singularize(string identifier) => Bul(CogulTekil, identifier);
    public string Pluralize(string identifier)   => Bul(TekilCogul, identifier);

    // Sözlükte olmayan adlar olduğu gibi kalır (İngilizce kurala düşmez)
    private static string Bul(Dictionary<string, string> sozluk, string ad)
    {
        if (string.IsNullOrEmpty(ad)) return ad;
        var anahtar = ad.Replace("_", "");            // "ucak_tipleri" de "UcakTipleri" de bulunsun
        return sozluk.TryGetValue(anahtar, out var sonuc) ? sonuc : ad;
    }
}