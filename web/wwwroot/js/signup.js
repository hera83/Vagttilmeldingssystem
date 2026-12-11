// Ledige vagter: opdaterer panelet "Valgte vagter", mens brugeren krydser af.
// Kun visning. Serveren afgør alt ved Bekræft tilmelding, og formularen virker også uden JavaScript.
// Elementerne slås op hver gang, fordi live-opdateringen (realtime.js) kan udskifte hele formularen.
(function () {
    'use strict';

    // Ingen overlappende vagter (step 28): en vagt i samme tidsrum som en afkrydset vagt kan ikke vælges, og rækken
    // fortæller hvorfor. Vagter, serveren har spærret (fuld eller samme tidsrum som en af brugerens egne vagter),
    // har data-locked="true" og røres ikke. Start og slut er millisekunder siden 1970; vagter, der støder op til hinanden, må godt vælges.
    function syncOverlaps(form, checked) {
        form.querySelectorAll('input[name="ShiftIds"]').forEach(function (input) {
            if (input.checked || input.getAttribute('data-locked') === 'true') {
                return;
            }

            var start = Number(input.getAttribute('data-start'));
            var end = Number(input.getAttribute('data-end'));
            var other = null;
            for (var i = 0; i < checked.length; i++) {
                var otherStart = Number(checked[i].getAttribute('data-start'));
                var otherEnd = Number(checked[i].getAttribute('data-end'));
                if (start < otherEnd && otherStart < end) {
                    other = checked[i];
                    break;
                }
            }

            input.disabled = other !== null;
            var row = input.closest('tr');
            var note = row ? row.querySelector('[data-overlap-note]') : null;
            if (note) {
                note.querySelector('[data-overlap-text]').textContent = other
                    ? 'Samme tidsrum som ' + other.getAttribute('data-title') + ', som du har valgt. Fjern fluebenet der for at vælge denne.'
                    : '';
                note.hidden = other === null;
            }
        });
    }

    function update() {
        var form = document.querySelector('[data-signup]');
        if (!form) {
            return;
        }

        var list = form.querySelector('[data-selected-list]');
        var count = form.querySelector('[data-selected-count]');
        var empty = form.querySelector('[data-selected-empty]');
        var submit = form.querySelector('[data-submit]');
        var profileComplete = form.getAttribute('data-profile-complete') === 'true';
        var checked = Array.prototype.slice.call(form.querySelectorAll('input[name="ShiftIds"]:checked'));

        syncOverlaps(form, checked);

        list.textContent = '';
        checked.forEach(function (input) {
            var item = document.createElement('li');
            var title = document.createElement('strong');
            title.textContent = input.getAttribute('data-title');
            var when = document.createElement('span');
            when.className = 'muted small';
            when.textContent = input.getAttribute('data-when');
            item.appendChild(title);
            item.appendChild(when);
            list.appendChild(item);
        });

        form.querySelectorAll('input[name="ShiftIds"]').forEach(function (input) {
            var row = input.closest('tr');
            if (row) { row.classList.toggle('is-selected', input.checked); }
        });

        count.textContent = String(checked.length);
        empty.hidden = checked.length > 0;
        // Uden net kan der ikke tilmeldes (pwa.js viser bjælken "Du er offline").
        submit.disabled = !profileComplete || checked.length === 0 || navigator.onLine === false;
    }

    document.addEventListener('change', function (event) {
        if (event.target && event.target.name === 'ShiftIds') {
            update();
        }
    });

    document.addEventListener('live:updated', update);
    window.addEventListener('online', update);
    window.addEventListener('offline', update);

    // Undgå dobbelt-klik, der sender formularen to gange.
    document.addEventListener('submit', function (event) {
        var form = event.target;
        if (form instanceof HTMLFormElement && form.hasAttribute('data-signup') && !event.defaultPrevented) {
            var submit = form.querySelector('[data-submit]');
            if (submit) {
                submit.disabled = true;
                submit.setAttribute('aria-busy', 'true');
            }
        }
    });

    update();
})();
