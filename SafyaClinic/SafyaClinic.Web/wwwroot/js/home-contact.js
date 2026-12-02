// H1: the home page's contact form. A web page can't send a WhatsApp or Instagram message for the patient, so:
// - WhatsApp opens with the message already written, addressed to the clinic's number; the patient presses Send.
// - Instagram can't be given a message, so the message is copied and the clinic's chat opens; the patient pastes it.
// <form id="contactForm" data-whatsapp="https://wa.me/20…" data-instagram="https://ig.me/m/…"
//       data-label-name data-label-phone data-text-whatsapp data-text-copied data-text-copy-failed>
//   … <button data-send="whatsapp|instagram"> … <p class="home-contact__status" role="status">
(function (root) {
    'use strict';

    // The text the clinic receives: who wrote, how to reach them, then the message.
    function compose(labels, name, phone, message) {
        return labels.name + ': ' + name.trim() + '\n' +
            labels.phone + ': ' + phone.trim() + '\n\n' +
            message.trim();
    }

    // The WhatsApp link with the message filled in.
    function whatsAppUrl(base, text) {
        return base + '?text=' + encodeURIComponent(text);
    }

    root.HomeContact = { compose: compose, whatsAppUrl: whatsAppUrl };
    if (typeof document === 'undefined') return;

    var form = document.getElementById('contactForm');
    if (!form) return;
    var status = form.querySelector('.home-contact__status');

    function say(text) {
        if (status) status.textContent = text || '';
    }

    // Copies while the click is still in progress, so it works before the new tab takes the focus.
    function copy(text) {
        var area = document.createElement('textarea');
        area.value = text;
        area.setAttribute('readonly', '');
        area.className = 'visually-hidden';
        document.body.appendChild(area);
        area.select();
        var copied = false;
        try { copied = document.execCommand('copy'); } catch (e) { copied = false; }
        document.body.removeChild(area);
        if (navigator.clipboard && navigator.clipboard.writeText) {
            navigator.clipboard.writeText(text).catch(function () { /* the copy above may still have worked */ });
            copied = true;
        }
        return copied;
    }

    form.addEventListener('submit', function (e) { e.preventDefault(); });

    form.querySelectorAll('[data-send]').forEach(function (button) {
        button.addEventListener('click', function () {
            if (!form.checkValidity()) {
                say('');
                form.reportValidity();
                return;
            }
            var text = compose(
                { name: form.dataset.labelName, phone: form.dataset.labelPhone },
                form.elements.name.value, form.elements.phone.value, form.elements.message.value);

            if (button.dataset.send === 'whatsapp') {
                say(form.dataset.textWhatsapp);
                window.open(whatsAppUrl(form.dataset.whatsapp, text), '_blank', 'noopener');
            } else {
                say(copy(text) ? form.dataset.textCopied : form.dataset.textCopyFailed);
                window.open(form.dataset.instagram, '_blank', 'noopener');
            }
        });
    });
})(typeof window !== 'undefined' ? window : globalThis);
