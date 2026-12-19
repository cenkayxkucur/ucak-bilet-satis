// =====================================================================
// hesap.js — Kayıt ve Giriş sayfaları
// =====================================================================

// JS #1 (jQuery + AJAX): kayıt formunda e-posta alanından çıkınca "bu e-posta kullanılıyor mu?"
// Sunucuya form gönderilmeden önce kullanıcı uyarılır. Asıl kontrol yine sunucuda (UNIQUE kısıtı).
$(function () {
    const $email = $('input[data-kontrol-url]');
    if ($email.length === 0) return;                    // giriş sayfasında bu alan yok

    $email.on('blur', function () {
        const deger = $(this).val().trim();
        if (deger === '') return;

        $.get($(this).data('kontrol-url'), { email: deger })     // GET /Hesap/EmailKullaniliyor?email=...
            .done(function (cevap) {
                $('#emailUyari').toggleClass('d-none', !cevap.kullaniliyor);
            });
    });
});

// JS #7 (SAF DOM — jQuery YOK): şifreyi göster/gizle.
// document.querySelectorAll + addEventListener + doğrudan özellik değiştirme.
document.querySelectorAll('[data-sifre-goster]').forEach(function (dugme) {
    dugme.addEventListener('click', function () {
        const kutu = document.getElementById(dugme.dataset.sifreGoster);   // data-sifre-goster="Sifre"
        const gizliydi = kutu.type === 'password';

        kutu.type = gizliydi ? 'text' : 'password';
        dugme.querySelector('i').className = gizliydi ? 'bi bi-eye-slash' : 'bi bi-eye';
        dugme.setAttribute('aria-label', gizliydi ? 'Şifreyi gizle' : 'Şifreyi göster');
    });
});
