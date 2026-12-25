# 3. React front end

25 December 2026 · Accepted

The screens are React with strict TypeScript, built by Vite and served by the .NET application. The
typed client is generated from the API on every build and is not committed, so a changed endpoint
breaks the build instead of the page.

The packages we ship, and why:

| Package | Reason |
|---|---|
| `react`, `react-dom` | The screens |
| `@tanstack/react-query` | Loading, refreshing and retrying server data |
| `openapi-fetch` | The small typed client over `fetch` |
