// =====================================================================
// ucus-arama.js — Ana sayfa uçuş arama (JS #2: jQuery AJAX + PartialView)
// Sunucu JSON değil HAZIR HTML parçası döner; jQuery onu #sonuclar içine koyar.
// =====================================================================
$(function () {
    const $form = $('#aramaFormu');
    const $sonuclar = $('#sonuclar');
    let sonIstek = null;       // hızlı yazarken eski isteğin cevabı yenisinin üstüne yazmasın
    let bekleme = null;        // yazarken her tuşta değil, durunca ara (debounce)

    function ara() {
        if (sonIstek) sonIstek.abort();
        $sonuclar.css('opacity', 0.5);

        sonIstek = $.ajax({
            url: $form.attr('action'),            // /Ucus/Ara
            method: 'GET',
            data: $form.serialize()               // Kalkis=...&Varis=...&Tarih=...&Siralama=...
        })
            .done(function (html) {
                $sonuclar.html(html);             // sunucunun ürettiği HTML (Razor zaten encode etti)
            })
            .fail(function (xhr, durum) {
                if (durum !== 'abort')
                    $sonuclar.html('<div class="alert alert-danger">Uçuşlar yüklenemedi.</div>');
            })
            .always(function () {
                $sonuclar.css('opacity', 1);
            });
    }

    // "Ara" butonu: tam sayfa gönderimi engellenir, AJAX yapılır
    $form.on('submit', function (e) {
        e.preventDefault();
        ara();
    });

    // Tarih / sıralama değişince hemen; şehir yazarken 400 ms durunca ara
    $form.on('change', 'select, input[type=date]', ara);
    $form.on('input', 'input[list]', function () {
        clearTimeout(bekleme);
        bekleme = setTimeout(ara, 400);
    });

    ara();   // sayfa açılınca tüm yaklaşan uçuşlar
});
