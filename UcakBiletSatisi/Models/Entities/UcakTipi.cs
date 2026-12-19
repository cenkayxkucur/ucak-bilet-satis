using System;
using System.Collections.Generic;

namespace UcakBiletSatisi.Models.Entities;

public partial class UcakTipi
{
    public int Id { get; set; }

    public string Ad { get; set; } = null!;

    public int BusinessSira { get; set; }

    public string? BusinessDuzen { get; set; }

    public int EconomySira { get; set; }

    public string? EconomyDuzen { get; set; }

    public virtual ICollection<Ucus> Ucuslar { get; set; } = new List<Ucus>();
}
