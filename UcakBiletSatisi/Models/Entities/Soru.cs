using System;
using System.Collections.Generic;

namespace UcakBiletSatisi.Models.Entities;

public partial class Soru
{
    public int Id { get; set; }

    public int KullaniciId { get; set; }

    public int? CevaplayanId { get; set; }

    public string SoruMetni { get; set; } = null!;

    public string? CevapMetni { get; set; }

    public DateTime SorulmaTarihi { get; set; }

    public DateTime? CevapTarihi { get; set; }

    public virtual Kullanici? Cevaplayan { get; set; }

    public virtual Kullanici Kullanici { get; set; } = null!;
}
