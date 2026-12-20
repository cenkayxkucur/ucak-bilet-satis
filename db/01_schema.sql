-- =====================================================================
-- 01_schema.sql — Uçak Bilet Satış Sistemi veritabanı şeması (DB-First)
-- Çalıştırma: pgAdmin → ucakbilet → Query Tool → bu dosya → F5
-- DİKKAT: Bu dosya tüm tabloları SİLİP yeniden kurar; içlerindeki veri kaybolur.
--         Sonrasında verileri geri koymak için 02_seed.sql çalıştırılır.
-- =====================================================================

BEGIN;  -- Hepsi ya tamamen kurulur ya hiç kurulmaz (transaction içinde DDL)

-- Yeniden çalıştırılabilsin diye eski tabloları kaldır.
-- CASCADE kullanmıyoruz: listede olmayan bir nesne bu tablolara bağlıysa
-- sessizce silinmesin, hata versin.
DROP TABLE IF EXISTS sorular, biletler, koltuk_kilitleri, koltuklar,
                     ucuslar, ucak_tipleri, havayollari, kullanicilar, roller;

--ROLLER

CREATE TABLE roller (
    id  integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ad  varchar(20) NOT NULL,
    CONSTRAINT uq_roller_ad UNIQUE (ad)
);

--KULLANICILAR

CREATE TABLE kullanicilar (
    id            integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ad_soyad      varchar(100) NOT NULL,
    email         varchar(150) NOT NULL,
    sifre_hash    varchar(100) NOT NULL,                 -- BCrypt özeti 60 karakter
    rol_id        integer      NOT NULL,
    kayit_tarihi  timestamptz  NOT NULL DEFAULT now(),   -- değeri DB'nin saati verir
    CONSTRAINT uq_kullanicilar_email UNIQUE (email),
    -- Küçük harf + e-posta biçimi tek kuralda. lower() kullanmıyoruz: tr-TR'de lower('I') = 'ı'
    CONSTRAINT ck_kullanicilar_email
        CHECK (email ~ '^[a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,}$'),
    CONSTRAINT fk_kullanicilar_rol
        FOREIGN KEY (rol_id) REFERENCES roller (id) ON DELETE RESTRICT  -- kullanıcısı olan rol silinemez
);

--HAVAYOLLARI

CREATE TABLE havayollari (
    id         integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ad         varchar(100) NOT NULL,
    iata_kodu  char(2)      NOT NULL,
    CONSTRAINT uq_havayollari_iata UNIQUE (iata_kodu),
    CONSTRAINT ck_havayollari_iata CHECK (iata_kodu ~ '^[A-Z0-9]{2}$')
);

--UCAK TIPLERI

CREATE TABLE ucak_tipleri (
    id              integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ad              varchar(60) NOT NULL,
    business_sira   integer     NOT NULL DEFAULT 0,
    business_duzen  varchar(15),                  -- business yoksa NULL
    economy_sira    integer     NOT NULL,
    economy_duzen   varchar(15),
    CONSTRAINT uq_ucak_tipleri_ad UNIQUE (ad),
    -- Üst sınır, yazım hatasıyla on binlerce koltuk üretilmesini engeller
    CONSTRAINT ck_ucak_tipleri_sira CHECK (
        business_sira BETWEEN 0 AND 20
        AND economy_sira BETWEEN 0 AND 70
        AND business_sira + economy_sira > 0),
    -- Sıra varsa düzen de olmalı, yoksa düzen de olmamalı
    CONSTRAINT ck_ucak_tipleri_business CHECK ((business_sira = 0) = (business_duzen IS NULL)),
    CONSTRAINT ck_ucak_tipleri_economy  CHECK ((economy_sira  = 0) = (economy_duzen  IS NULL)),
    -- 1 ya da 2 koridorlu düzen. NULL ise CHECK geçer (yukarıdaki kural NULL'u denetliyor)
    CONSTRAINT ck_ucak_tipleri_business_duzen CHECK (business_duzen ~ '^[A-K]+(-[A-K]+){1,2}$'),
    CONSTRAINT ck_ucak_tipleri_economy_duzen  CHECK (economy_duzen  ~ '^[A-K]+(-[A-K]+){1,2}$')
);

--UCUSLAR

CREATE TABLE ucuslar (
    id              integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ucus_kodu       varchar(10)   NOT NULL,          -- TK2124
    havayolu_id     integer       NOT NULL,
    ucak_tipi_id    integer       NOT NULL,
    kalkis_sehir    varchar(50)   NOT NULL,
    varis_sehir     varchar(50)   NOT NULL,
    kalkis_zamani   timestamptz   NOT NULL,          -- bir AN; ekranda Türkiye saatiyle gösterilir
    varis_zamani    timestamptz   NOT NULL,
    business_fiyat  numeric(10,2),                   -- uçakta business yoksa NULL
    economy_fiyat   numeric(10,2),
    -- Aynı sefer numarası her gün uçar: benzersiz olan "kod + kalkış anı"
    CONSTRAINT uq_ucuslar_kod_zaman UNIQUE (ucus_kodu, kalkis_zamani),
    CONSTRAINT ck_ucuslar_kod    CHECK (ucus_kodu ~ '^[A-Z0-9]{2}[0-9]{1,4}$'),
    CONSTRAINT ck_ucuslar_sehir  CHECK (kalkis_sehir <> varis_sehir),
    CONSTRAINT ck_ucuslar_zaman  CHECK (varis_zamani > kalkis_zamani),  -- ikisi de an olduğu için her zaman doğru
    CONSTRAINT ck_ucuslar_fiyat  CHECK (business_fiyat >= 0 AND economy_fiyat >= 0),  -- NULL olan taraf kontrol dışı
    CONSTRAINT fk_ucuslar_havayolu
        FOREIGN KEY (havayolu_id)  REFERENCES havayollari (id)  ON DELETE RESTRICT,
    CONSTRAINT fk_ucuslar_ucak_tipi
        FOREIGN KEY (ucak_tipi_id) REFERENCES ucak_tipleri (id) ON DELETE RESTRICT
);

--KOLTUKLAR

CREATE TABLE koltuklar (
    id       integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ucus_id  integer     NOT NULL,
    sira_no  integer     NOT NULL,     -- sayı: 2 < 10 doğru sıralanır ("10A" < "2A" sorunu yok)
    harf     char(1)     NOT NULL,
    sinif    varchar(10) NOT NULL,
    -- Aynı uçuşta iki "12A" olamaz
    CONSTRAINT uq_koltuklar_ucus_sira_harf UNIQUE (ucus_id, sira_no, harf),
    CONSTRAINT ck_koltuklar_sira  CHECK (sira_no > 0),
    CONSTRAINT ck_koltuklar_harf  CHECK (harf ~ '^[A-K]$'),
    CONSTRAINT ck_koltuklar_sinif CHECK (sinif IN ('Business', 'Economy')),
    CONSTRAINT fk_koltuklar_ucus
        FOREIGN KEY (ucus_id) REFERENCES ucuslar (id) ON DELETE CASCADE  -- uçuş giderse koltukları da gider
);

--KOLTUK KILITLERI

CREATE TABLE koltuk_kilitleri (
    id            integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    koltuk_id     integer     NOT NULL,
    kullanici_id  integer     NOT NULL,
    bitis_zamani  timestamptz NOT NULL,   -- now() + süre; geçerlilik: bitis_zamani > now()
    CONSTRAINT uq_koltuk_kilitleri_koltuk    UNIQUE (koltuk_id),     -- bir koltuğu aynı anda tek kişi tutar
    CONSTRAINT uq_koltuk_kilitleri_kullanici UNIQUE (kullanici_id),  -- bir kişi aynı anda tek koltuk tutar
    CONSTRAINT fk_koltuk_kilitleri_koltuk
        FOREIGN KEY (koltuk_id)    REFERENCES koltuklar (id)    ON DELETE CASCADE,
    CONSTRAINT fk_koltuk_kilitleri_kullanici
        FOREIGN KEY (kullanici_id) REFERENCES kullanicilar (id) ON DELETE CASCADE
);

--BILETLER

CREATE TABLE biletler (
    id                 integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    bilet_no           varchar(12)   NOT NULL,    -- uygulama üretir
    kullanici_id       integer       NOT NULL,    -- satın alan hesap
    koltuk_id          integer       NOT NULL,
    yolcu_ad_soyad     varchar(100)  NOT NULL,    -- yolcu, satın alandan farklı olabilir
    yolcu_tc           char(11)      NOT NULL,
    odenen_fiyat       numeric(10,2) NOT NULL,    -- satış anındaki fiyat (bilinçli kopya)
    satin_alma_tarihi  timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT uq_biletler_bilet_no UNIQUE (bilet_no),
    CONSTRAINT uq_biletler_koltuk   UNIQUE (koltuk_id),          -- kapasiteyi aşmayı imkânsız kılan kural
    CONSTRAINT ck_biletler_tc       CHECK (yolcu_tc ~ '^[1-9][0-9]{10}$'),  -- 11 hane, 0 ile başlamaz
    CONSTRAINT ck_biletler_fiyat    CHECK (odenen_fiyat >= 0),
    -- RESTRICT: bileti olan koltuk silinemez → bileti olan UÇUŞ da silinemez (zincir)
    CONSTRAINT fk_biletler_kullanici
        FOREIGN KEY (kullanici_id) REFERENCES kullanicilar (id) ON DELETE RESTRICT,
    CONSTRAINT fk_biletler_koltuk
        FOREIGN KEY (koltuk_id)    REFERENCES koltuklar (id)    ON DELETE RESTRICT
);

--SORULAR

CREATE TABLE sorular (
    id              integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    kullanici_id    integer       NOT NULL,     -- soran
    cevaplayan_id   integer,                    -- henüz cevaplanmadıysa NULL
    soru_metni      varchar(1000) NOT NULL,     -- JS sayacının sınırı da 1000
    cevap_metni     varchar(2000),
    sorulma_tarihi  timestamptz   NOT NULL DEFAULT now(),
    cevap_tarihi    timestamptz,
    CONSTRAINT ck_sorular_soru_bos CHECK (btrim(soru_metni) <> ''),   -- sadece boşluktan oluşan soru olmaz
    -- Cevap ve cevap tarihi ya birlikte vardır ya birlikte yoktur
    CONSTRAINT ck_sorular_cevap    CHECK ((cevap_metni IS NULL) = (cevap_tarihi IS NULL)),
    CONSTRAINT ck_sorular_tarih    CHECK (cevap_tarihi >= sorulma_tarihi),
    CONSTRAINT fk_sorular_kullanici
        FOREIGN KEY (kullanici_id)  REFERENCES kullanicilar (id) ON DELETE CASCADE,
    -- SET NULL: cevaplayan personel silinse de cevap kalır
    CONSTRAINT fk_sorular_cevaplayan
        FOREIGN KEY (cevaplayan_id) REFERENCES kullanicilar (id) ON DELETE SET NULL
);

-- PostgreSQL FK kolonlarına kendiliğinden indeks açmaz.
-- (koltuklar.ucus_id, kilit ve bilet koltuk_id'leri UNIQUE sayesinde zaten indeksli.)
CREATE INDEX idx_kullanicilar_rol     ON kullanicilar (rol_id);
CREATE INDEX idx_ucuslar_havayolu     ON ucuslar (havayolu_id);
CREATE INDEX idx_ucuslar_ucak_tipi    ON ucuslar (ucak_tipi_id);
CREATE INDEX idx_biletler_kullanici   ON biletler (kullanici_id);   -- "Biletlerim" sayfası
CREATE INDEX idx_sorular_kullanici    ON sorular (kullanici_id);
CREATE INDEX idx_sorular_cevaplayan   ON sorular (cevaplayan_id);

-- ---------------------------------------------------------------------
-- koltuklari_uret: uçuşun koltuklarını uçak tipinin düzeninden üretir.
-- Tek kaynak: hem 02_seed.sql hem uygulama (UcusController: uçuş ekleme ve
-- uçak tipi değişikliği) koltukları bu fonksiyonla üretir.
-- Dönüş: üretilen koltuk sayısı. İkinci kez çağrılırsa UNIQUE hatası verir.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION koltuklari_uret(p_ucus_id integer)
RETURNS integer
LANGUAGE sql
AS $$
    WITH eklenen AS (
        INSERT INTO koltuklar (ucus_id, sira_no, harf, sinif)
        -- Business: 1. sıradan business_sira'ya kadar
        SELECT u.id, s.sira, h.harf, 'Business'
        FROM ucuslar u
        JOIN ucak_tipleri t ON t.id = u.ucak_tipi_id
        CROSS JOIN LATERAL generate_series(1, t.business_sira) AS s(sira)              -- 1..N sıra
        CROSS JOIN LATERAL string_to_table(replace(t.business_duzen, '-', ''), NULL) AS h(harf)  -- 'AC-DF' → A,C,D,F
        WHERE u.id = p_ucus_id
        UNION ALL
        -- Economy: numara Business'ın bittiği yerden devam eder
        SELECT u.id, t.business_sira + s.sira, h.harf, 'Economy'
        FROM ucuslar u
        JOIN ucak_tipleri t ON t.id = u.ucak_tipi_id
        CROSS JOIN LATERAL generate_series(1, t.economy_sira) AS s(sira)
        CROSS JOIN LATERAL string_to_table(replace(t.economy_duzen, '-', ''), NULL) AS h(harf)
        WHERE u.id = p_ucus_id
        RETURNING 1
    )
    SELECT count(*)::integer FROM eklenen;   -- kaç koltuk üretildi
$$;

-- ---------------------------------------------------------------------
-- UYGULAMA KULLANICISININ YETKİLERİ (en az yetki ilkesi)
-- Önkoşul: ucakbilet_app rolü bir kez oluşturulmuş olmalı (README.md → Kurulum, 2. adım).
-- Tablolar silinip yeniden kurulunca yetkiler de gider; bu yüzden şemanın içinde.
-- ---------------------------------------------------------------------
GRANT USAGE ON SCHEMA public TO ucakbilet_app;                        -- şemadaki nesneleri görebilir
GRANT SELECT, INSERT, UPDATE, DELETE
      ON ALL TABLES IN SCHEMA public TO ucakbilet_app;                -- sadece veri işlemleri; CREATE/ALTER/DROP yok
REVOKE INSERT, UPDATE, DELETE ON roller FROM ucakbilet_app;           -- roller sabit: yeni rol eklenemez
-- Sequence yetkisi gerekmiyor: IDENTITY kolonlarında INSERT yetkisi yeterli.
-- koltuklari_uret: fonksiyonlarda EXECUTE varsayılan olarak herkese açık; fonksiyon
-- çağıranın yetkisiyle çalışır (koltuklar tablosuna INSERT yetkisi yukarıda verildi).

COMMIT;  -- Buraya kadar hata yoksa hepsi kalıcı olur