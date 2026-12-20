// =====================================================================
// bilet-al.js — Koltuk haritası, süreli koltuk kilidi ve satın alma (/Bilet/Al/{ucusId})
// Sunucu tarafı: Controllers/BiletController.Koltuk.cs · Sayfa: Views/Bilet/Al.cshtml
//
//  #3  Harita sunucudan JSON ile çekilip jQuery ile çizilir ($.getJSON + DOM'a buton ekleme)
//  #4  Koltuğa tıklayınca seçim ve fiyat paneli güncellenir
//  #9  ?koltuk=12A → giriş sonrası aynı koltuk otomatik seçilir (URLSearchParams)
//  #11 Kilit al / bırak ($.ajax POST)
//  #12 3 sn'de bir durum yoklaması (polling): başka tarayıcıdaki kilitler görünür
//  #13 Geri sayım (SAF DOM: getElementById, textContent, setInterval)
//  #14 Sayfadan ayrılınca kilidi bırak (pagehide + navigator.sendBeacon)
//  #5  Satın alma ($.ajax POST + anti-forgery başlığı site.js'te global)
//  #10 401 → giriş sayfasına (dönüşte aynı koltuk), 403 → "müşteri hesabıyla" uyarısı
//
// JS sadece gösterir. Kilit, süre, fiyat ve sahiplik kararlarını sunucu verir; tarayıcıdaki durum
// kullanıcı tarafından değiştirilebileceği için hiçbir karar JS'e bırakılmaz.
// =====================================================================
$(function () {
    const $uygulama = $('#koltukUygulamasi');
    if ($uygulama.length === 0) return;

    const ayar = {
        rol:        $uygulama.data('rol'),            // ziyaretci | musteri | yonetim
        durumUrl:   $uygulama.data('durum-url'),
        kilitleUrl: $uygulama.data('kilitle-url'),
        birakUrl:   $uygulama.data('birak-url'),
        satinalUrl: $uygulama.data('satinal-url'),
        alUrl:      $uygulama.data('al-url'),
        girisUrl:   $uygulama.data('giris-url'),
        kayitUrl:   $uygulama.data('kayit-url')
    };

    const CSS = { bos: 'bos', dolu: 'dolu', kilitli: 'gecici-kilit', benim: 'secildi' };
    const ACIKLAMA = { bos: 'boş', dolu: 'dolu', kilitli: 'başka yolcu seçiyor', benim: 'senin seçimin' };

    const koltuklar = new Map();   // id → { id, sira, harf, sinif, durum }
    const dugmeler = new Map();    // id → jQuery düğmesi (her yoklamada DOM'da tekrar aramamak için)
    let fiyatlar = {};
    let gecmis = false;
    let seciliId = null;           // ziyaretçide sadece ekranda; müşteride sunucudaki kilit
    let sayacId = null;
    let kalan = 0;

    const etiket = k => `${k.sira}${k.harf}`;

    // ------------------------------------------------------------------ #3 çizim
    function ciz(veri) {
        const $harita = $('#koltukHaritasi').empty();
        const konum = new Map(veri.koltuklar.map(k => [k.sira + k.harf, k]));   // "12A" → koltuk

        [['Business', veri.businessDuzen], ['Economy', veri.economyDuzen]].forEach(([sinif, duzen]) => {
            if (!duzen) return;                                    // uçakta bu sınıf yok
            const bloklar = duzen.split('-');                      // "ABC-DEF" → ["ABC", "DEF"]: '-' = koridor
            const siralar = [...new Set(veri.koltuklar.filter(k => k.sinif === sinif).map(k => k.sira))];

            $harita.append($('<div>', { 'class': `sinif-baslik ${sinif.toLowerCase()}`, text: sinif }));
            siralar.forEach(sira => {
                const $sira = $('<div>', { 'class': 'koltuk-sira' })
                    .append($('<span>', { 'class': 'koltuk-sira-no', text: sira }));
                bloklar.forEach((blok, i) => {
                    if (i > 0) $sira.append($('<div>', { 'class': 'koridor' }));
                    [...blok].forEach(harf => {
                        const k = konum.get(sira + harf);
                        if (!k) { $sira.append($('<div>', { 'class': 'koltuk invisible' })); return; }
                        const $d = $('<button>', {
                            type: 'button',
                            'class': 'koltuk' + (sinif === 'Business' ? ' business-koltuk' : ''),
                            'data-id': k.id,
                            text: etiket(k)                        // .text(): HTML olarak yorumlanmaz
                        });
                        dugmeler.set(k.id, $d);
                        $sira.append($d);
                    });
                });
                $sira.append($('<span>', { 'class': 'koltuk-sira-no', text: sira }));
                $harita.append($sira);
            });
        });
    }

    // Ekranda görünen durum: ziyaretçinin yerel seçimi "benim" gibi boyanır (sunucuda kilit YOK)
    function gorunenDurum(k) {
        return (ayar.rol === 'ziyaretci' && k.id === seciliId && k.durum === 'bos') ? 'benim' : k.durum;
    }

    function boya(k) {
        const d = gorunenDurum(k);
        const $d = dugmeler.get(k.id);
        if (!$d) return;
        $d.removeClass('bos dolu gecici-kilit secildi').addClass(CSS[d])
          .prop('disabled', gecmis || d === 'dolu' || d === 'kilitli')
          .attr('title', `${etiket(k)} · ${k.sinif} · ${ACIKLAMA[d]}`);
    }

    // ------------------------------------------------------------------ #12 sunucudan durum
    function yenile() {
        return $.getJSON(ayar.durumUrl).done(function (veri) {
            if (dugmeler.size === 0) ciz(veri);
            fiyatlar = { Business: veri.businessFiyat, Economy: veri.economyFiyat };
            gecmis = veri.gecmis;
            veri.koltuklar.forEach(k => { koltuklar.set(k.id, k); boya(k); });

            if (ayar.rol === 'musteri') {
                if (veri.benimKilit) {
                    if (seciliId !== veri.benimKilit.koltukId || sayacId === null) {
                        seciliId = veri.benimKilit.koltukId;
                        sayaciBaslat(veri.benimKilit.kalanSaniye);
                    } else if (Math.abs(kalan - veri.benimKilit.kalanSaniye) > 2) {
                        kalan = veri.benimKilit.kalanSaniye;      // sayaç sunucu saatine göre düzeltilir
                    }
                } else if (seciliId !== null) {
                    // Kilidim sunucuda yok. Sayaç bitmek üzereyse sebep süredir (sunucu saati birkaç saniye önde
                    // olabilir; yoklama sayaçtan önce fark eder). Değilse başka sekmede bırakılmış ya da satın alınmıştır.
                    document.getElementById('satinAlBtn')?.setAttribute('disabled', 'disabled');
                    secimiTemizle(kalan <= 5
                        ? 'Süre doldu; koltuk serbest bırakıldı. İstersen yeniden seçebilirsin.'
                        : 'Koltuk seçimin sona erdi (başka bir sekmede bırakılmış ya da satın alınmış olabilir).');
                }
            }
            if (ayar.rol === 'ziyaretci' && seciliId !== null && koltuklar.get(seciliId)?.durum !== 'bos') {
                seciliId = null;
                bildirimGoster('warning', 'Seçtiğin koltuk artık müsait değil; başka bir koltuk seç.');
            }
            panelGuncelle();
        });
    }

    // ------------------------------------------------------------------ #4 tıklama
    $('#koltukHaritasi').on('click', '.koltuk', function () {
        const k = koltuklar.get($(this).data('id'));
        if (!k || gecmis) return;

        if (ayar.rol === 'yonetim') {
            bildirimGoster('info', 'Bilet alımı müşteri hesabıyla yapılır; bu ekran salt görüntülemedir.');
            return;
        }
        if (ayar.rol === 'ziyaretci') {               // sadece ekranda seçim; sunucuya istek YOK
            const onceki = seciliId;
            seciliId = (seciliId === k.id) ? null : k.id;
            if (onceki) boya(koltuklar.get(onceki));
            boya(k);
            panelGuncelle();
            return;
        }
        // Müşteri: kendi koltuğuna tekrar tıklarsa bırakır, başka koltuğa tıklarsa onu kilitler
        if (seciliId === k.id) kilidiBirak();
        else kilitle(k.id);
    });

    // ------------------------------------------------------------------ #11 kilitle / bırak
    function kilitle(id) {
        $.ajax({ url: `${ayar.kilitleUrl}/${id}`, method: 'POST' })
            .done(function (cevap) {
                seciliId = id;
                sayaciBaslat(cevap.kalanSaniye);
                bildirimGoster('success', cevap.mesaj);
                yenile();
            })
            .fail(function (xhr) { hataIsle(xhr, id); });
    }

    function kilidiBirak() {
        $.ajax({ url: ayar.birakUrl, method: 'POST' })
            .always(function () {
                secimiTemizle();
                bildirimGoster('info', 'Koltuk seçimi bırakıldı.');
                yenile();
            });
    }

    function secimiTemizle(mesaj) {
        seciliId = null;
        sayaciDurdur();
        panelGuncelle();
        if (mesaj) bildirimGoster('warning', mesaj);
    }

    // ------------------------------------------------------------------ #10 401 / 403
    function hataIsle(xhr, koltukId) {
        if (xhr.status === 401) {                     // oturum yok/süresi doldu → girişe, dönüşte aynı koltuk
            window.location.href = girisAdresi(koltuklar.get(koltukId ?? seciliId));
            return;
        }
        if (xhr.status === 403) {
            bildirimGoster('warning', 'Bilet alımı müşteri hesabıyla yapılır.');
            return;
        }
        bildirimGoster('danger', xhr.responseJSON?.mesaj ?? 'Beklenmeyen bir hata oluştu.');
        yenile();
    }

    function donusAdresi(k) {
        return ayar.alUrl + (k ? `?koltuk=${encodeURIComponent(etiket(k))}` : '');
    }
    function girisAdresi(k) { return `${ayar.girisUrl}?returnUrl=${encodeURIComponent(donusAdresi(k))}`; }
    function kayitAdresi(k) { return `${ayar.kayitUrl}?returnUrl=${encodeURIComponent(donusAdresi(k))}`; }

    // ------------------------------------------------------------------ #13 geri sayım (SAF DOM)
    function sayaciBaslat(saniye) {
        sayaciDurdur();
        kalan = saniye;
        const kutu = document.getElementById('geriSayim');
        const dugme = document.getElementById('satinAlBtn');
        if (!kutu || !dugme) return;
        dugme.disabled = false;

        const yaz = function () {
            const dk = Math.floor(kalan / 60), sn = kalan % 60;
            kutu.textContent = `${String(dk).padStart(2, '0')}:${String(sn).padStart(2, '0')}`;
            kutu.classList.toggle('text-danger', kalan <= 60);            // son dakika kırmızı
        };
        yaz();
        sayacId = setInterval(function () {
            kalan -= 1;
            if (kalan <= 0) {
                kalan = 0;
                yaz();
                dugme.disabled = true;                                     // süre bitti: satın al kapanır
                secimiTemizle('Süre doldu; koltuk serbest bırakıldı. İstersen yeniden seçebilirsin.');
                yenile();
                return;
            }
            yaz();
        }, 1000);
    }

    function sayaciDurdur() {
        if (sayacId !== null) { clearInterval(sayacId); sayacId = null; }
    }

    // ------------------------------------------------------------------ panel
    function panelGuncelle() {
        const k = seciliId !== null ? koltuklar.get(seciliId) : null;
        $('#secimYok').toggleClass('d-none', !!k);
        $('#secimBilgi').toggleClass('d-none', !k);
        $('#ziyaretciAlani').toggleClass('d-none', !(k && ayar.rol === 'ziyaretci'));
        $('#musteriAlani').toggleClass('d-none', !(k && ayar.rol === 'musteri'));
        if (!k) return;

        $('#secilenKoltuk').text(etiket(k));
        $('#secilenSinif').text(k.sinif)
            .toggleClass('badge-business', k.sinif === 'Business')
            .toggleClass('badge-economy', k.sinif === 'Economy');
        const fiyat = fiyatlar[k.sinif];
        $('#secilenFiyat').text(fiyat != null
            ? Number(fiyat).toLocaleString('tr-TR', { minimumFractionDigits: 2 }) + ' ₺' : '-');

        if (ayar.rol === 'ziyaretci') {               // #9: giriş/kayıt sonrası bu koltuğa dönülsün
            $('#girisLink').attr('href', girisAdresi(k));
            $('#kayitLink').attr('href', kayitAdresi(k));
        }
    }

    // ------------------------------------------------------------------ #5 satın al
    $('#satinAlFormu').on('submit', function (e) {
        e.preventDefault();
        const $form = $(this);
        if (!$form.valid()) return;                   // jQuery Validation (#8): DataAnnotation kuralları
        if (seciliId === null) return;

        const $dugme = $('#satinAlBtn').prop('disabled', true);
        $.ajax({
            url: ayar.satinalUrl,
            method: 'POST',
            data: {                                    // model binding SatinAlViewModel'e bağlar
                KoltukId: seciliId,
                YolcuAdSoyad: $('#Form_YolcuAdSoyad').val(),
                YolcuTc: $('#Form_YolcuTc').val()
            }
        })
            .done(function (cevap) {
                sayaciDurdur();
                seciliId = null;                       // kilit sunucuda tüketildi; pagehide artık bir şey göndermesin
                panelGuncelle();
                $form[0].reset();
                // Başarı mesajı + bilet linki: DOM ile kurulur (.text / attr), HTML birleştirme yok
                const $kutu = $('<div>', { 'class': 'alert alert-success', role: 'alert' })
                    .append($('<i>', { 'class': 'bi bi-check-circle me-2' }))
                    .append(document.createTextNode(cevap.mesaj + ' '))
                    .append($('<a>', { href: cevap.detayUrl, 'class': 'alert-link', text: 'Bileti görüntüle' }));
                $('#ajaxBildirim').empty().append($kutu);
                window.scrollTo({ top: 0, behavior: 'smooth' });
                yenile();                              // koltuk artık "dolu"
            })
            .fail(function (xhr) {
                $dugme.prop('disabled', false);
                hataIsle(xhr);
            });
    });

    $('#iptalBtn').on('click', kilidiBirak);

    // ------------------------------------------------------------------ #14 sayfadan ayrılırken
    // pagehide: sekme kapanınca, başka sayfaya gidince, yenileyince tetiklenir. Normal AJAX burada yarıda kesilir;
    // sendBeacon ise tarayıcı tarafından sayfa kapandıktan sonra da gönderilir. Başlık ekleyemediği için
    // anti-forgery token FormData içinde (__RequestVerificationToken alanı) gider.
    window.addEventListener('pagehide', function () {
        if (ayar.rol !== 'musteri' || seciliId === null) return;
        const veri = new FormData();
        veri.append('__RequestVerificationToken', $('input[name="__RequestVerificationToken"]').first().val());
        navigator.sendBeacon(ayar.birakUrl, veri);
    });

    // ------------------------------------------------------------------ başlangıç + #9
    yenile().done(function () {
        // Giriş/kayıttan dönüş: /Bilet/Al/5?koltuk=12A → 12A otomatik seçilir
        const istenen = new URLSearchParams(window.location.search).get('koltuk');
        if (istenen && seciliId === null && !gecmis) {
            const k = [...koltuklar.values()].find(x => etiket(x) === istenen.toUpperCase());
            if (k && k.durum === 'bos') {
                if (ayar.rol === 'musteri') kilitle(k.id);
                else if (ayar.rol === 'ziyaretci') { seciliId = k.id; boya(k); panelGuncelle(); }
            } else if (k) {
                bildirimGoster('warning', `${istenen} artık müsait değil; başka bir koltuk seç.`);
            }
        }
        setInterval(yenile, 3000);                    // #12 polling
    });
});
