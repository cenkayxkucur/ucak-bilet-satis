namespace UcakBiletSatisi.Services;

// appsettings.json → "KoltukKilidi": { "SureDakika": 10, "TemizlikSaniye": 60 }
// Options deseni: süreler koda gömülmez. Demo başlatma profili (Properties/launchSettings.json → "demo")
// ortam değişkeniyle süreyi 1 dakikaya düşürür: dotnet run --launch-profile demo
public class KoltukKilidiAyarlari
{
    public const string Bolum = "KoltukKilidi";

    public int SureDakika { get; set; } = 10;       // bir müşterinin koltuğu tutabileceği süre
    public int TemizlikSaniye { get; set; } = 60;   // arka plan servisinin süresi dolmuş kilitleri silme aralığı
}
