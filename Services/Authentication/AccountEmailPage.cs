namespace Solo_Mate_backend.Services.Authentication;

internal static class AccountEmailPage
{
    internal const string Html = """
        <!doctype html><html lang="en"><meta charset="utf-8">
        <meta name="viewport" content="width=device-width,initial-scale=1">
        <title>SoloMate account</title>
        <style>body{font:18px system-ui;color:#183b31;max-width:30rem;margin:12vh auto;padding:1rem}button,input{display:block;font:inherit;padding:.65rem;margin:.8rem 0}button{background:#006957;color:white;border:0;border-radius:.6rem}p{line-height:1.5}</style>
        <main><p>SoloMate</p><h1 id="title"></h1><p id="message" role="status"></p><form id="form">
        <div id="fields" hidden><label>New password<input id="password" type="password" autocomplete="new-password" minlength="8" maxlength="128"></label>
        <label>Confirm password<input id="confirm" type="password" autocomplete="new-password"></label></div>
        <button id="submit" type="submit"></button></form></main>
        <script>
        const recovery = location.pathname.endsWith('/recover');
        const token = location.hash.slice(1);
        history.replaceState(null, '', location.pathname);
        const el = id => document.getElementById(id);
        el('title').textContent = recovery ? 'Reset your password' : 'Verify your email';
        document.title = el('title').textContent + ' | SoloMate';
        el('fields').hidden = !recovery;
        el('password').required = el('confirm').required = recovery;
        el('submit').textContent = recovery ? 'Save new password' : 'Verify email';
        let resetToken;
        function post(url, body) {
          return fetch(url, {method:'POST', headers:{'Content-Type':'application/json'}, body:JSON.stringify(body)});
        }
        if (!token) { el('form').hidden = true; el('message').textContent = 'Reopen the link from your latest SoloMate email.'; }
        el('form').onsubmit = async event => {
          event.preventDefault();
          if (recovery && el('password').value !== el('confirm').value) { el('message').textContent = 'Passwords must match.'; return; }
          el('submit').disabled = true;
          try {
            if (!resetToken) {
              const result = await post(location.pathname, token);
              if (!result.ok) { el('message').textContent = 'Request a fresh email link and try again.'; return; }
              if (recovery) resetToken = (await result.json()).resetToken;
            }
            if (recovery) {
              const saved = await post('../reset-password', {resetToken,newPassword:el('password').value,confirmPassword:el('confirm').value});
              if (!saved.ok) { el('message').textContent = 'Check your password or request a fresh recovery link.'; return; }
            }
            el('form').reset(); el('form').hidden = true;
            el('message').textContent = recovery ? 'Password updated. Return to SoloMate to log in.' : 'Email verified. Return to SoloMate to log in.';
          } catch { el('message').textContent = 'Connection failed. Please try again.'; }
          finally { el('submit').disabled = false; }
        };
        </script></html>
        """;
}
