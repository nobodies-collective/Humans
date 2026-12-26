// An emailed link opens in Safari, which doesn't share its sign-in with the installed iPhone app. Only that app has
// navigator.standalone set, so only there do the sign-in pages offer to take the link by hand.
(function () {
    var form = document.getElementById('paste-sign-in-link');
    if (!form || navigator.standalone !== true) return;
    form.hidden = false;

    var input = form.querySelector('input');
    function mark(wrong) {
        input.classList.toggle('is-invalid', wrong);
        input.setAttribute('aria-invalid', String(wrong));
        input.setAttribute('aria-describedby', (wrong ? 'pasted-link-error ' : '') + 'pasted-link-help');
    }
    input.addEventListener('input', function () { mark(false); });
    form.addEventListener('submit', function (e) {
        e.preventDefault();
        var link = null;
        try { link = new URL(input.value.trim()); } catch (_) { /* not a URL */ }
        var isSignIn = link !== null && /^\/Account\/SignInLink(Confirm|Signup)$/i.test(link.pathname);
        mark(!isSignIn);
        if (isSignIn) location.assign(link.pathname + link.search);
        else input.focus();
    });
})();
