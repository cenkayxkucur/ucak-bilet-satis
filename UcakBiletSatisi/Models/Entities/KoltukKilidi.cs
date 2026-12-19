using System;
using System.Collections.Generic;

namespace UcakBiletSatisi.Models.Entities;

public partial class KoltukKilidi
{
    public int Id { get; set; }

    public int KoltukId { get; set; }

    public int KullaniciId { get; set; }

    public DateTime BitisZamani { get; set; }

    public virtual Koltuk Koltuk { get; set; } = null!;

    public virtual Kullanici Kullanici { get; set; } = null!;
}
