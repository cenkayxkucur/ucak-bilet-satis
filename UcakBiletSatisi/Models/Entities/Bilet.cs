using System;
using System.Collections.Generic;

namespace UcakBiletSatisi.Models.Entities;

public partial class Bilet
{
    public int Id { get; set; }

    public string BiletNo { get; set; } = null!;

    public int KullaniciId { get; set; }

    public int KoltukId { get; set; }

    public string YolcuAdSoyad { get; set; } = null!;

    public string YolcuTc { get; set; } = null!;

    public decimal OdenenFiyat { get; set; }

    public DateTime SatinAlmaTarihi { get; set; }

    public virtual Koltuk Koltuk { get; set; } = null!;

    public virtual Kullanici Kullanici { get; set; } = null!;
}
