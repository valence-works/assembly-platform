/** A plain form, so that the browser follows Assembly's answer. It works without knowing if a key is right. */
export function SignIn() {
  const isRefused = new URLSearchParams(window.location.search).has("refused");

  return (
    <main className="page alone stack">
      <h1>Sign in to Assembly</h1>
      <p className="soft">
        Open the link that Assembly showed when it started, or paste the key at the end of it.
      </p>
      <form action="/sign-in" className="stack">
        <label className="stack">
          Key
          <input
            className="field"
            name="key"
            type="password"
            autoComplete="current-password"
            required
          />
        </label>
        <div>
          <button className="button primary">Sign in</button>
        </div>
        {isRefused && (
          <p role="alert" className="error">
            That key is not right. A new start can have a new key.
          </p>
        )}
      </form>
    </main>
  );
}
