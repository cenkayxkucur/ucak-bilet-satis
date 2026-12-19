using System;
using System.Collections.Generic;

namespace UcakBiletSatisi.Models.Entities;

public partial class Koltuk
{
    public int Id { get; set; }

    public int UcusId { get; set; }

    public int SiraNo { get; set; }

    public char Harf { get; set; }

    public string Sinif { get; set; } = null!;

    public virtual Bilet? Bilet { get; set; }

    public virtual KoltukKilidi? KoltukKilidi { get; set; }

    public virtual Ucus Ucus { get; set; } = null!;
}
