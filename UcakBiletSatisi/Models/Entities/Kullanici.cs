using System;
using System.Collections.Generic;

namespace UcakBiletSatisi.Models.Entities;

public partial class Kullanici
{
    public int Id { get; set; }

    public string AdSoyad { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string SifreHash { get; set; } = null!;

    public int RolId { get; set; }

    public DateTime KayitTarihi { get; set; }

    public virtual ICollection<Bilet> Biletler { get; set; } = new List<Bilet>();

    public virtual ICollection<Soru> CevapladigiSorular { get; set; } = new List<Soru>();

    public virtual KoltukKilidi? KoltukKilidi { get; set; }

    public virtual Rol Rol { get; set; } = null!;

    public virtual ICollection<Soru> SorduguSorular { get; set; } = new List<Soru>();
}
