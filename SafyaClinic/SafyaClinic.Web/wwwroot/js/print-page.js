// M6a: printed documents. The Print button prints the page; a select marked data-submit-on-change
// (paper size, design) reloads the page with the new choice.
(function () {
    'use strict';
    document.querySelectorAll('[data-print]').forEach(function (button) {
        button.addEventListener('click', function () { window.print(); });
    });
    document.querySelectorAll('select[data-submit-on-change]').forEach(function (select) {
        select.addEventListener('change', function () { if (select.form) select.form.submit(); });
    });
})();
