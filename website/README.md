# Contwist website

Static landing page: no build step, no framework. Deploy the folder as-is to
GitHub Pages, Netlify, Cloudflare Pages or Vercel (publish dir: `website`).

    index.html   page + SEO/OG meta + JSON-LD
    css/         styles.css (responsive: 1440 / 1280 / 960 / 560)
    js/          main.js (reveal, compare slider, menu, hero scaling)
    assets/      optimized WebP/PNG images, icons, og-image
    fonts/       self-hosted Plus Jakarta Sans

Preview: `python -m http.server` inside this folder.

Before launch, check: domain in `index.html` (canonical/og:url/og:image),
`robots.txt`, `sitemap.xml` (currently `https://contwist.atiqisrak.space/`), and the
Download link (GitHub `releases/latest`).
