using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using UcakBiletSatisi.Models.Entities;

namespace UcakBiletSatisi.Data;

public partial class UcakBiletContext : DbContext
{
    public UcakBiletContext(DbContextOptions<UcakBiletContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Bilet> Biletler { get; set; }

    public virtual DbSet<Havayolu> Havayollari { get; set; }

    public virtual DbSet<Koltuk> Koltuklar { get; set; }

    public virtual DbSet<KoltukKilidi> KoltukKilitleri { get; set; }

    public virtual DbSet<Kullanici> Kullanicilar { get; set; }

    public virtual DbSet<Rol> Roller { get; set; }

    public virtual DbSet<Soru> Sorular { get; set; }

    public virtual DbSet<UcakTipi> UcakTipleri { get; set; }

    public virtual DbSet<Ucus> Ucuslar { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Bilet>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("biletler_pkey");

            entity.ToTable("biletler");

            entity.HasIndex(e => e.KullaniciId, "idx_biletler_kullanici");

            entity.HasIndex(e => e.BiletNo, "uq_biletler_bilet_no").IsUnique();

            entity.HasIndex(e => e.KoltukId, "uq_biletler_koltuk").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.BiletNo)
                .HasMaxLength(12)
                .HasColumnName("bilet_no");
            entity.Property(e => e.KoltukId).HasColumnName("koltuk_id");
            entity.Property(e => e.KullaniciId).HasColumnName("kullanici_id");
            entity.Property(e => e.OdenenFiyat)
                .HasPrecision(10, 2)
                .HasColumnName("odenen_fiyat");
            entity.Property(e => e.SatinAlmaTarihi)
                .HasDefaultValueSql("now()")
                .HasColumnName("satin_alma_tarihi");
            entity.Property(e => e.YolcuAdSoyad)
                .HasMaxLength(100)
                .HasColumnName("yolcu_ad_soyad");
            entity.Property(e => e.YolcuTc)
                .HasMaxLength(11)
                .IsFixedLength()
                .HasColumnName("yolcu_tc");

            entity.HasOne(d => d.Koltuk).WithOne(p => p.Bilet)
                .HasForeignKey<Bilet>(d => d.KoltukId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_biletler_koltuk");

            entity.HasOne(d => d.Kullanici).WithMany(p => p.Biletler)
                .HasForeignKey(d => d.KullaniciId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_biletler_kullanici");
        });

        modelBuilder.Entity<Havayolu>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("havayollari_pkey");

            entity.ToTable("havayollari");

            entity.HasIndex(e => e.IataKodu, "uq_havayollari_iata").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.Ad)
                .HasMaxLength(100)
                .HasColumnName("ad");
            entity.Property(e => e.IataKodu)
                .HasMaxLength(2)
                .IsFixedLength()
                .HasColumnName("iata_kodu");
        });

        modelBuilder.Entity<Koltuk>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("koltuklar_pkey");

            entity.ToTable("koltuklar");

            entity.HasIndex(e => new { e.UcusId, e.SiraNo, e.Harf }, "uq_koltuklar_ucus_sira_harf").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.Harf)
                .HasMaxLength(1)
                .HasColumnName("harf");
            entity.Property(e => e.Sinif)
                .HasMaxLength(10)
                .HasColumnName("sinif");
            entity.Property(e => e.SiraNo).HasColumnName("sira_no");
            entity.Property(e => e.UcusId).HasColumnName("ucus_id");

            entity.HasOne(d => d.Ucus).WithMany(p => p.Koltuklar)
                .HasForeignKey(d => d.UcusId)
                .HasConstraintName("fk_koltuklar_ucus");
        });

        modelBuilder.Entity<KoltukKilidi>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("koltuk_kilitleri_pkey");

            entity.ToTable("koltuk_kilitleri");

            entity.HasIndex(e => e.KoltukId, "uq_koltuk_kilitleri_koltuk").IsUnique();

            entity.HasIndex(e => e.KullaniciId, "uq_koltuk_kilitleri_kullanici").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.BitisZamani).HasColumnName("bitis_zamani");
            entity.Property(e => e.KoltukId).HasColumnName("koltuk_id");
            entity.Property(e => e.KullaniciId).HasColumnName("kullanici_id");

            entity.HasOne(d => d.Koltuk).WithOne(p => p.KoltukKilidi)
                .HasForeignKey<KoltukKilidi>(d => d.KoltukId)
                .HasConstraintName("fk_koltuk_kilitleri_koltuk");

            entity.HasOne(d => d.Kullanici).WithOne(p => p.KoltukKilidi)
                .HasForeignKey<KoltukKilidi>(d => d.KullaniciId)
                .HasConstraintName("fk_koltuk_kilitleri_kullanici");
        });

        modelBuilder.Entity<Kullanici>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("kullanicilar_pkey");

            entity.ToTable("kullanicilar");

            entity.HasIndex(e => e.RolId, "idx_kullanicilar_rol");

            entity.HasIndex(e => e.Email, "uq_kullanicilar_email").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.AdSoyad)
                .HasMaxLength(100)
                .HasColumnName("ad_soyad");
            entity.Property(e => e.Email)
                .HasMaxLength(150)
                .HasColumnName("email");
            entity.Property(e => e.KayitTarihi)
                .HasDefaultValueSql("now()")
                .HasColumnName("kayit_tarihi");
            entity.Property(e => e.RolId).HasColumnName("rol_id");
            entity.Property(e => e.SifreHash)
                .HasMaxLength(100)
                .HasColumnName("sifre_hash");

            entity.HasOne(d => d.Rol).WithMany(p => p.Kullanicilar)
                .HasForeignKey(d => d.RolId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_kullanicilar_rol");
        });

        modelBuilder.Entity<Rol>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("roller_pkey");

            entity.ToTable("roller");

            entity.HasIndex(e => e.Ad, "uq_roller_ad").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.Ad)
                .HasMaxLength(20)
                .HasColumnName("ad");
        });

        modelBuilder.Entity<Soru>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("sorular_pkey");

            entity.ToTable("sorular");

            entity.HasIndex(e => e.CevaplayanId, "idx_sorular_cevaplayan");

            entity.HasIndex(e => e.KullaniciId, "idx_sorular_kullanici");

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.CevapMetni)
                .HasMaxLength(2000)
                .HasColumnName("cevap_metni");
            entity.Property(e => e.CevapTarihi).HasColumnName("cevap_tarihi");
            entity.Property(e => e.CevaplayanId).HasColumnName("cevaplayan_id");
            entity.Property(e => e.KullaniciId).HasColumnName("kullanici_id");
            entity.Property(e => e.SoruMetni)
                .HasMaxLength(1000)
                .HasColumnName("soru_metni");
            entity.Property(e => e.SorulmaTarihi)
                .HasDefaultValueSql("now()")
                .HasColumnName("sorulma_tarihi");

            entity.HasOne(d => d.Cevaplayan).WithMany(p => p.CevapladigiSorular)
                .HasForeignKey(d => d.CevaplayanId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_sorular_cevaplayan");

            entity.HasOne(d => d.Kullanici).WithMany(p => p.SorduguSorular)
                .HasForeignKey(d => d.KullaniciId)
                .HasConstraintName("fk_sorular_kullanici");
        });

        modelBuilder.Entity<UcakTipi>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("ucak_tipleri_pkey");

            entity.ToTable("ucak_tipleri");

            entity.HasIndex(e => e.Ad, "uq_ucak_tipleri_ad").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.Ad)
                .HasMaxLength(60)
                .HasColumnName("ad");
            entity.Property(e => e.BusinessDuzen)
                .HasMaxLength(15)
                .HasColumnName("business_duzen");
            entity.Property(e => e.BusinessSira).HasColumnName("business_sira");
            entity.Property(e => e.EconomyDuzen)
                .HasMaxLength(15)
                .HasColumnName("economy_duzen");
            entity.Property(e => e.EconomySira).HasColumnName("economy_sira");
        });

        modelBuilder.Entity<Ucus>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("ucuslar_pkey");

            entity.ToTable("ucuslar");

            entity.HasIndex(e => e.HavayoluId, "idx_ucuslar_havayolu");

            entity.HasIndex(e => e.UcakTipiId, "idx_ucuslar_ucak_tipi");

            entity.HasIndex(e => new { e.UcusKodu, e.KalkisZamani }, "uq_ucuslar_kod_zaman").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.BusinessFiyat)
                .HasPrecision(10, 2)
                .HasColumnName("business_fiyat");
            entity.Property(e => e.EconomyFiyat)
                .HasPrecision(10, 2)
                .HasColumnName("economy_fiyat");
            entity.Property(e => e.HavayoluId).HasColumnName("havayolu_id");
            entity.Property(e => e.KalkisSehir)
                .HasMaxLength(50)
                .HasColumnName("kalkis_sehir");
            entity.Property(e => e.KalkisZamani).HasColumnName("kalkis_zamani");
            entity.Property(e => e.UcakTipiId).HasColumnName("ucak_tipi_id");
            entity.Property(e => e.UcusKodu)
                .HasMaxLength(10)
                .HasColumnName("ucus_kodu");
            entity.Property(e => e.VarisSehir)
                .HasMaxLength(50)
                .HasColumnName("varis_sehir");
            entity.Property(e => e.VarisZamani).HasColumnName("varis_zamani");

            entity.HasOne(d => d.Havayolu).WithMany(p => p.Ucuslar)
                .HasForeignKey(d => d.HavayoluId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_ucuslar_havayolu");

            entity.HasOne(d => d.UcakTipi).WithMany(p => p.Ucuslar)
                .HasForeignKey(d => d.UcakTipiId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_ucuslar_ucak_tipi");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
