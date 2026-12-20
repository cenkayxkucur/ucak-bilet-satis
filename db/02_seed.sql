-- =====================================================================
-- 02_seed.sql — Uçak Bilet Satış Sistemi demo verisi
-- Önce 01_schema.sql çalıştırılmış olmalı (boş tablolar + koltuklari_uret fonksiyonu).
-- Çalıştırma: pgAdmin → ucakbilet → Query Tool → bu dosya → F5
-- Şifreler düz metin DEĞİL: yalnızca BCrypt özetleri (pgcrypto ile bir kez üretildi).
-- Demo şifresi raporun "Demo hesapları" ekinde; bu dosyada yok.
-- Tarihler CURRENT_DATE'e göre: seed hangi gün çalışırsa uçuşlar ileride kalır.
-- INSERT ... SELECT'lerde ORDER BY var: JOIN satırları rastgele sırada döndürebilir; sıra sabit
-- olunca id'ler her kurulumda aynı çıkar (ör. musteri2'nin bileti hep id 3; demo adresleri değişmez).
-- =====================================================================

BEGIN;
SET LOCAL TimeZone = 'Europe/Istanbul';   -- bu transaction'da saatler Türkiye saati

-- ---------------------------------------------------------------------
-- ROLLER (uygulama rolü id ile değil adıyla bulacak)
-- ---------------------------------------------------------------------
INSERT INTO roller (ad) VALUES ('Admin'), ('Personel'), ('Musteri');

-- ---------------------------------------------------------------------
-- KULLANICILAR: rol, adıyla bağlanır (JOIN), sabit id yok.
-- Aynı demo şifresinin 4 farklı özeti (her birinin kendi salt'ı var).
-- İki müşteri: iki tarayıcıda koltuk kilidi demosu için.
-- ---------------------------------------------------------------------
INSERT INTO kullanicilar (ad_soyad, email, sifre_hash, rol_id)
SELECT v.ad_soyad, v.email, v.hash, r.id
FROM (VALUES
    ('Sistem Yöneticisi', 'admin@ucakbilet.test',    'Admin',    '$2a$11$OrQ2ErivXZwM6BHHi3zH3uuTsezg3cO1fYZ1GJnBcW4DcEqvgUtnu'),
    ('Çağrı Personel',    'personel@ucakbilet.test', 'Personel', '$2a$11$lQ3IlU8npsx2EJdnq3AwAeHTRtRh7at25n8y9Q7gTE2Xfv0gl54eS'),
    ('Ayşe Müşteri',      'musteri1@ucakbilet.test', 'Musteri',  '$2a$11$MjHIAuASUrbXOVHg/zDZFefrMZvBK1qrUG9t4rzLmUKyiHDxl4rUa'),
    ('İlker Müşteri',     'musteri2@ucakbilet.test', 'Musteri',  '$2a$11$NKvTv/4xp34ie04Clwm7/.zPele5iWlOYjbdckRaVnvgRX8f01u2O')
) AS v(ad_soyad, email, rol, hash)
JOIN roller r ON r.ad = v.rol
ORDER BY r.id, v.email;                      -- id: admin 1, personel 2, musteri1 3, musteri2 4

-- ---------------------------------------------------------------------
-- HAVAYOLLARI (IATA kodu 2 karakter)
-- ---------------------------------------------------------------------
INSERT INTO havayollari (ad, iata_kodu) VALUES
    ('Türk Hava Yolları', 'TK'),
    ('Pegasus',           'PC'),
    ('AJet',              'VF'),
    ('SunExpress',        'XQ');

-- ---------------------------------------------------------------------
-- UÇAK TİPLERİ: üç farklı senaryo (düzen: harf = koltuk, '-' = koridor)
-- ---------------------------------------------------------------------
INSERT INTO ucak_tipleri (ad, business_sira, business_duzen, economy_sira, economy_duzen) VALUES
    ('Airbus A321',    4, 'AC-DF',    26, 'ABC-DEF'),       -- 2-2 / 3-3     → 16 + 156 = 172
    ('Boeing 737-800', 0, NULL,       31, 'ABC-DEF'),       -- tek sınıf     → 186
    ('Airbus A330',    5, 'AC-DG-HK', 30, 'ABC-DEFG-HJK');  -- iki koridor   → 30 + 300 = 330

-- ---------------------------------------------------------------------
-- UÇUŞLAR: tarih + saat → Türkiye saatiyle bir an (SET LOCAL sayesinde).
-- Havayolu ve uçak tipi doğal anahtarla (iata_kodu, ad) bağlanır.
-- ---------------------------------------------------------------------
INSERT INTO ucuslar (ucus_kodu, havayolu_id, ucak_tipi_id, kalkis_sehir, varis_sehir,
                     kalkis_zamani, varis_zamani, business_fiyat, economy_fiyat)
SELECT v.kod, h.id, t.id, v.kalkis, v.varis,
       v.gun + v.saat,                    -- date + time = kalkış
       v.gun + v.saat + v.sure,           -- + süre = varış
       v.bf, v.ef
FROM (VALUES
    ('TK2120', 'TK', 'Airbus A321',    'İstanbul', 'Ankara',   CURRENT_DATE - 1, TIME '08:00', INTERVAL '1 hour 10 minutes', 2400.00,  1150.00),   -- GEÇMİŞ uçuş
    ('TK2124', 'TK', 'Airbus A321',    'İstanbul', 'Ankara',   CURRENT_DATE + 1, TIME '08:00', INTERVAL '1 hour 10 minutes', 2500.00,  1200.00),
    ('TK2126', 'TK', 'Airbus A321',    'İstanbul', 'Ankara',   CURRENT_DATE + 2, TIME '18:30', INTERVAL '1 hour 10 minutes', 2450.00,  1100.00),
    ('PC2010', 'PC', 'Boeing 737-800', 'İstanbul', 'İzmir',    CURRENT_DATE + 1, TIME '09:30', INTERVAL '1 hour 5 minutes',  NULL,     950.00),    -- tek sınıf
    ('VF3001', 'VF', 'Boeing 737-800', 'Ankara',   'Antalya',  CURRENT_DATE + 1, TIME '13:15', INTERVAL '1 hour 15 minutes', NULL,     1050.00),
    ('XQ7110', 'XQ', 'Boeing 737-800', 'İzmir',    'Antalya',  CURRENT_DATE + 3, TIME '17:40', INTERVAL '1 hour',            NULL,     800.00),
    ('TK1979', 'TK', 'Airbus A330',    'İstanbul', 'Londra',   CURRENT_DATE + 3, TIME '10:00', INTERVAL '4 hours',           15000.00, 6500.00),
    ('TK11',   'TK', 'Airbus A330',    'İstanbul', 'New York', CURRENT_DATE + 5, TIME '13:00', INTERVAL '11 hours',          32000.00, 14000.00)
) AS v(kod, iata, ucak, kalkis, varis, gun, saat, sure, bf, ef)
JOIN havayollari  h ON h.iata_kodu = v.iata
JOIN ucak_tipleri t ON t.ad        = v.ucak
ORDER BY v.gun + v.saat;                     -- id'ler kalkış sırasıyla

-- ---------------------------------------------------------------------
-- KOLTUKLAR: her uçuş için tek kaynak fonksiyon (01_schema.sql)
-- ---------------------------------------------------------------------
SELECT u.ucus_kodu, koltuklari_uret(u.id) AS uretilen_koltuk
FROM ucuslar u
ORDER BY u.id;

-- ---------------------------------------------------------------------
-- BİLETLER: koltuk (uçuş kodu + sıra + harf) ile bulunur; fiyat koltuğun
-- sınıfından gelir (elle yazılmaz). Seed'de her uçuş kodu bir kez geçtiği
-- için kodla eşlemek yeterli. TC'ler algoritmaya uyan KURGU numaralar.
-- ---------------------------------------------------------------------
INSERT INTO biletler (bilet_no, kullanici_id, koltuk_id, yolcu_ad_soyad, yolcu_tc, odenen_fiyat)
SELECT v.no, k.id, ko.id, v.yolcu, v.tc,
       CASE ko.sinif WHEN 'Business' THEN u.business_fiyat ELSE u.economy_fiyat END
FROM (VALUES
    ('UBDEMO000001', 'musteri1@ucakbilet.test', 'TK2124', 1,  'A', 'Ayşe Müşteri',   '10000000146'),  -- Business
    ('UBDEMO000002', 'musteri1@ucakbilet.test', 'TK2124', 5,  'C', 'Mehmet Müşteri', '10000000214'),  -- Economy, başkası adına
    ('UBDEMO000003', 'musteri2@ucakbilet.test', 'TK2120', 10, 'D', 'İlker Müşteri',  '10000000382')   -- geçmiş uçuş
) AS v(no, email, kod, sira, harf, yolcu, tc)
JOIN kullanicilar k  ON k.email     = v.email
JOIN ucuslar      u  ON u.ucus_kodu = v.kod
JOIN koltuklar    ko ON ko.ucus_id  = u.id AND ko.sira_no = v.sira AND ko.harf = v.harf
ORDER BY v.no;                               -- UBDEMO000001 → id 1 … UBDEMO000003 → id 3

-- ---------------------------------------------------------------------
-- SORULAR: biri cevaplanmış (SSS'de görünür), biri bekliyor (Personel paneli)
-- ---------------------------------------------------------------------
INSERT INTO sorular (kullanici_id, cevaplayan_id, soru_metni, cevap_metni, cevap_tarihi)
SELECT k.id, c.id, v.soru, v.cevap,
       CASE WHEN v.cevap IS NULL THEN NULL ELSE now() END   -- cevap varsa tarihi de var (ck_sorular_cevap)
FROM (VALUES
    ('musteri1@ucakbilet.test', 'personel@ucakbilet.test',
     'Kabin bagajı hakkım ne kadar?', 'Ekonomi sınıfında 1 adet 8 kg kabin bagajı hakkınız vardır.'),
    ('musteri2@ucakbilet.test', NULL,
     'Seçtiğim koltuğu satın aldıktan sonra değiştirebilir miyim?', NULL)
) AS v(soran, cevaplayan, soru, cevap)
JOIN      kullanicilar k ON k.email = v.soran
LEFT JOIN kullanicilar c ON c.email = v.cevaplayan    -- LEFT: cevaplayan yoksa satır kaybolmasın
ORDER BY v.soran;

COMMIT;

-- =====================================================================
-- KONTROL SORGULARI (dosyanın parçası değil; seed'den sonra ayrı ayrı
-- seçip çalıştır)
-- =====================================================================

-- 1) Uçuş başına koltuk ve satılan bilet sayısı
--    Beklenen: 8 satır; A321 = 172, 737 = 186, A330 = 330 koltuk;
--    TK2124'te 2, TK2120'de 1 satılan.
/*
SELECT u.ucus_kodu, t.ad AS ucak,
       to_char(u.kalkis_zamani AT TIME ZONE 'Europe/Istanbul', 'DD.MM.YYYY HH24:MI') AS kalkis_tr,
       count(k.id) AS koltuk, count(b.id) AS satilan
FROM ucuslar u
JOIN ucak_tipleri t   ON t.id = u.ucak_tipi_id
LEFT JOIN koltuklar k ON k.ucus_id = u.id
LEFT JOIN biletler  b ON b.koltuk_id = k.id
GROUP BY u.id, u.ucus_kodu, t.ad
ORDER BY u.kalkis_zamani;
*/

-- 2) Kabin düzeni (TK1979, A330): ilk 5 sıra 6 harf, sonrası 10 harf
/*
SELECT sira_no, sinif, string_agg(harf, ' ' ORDER BY harf) AS koltuklar
FROM koltuklar
WHERE ucus_id = (SELECT id FROM ucuslar WHERE ucus_kodu = 'TK1979')
GROUP BY sira_no, sinif
ORDER BY sira_no
LIMIT 7;
*/

-- 3) Şifre özetlerinin doğruluğu (SADECE pgcrypto henüz yüklüyken çalışır).
--    crypt(şifre, mevcut_özet) özetin içindeki salt ile yeniden hesaplar;
--    sonuç aynıysa şifre doğrudur. Beklenen: 4 satır, hepsi true.
--    Sonra: DROP EXTENSION pgcrypto;
/*
SELECT email, sifre_hash = crypt('BURAYA_DEMO_SIFREN', sifre_hash) AS sifre_dogru
FROM kullanicilar
ORDER BY id;
*/
