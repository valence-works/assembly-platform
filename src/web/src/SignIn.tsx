/** A plain form, so that the browser follows Assembly's answer. It works without knowing if a key is right. */
export function SignIn() {
  const isRefused = new URLSearchParams(window.location.search).has("refused");

  return (
    <main>
      <h1>Sign in to Assembly</h1>
      <p>Open the link that Assembly showed when it started, or paste the key at the end of it.</p>
      <form action="/sign-in">
        <label>
          Key
          <input name="key" type="password" autoComplete="current-password" required />
        </label>
        <button>Sign in</button>
        {isRefused && <p role="alert">That key is not right. A new start can have a new key.</p>}
      </form>
    </main>
  );
}
