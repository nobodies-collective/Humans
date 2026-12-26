// An emailed link opens in Safari, which doesn't share its sign-in with the installed iPhone app. Only that app has
// navigator.standalone set, so only there does the "Check your email" page offer to take the link by hand.
(function () {
    var form = document.getElementById('paste-sign-in-link');
    if (!form || navigator.standalone !== true) return;
    form.hidden = false;

    var input = form.querySelector('input');
    form.addEventListener('submit', function (e) {
        e.preventDefault();
        var link = null;
        try { link = new URL(input.value.trim()); } catch (_) { /* not a URL */ }
        var isSignIn = link !== null && /^\/Account\/SignInLink(Confirm|Signup)$/i.test(link.pathname);
        input.classList.toggle('is-invalid', !isSignIn);
        input.setAttribute('aria-invalid', String(!isSignIn));
        input.setAttribute('aria-describedby', (isSignIn ? '' : 'pasted-link-error ') + 'pasted-link-help');
        if (isSignIn) location.assign(link.pathname + link.search);
        else input.focus();
    });
})();
