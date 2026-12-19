using System;
using System.Collections.Generic;

namespace UcakBiletSatisi.Models.Entities;

public partial class Rol
{
    public int Id { get; set; }

    public string Ad { get; set; } = null!;

    public virtual ICollection<Kullanici> Kullanicilar { get; set; } = new List<Kullanici>();
}
