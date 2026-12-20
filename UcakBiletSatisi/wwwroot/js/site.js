// =====================================================================
// site.js — tüm sayfalarda yüklenen ortak JavaScript (jQuery)
// =====================================================================

// 1) Tüm jQuery AJAX isteklerine anti-forgery token başlığı ekle.
//    Sunucudaki global filtre (Program.cs → AutoValidateAntiforgeryToken) POST isteklerinde bunu bekler.
//    Token, _Layout.cshtml'deki @Html.AntiForgeryToken() gizli alanından okunur.
$(function () {
    const token = $('input[name="__RequestVerificationToken"]').first().val();
    $.ajaxSetup({ headers: { 'RequestVerificationToken': token } });
});

// 2) Sayfa yenilenmeden mesaj göster (TempData'nın AJAX karşılığı).
//    .text(): sunucudan gelen metin HTML olarak yorumlanmaz → XSS olmaz.
function bildirimGoster(tur, mesaj) {
    const $kutu = $('<div>', { 'class': `alert alert-${tur} alert-dismissible fade show`, role: 'alert' })
        .text(mesaj)
        .append($('<button>', { type: 'button', 'class': 'btn-close', 'data-bs-dismiss': 'alert', 'aria-label': 'Kapat' }));
    $('#ajaxBildirim').empty().append($kutu);
}

// 3) Onay penceresi: tarayıcının confirm() kutusu yerine _Layout.cshtml'deki Bootstrap modal'ı (#onayModal).
//    confirm() cevap gelene kadar sayfayı dondurur ve sonucu doğrudan döner; modal sayfayı dondurmaz,
//    bu yüzden sonuç Promise ile gelir: if (await onayIste('Silinsin mi?', 'Sil')) { ... }
function onayIste(metin, evetMetni) {
    return new Promise(function (sonuc) {
        const $modal = $('#onayModal');
        let evet = false;
        $('#onayMetin').text(metin);                                  // .text(): XSS yok
        $('#onayEvet').text(evetMetni || 'Evet')
            .off('click').on('click', function () { evet = true; bootstrap.Modal.getOrCreateInstance($modal[0]).hide(); });
        // Pencere hangi yolla kapanırsa kapansın (Evet, Vazgeç, X, Esc, dışına tıklama) sonuç bir kez bildirilir
        $modal.off('hidden.bs.modal').one('hidden.bs.modal', function () { sonuc(evet); });
        bootstrap.Modal.getOrCreateInstance($modal[0]).show();
    });
}

// 4) Genel silme düğmesi (JS #6): <button class="js-sil" data-url="..." data-ad="...">
//    $(document).on(...) = olay devretme: sonradan eklenen düğmeler de çalışır.
//    Başarıda düğmenin bulunduğu tablo satırı (tr) veya kart (.card) kaybolur.
$(document).on('click', '.js-sil', async function () {
    const $dugme = $(this);
    // data-onay varsa o soru sorulur (ör. bilet iptali), yoksa varsayılan "silinsin mi?"
    const soru = $dugme.data('onay') || `"${$dugme.data('ad')}" silinsin mi?`;
    if (!await onayIste(soru, $dugme.data('onay-dugme') || 'Sil')) return;

    $dugme.prop('disabled', true);                       // çift tıklamayı engelle
    $.ajax({ url: $dugme.data('url'), method: 'POST' })
        .done(function (cevap) {                         // 200
            $dugme.closest('tr, .card').fadeOut(400, function () { $(this).remove(); });
            bildirimGoster('success', cevap.mesaj);
        })
        .fail(function (xhr) {                           // 404 / 409 / diğer
            bildirimGoster('danger', xhr.responseJSON?.mesaj ?? 'Beklenmeyen bir hata oluştu.');
            $dugme.prop('disabled', false);
        });
});