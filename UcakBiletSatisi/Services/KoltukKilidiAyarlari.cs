namespace UcakBiletSatisi.Services;

// appsettings.json → "KoltukKilidi": { "SureDakika": 10, "TemizlikSaniye": 60 }
// Options deseni: ayarlar koda gömülmez; demoda appsettings.Development.json'dan 1 dakikaya düşürülebilir.
public class KoltukKilidiAyarlari
{
    public const string Bolum = "KoltukKilidi";

    public int SureDakika { get; set; } = 10;       // bir müşterinin koltuğu tutabileceği süre
    public int TemizlikSaniye { get; set; } = 60;   // arka plan servisinin süresi dolmuş kilitleri silme aralığı
}
