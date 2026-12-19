-- =====================================================================
-- 03_kisit_testleri.sql — Veritabanı kurallarının kanıtı
-- Her test bir kuralı BİLEREK bozmaya çalışır; veritabanı reddetmelidir.
-- Sonuç: Messages sekmesinde her test için "✔ ... reddedildi: <kısıt adı>".
-- Sonda ROLLBACK: hiçbir veri değişmez, istediğin kadar çalıştırabilirsin.
-- Önce 01_schema.sql ve 02_seed.sql çalışmış olmalı.
-- =====================================================================
BEGIN;

-- ---------------------------------------------------------------------
-- Yardımcı: verilen SQL'i çalıştırır, kısıt hatası (SQLSTATE 23xxx) bekler.
-- pg_temp: yalnızca bu oturumda yaşayan geçici fonksiyon (DB'de iz bırakmaz).
-- ---------------------------------------------------------------------
CREATE FUNCTION pg_temp.kisit_testi(p_aciklama text, p_sql text)
RETURNS void
LANGUAGE plpgsql
AS $$
DECLARE
    v_kisit text;
BEGIN
    EXECUTE p_sql;
    -- Buraya gelindiyse kayıt KABUL EDİLDİ: kural çalışmıyor demektir
    RAISE EXCEPTION 'TEST BAŞARISIZ, kayıt kabul edildi: %', p_aciklama;
EXCEPTION
    WHEN integrity_constraint_violation THEN          -- 23xxx: UNIQUE, CHECK, FK, NOT NULL
        GET STACKED DIAGNOSTICS v_kisit = CONSTRAINT_NAME;
        RAISE NOTICE '✔ % → reddedildi: % (SQLSTATE %)', p_aciklama, v_kisit, SQLSTATE;
END;
$$;

-- ===================== KAPASİTE VE KİLİT =====================
SELECT pg_temp.kisit_testi('01 Satılmış koltuğa ikinci bilet',
$q$ INSERT INTO biletler (bilet_no, kullanici_id, koltuk_id, yolcu_ad_soyad, yolcu_tc, odenen_fiyat)
    SELECT 'UBTEST000001', k.id, b.koltuk_id, 'Test Yolcu', '10000000146', 100
    FROM biletler b CROSS JOIN kullanicilar k
    WHERE b.bilet_no = 'UBDEMO000001' AND k.email = 'musteri2@ucakbilet.test' $q$);

SELECT pg_temp.kisit_testi('02 Aynı koltuğu iki müşteri kilitliyor',
$q$ INSERT INTO koltuk_kilitleri (koltuk_id, kullanici_id, bitis_zamani)
    SELECT ko.id, k.id, now() + interval '10 minutes'
    FROM koltuklar ko JOIN ucuslar u ON u.id = ko.ucus_id CROSS JOIN kullanicilar k
    WHERE u.ucus_kodu = 'TK2126' AND ko.sira_no = 7 AND ko.harf = 'A'
      AND k.email IN ('musteri1@ucakbilet.test', 'musteri2@ucakbilet.test') $q$);

SELECT pg_temp.kisit_testi('03 Bir müşteri aynı anda iki koltuk kilitliyor',
$q$ INSERT INTO koltuk_kilitleri (koltuk_id, kullanici_id, bitis_zamani)
    SELECT ko.id, k.id, now() + interval '10 minutes'
    FROM koltuklar ko JOIN ucuslar u ON u.id = ko.ucus_id CROSS JOIN kullanicilar k
    WHERE u.ucus_kodu = 'TK2126' AND ko.sira_no = 8 AND ko.harf IN ('A', 'B')
      AND k.email = 'musteri1@ucakbilet.test' $q$);

SELECT pg_temp.kisit_testi('04 Aynı uçuşun koltukları ikinci kez üretiliyor',
$q$ SELECT koltuklari_uret(id) FROM ucuslar WHERE ucus_kodu = 'TK2124' $q$);

-- ===================== KULLANICI =====================
SELECT pg_temp.kisit_testi('05 Büyük harfli e-posta',
$q$ INSERT INTO kullanicilar (ad_soyad, email, sifre_hash, rol_id)
    SELECT 'Test', 'Test@Ornek.com', 'x', id FROM roller WHERE ad = 'Musteri' $q$);

SELECT pg_temp.kisit_testi('06 Aynı e-posta ile ikinci hesap',
$q$ INSERT INTO kullanicilar (ad_soyad, email, sifre_hash, rol_id)
    SELECT 'Test', 'admin@ucakbilet.test', 'x', id FROM roller WHERE ad = 'Musteri' $q$);

SELECT pg_temp.kisit_testi('07 Var olmayan rol',
$q$ INSERT INTO kullanicilar (ad_soyad, email, sifre_hash, rol_id)
    VALUES ('Test', 'yeni@ornek.com', 'x', 999) $q$);

-- ===================== HAVAYOLU, UÇAK TİPİ, UÇUŞ =====================
SELECT pg_temp.kisit_testi('08 Küçük harfli IATA kodu',
$q$ INSERT INTO havayollari (ad, iata_kodu) VALUES ('Test Hava', 'tk') $q$);

SELECT pg_temp.kisit_testi('09 Koridorsuz kabin düzeni',
$q$ INSERT INTO ucak_tipleri (ad, economy_sira, economy_duzen) VALUES ('Test Uçak', 20, 'ABCDEF') $q$);

SELECT pg_temp.kisit_testi('10 Business sırası var ama düzeni yok',
$q$ INSERT INTO ucak_tipleri (ad, business_sira, economy_sira, economy_duzen)
    VALUES ('Test Uçak', 3, 20, 'ABC-DEF') $q$);

SELECT pg_temp.kisit_testi('11 Varış kalkıştan önce',
$q$ INSERT INTO ucuslar (ucus_kodu, havayolu_id, ucak_tipi_id, kalkis_sehir, varis_sehir,
                         kalkis_zamani, varis_zamani, economy_fiyat)
    SELECT 'TK9999', h.id, t.id, 'İstanbul', 'Ankara', now() + interval '1 day', now(), 100
    FROM havayollari h CROSS JOIN ucak_tipleri t
    WHERE h.iata_kodu = 'TK' AND t.ad = 'Boeing 737-800' $q$);

-- ===================== SİLME KURALLARI (RESTRICT) =====================
SELECT pg_temp.kisit_testi('12 Bileti olan uçuşu silmek (zincir: uçuş → koltuk → bilet)',
$q$ DELETE FROM ucuslar WHERE ucus_kodu = 'TK2124' $q$);

SELECT pg_temp.kisit_testi('13 Uçuşu olan havayolunu silmek',
$q$ DELETE FROM havayollari WHERE iata_kodu = 'PC' $q$);

SELECT pg_temp.kisit_testi('14 Kullanılan uçak tipini silmek',
$q$ DELETE FROM ucak_tipleri WHERE ad = 'Airbus A330' $q$);

-- ===================== BİLET VE SORU =====================
SELECT pg_temp.kisit_testi('15 Sıfırla başlayan TC',
$q$ INSERT INTO biletler (bilet_no, kullanici_id, koltuk_id, yolcu_ad_soyad, yolcu_tc, odenen_fiyat)
    SELECT 'UBTEST000002', k.id, ko.id, 'Test Yolcu', '01234567890', 100
    FROM koltuklar ko JOIN ucuslar u ON u.id = ko.ucus_id CROSS JOIN kullanicilar k
    WHERE u.ucus_kodu = 'TK2126' AND ko.sira_no = 9 AND ko.harf = 'A'
      AND k.email = 'musteri1@ucakbilet.test' $q$);

SELECT pg_temp.kisit_testi('16 Cevap var ama cevap tarihi yok',
$q$ UPDATE sorular SET cevap_metni = 'Cevap', cevap_tarihi = NULL WHERE cevap_metni IS NULL $q$);

-- ===================== POZİTİF: CASCADE ve SET NULL =====================
-- Bu ikisi veriyi gerçekten değiştirir; sondaki ROLLBACK geri alır.
DO $$
DECLARE v_id int; v_once int; v_sonra int;
BEGIN
    SELECT id INTO v_id FROM ucuslar WHERE ucus_kodu = 'TK2126';    -- bileti yok
    SELECT count(*) INTO v_once FROM koltuklar WHERE ucus_id = v_id;
    DELETE FROM ucuslar WHERE id = v_id;
    SELECT count(*) INTO v_sonra FROM koltuklar WHERE ucus_id = v_id;
    RAISE NOTICE '✔ CASCADE: biletsiz TK2126 silindi, koltukları % → %', v_once, v_sonra;
END $$;

DO $$
DECLARE v_cevap text; v_cevaplayan int;
BEGIN
    DELETE FROM kullanicilar WHERE email = 'personel@ucakbilet.test';
    SELECT cevap_metni, cevaplayan_id INTO v_cevap, v_cevaplayan
    FROM sorular WHERE cevap_metni IS NOT NULL;
    RAISE NOTICE '✔ SET NULL: personel silindi; cevap duruyor ("%"), cevaplayan_id = %',
                 v_cevap, coalesce(v_cevaplayan::text, 'NULL');
END $$;

ROLLBACK;   -- Hiçbir değişiklik kalıcı olmaz