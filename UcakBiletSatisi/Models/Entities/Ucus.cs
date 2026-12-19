using System;
using System.Collections.Generic;

namespace UcakBiletSatisi.Models.Entities;

public partial class Ucus
{
    public int Id { get; set; }

    public string UcusKodu { get; set; } = null!;

    public int HavayoluId { get; set; }

    public int UcakTipiId { get; set; }

    public string KalkisSehir { get; set; } = null!;

    public string VarisSehir { get; set; } = null!;

    public DateTime KalkisZamani { get; set; }

    public DateTime VarisZamani { get; set; }

    public decimal? BusinessFiyat { get; set; }

    public decimal? EconomyFiyat { get; set; }

    public virtual Havayolu Havayolu { get; set; } = null!;

    public virtual ICollection<Koltuk> Koltuklar { get; set; } = new List<Koltuk>();

    public virtual UcakTipi UcakTipi { get; set; } = null!;
}
