using System;
using System.Collections.Generic;

namespace UcakBiletSatisi.Models.Entities;

public partial class Havayolu
{
    public int Id { get; set; }

    public string Ad { get; set; } = null!;

    public string IataKodu { get; set; } = null!;

    public virtual ICollection<Ucus> Ucuslar { get; set; } = new List<Ucus>();
}
