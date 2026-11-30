(function () {
  // ── Theme ──────────────────────────────────────────
  const stored = localStorage.getItem('theme');
  const prefersDark = window.matchMedia('(prefers-color-scheme: dark)').matches;
  if (stored === 'light' || (!stored && !prefersDark)) {
    document.body.classList.add('light');
  }

  function applyThemeLabel() {
    const btn = document.getElementById('theme-toggle');
    if (!btn) return;
    btn.textContent = document.body.classList.contains('light') ? '🌙  ダークモード' : '☀️  ライトモード';
  }

  // ── Sidebar HTML injection ─────────────────────────
  // root: ルートからの相対パス（例: ルートなら '', pages/ なら '../'）
  function injectSidebar(root) {
    const r = root || '';
    const sidebar = document.getElementById('sidebar');
    if (!sidebar) return;

    sidebar.innerHTML = `
      <div class="brand">
        <img src="${r}assets/Icon.png" alt="Logo">
        <div>
          <div class="brand-name">Mod Manager</div>
          <div class="brand-sub">Among Us</div>
        </div>
      </div>
      <nav>
        <div class="nav-group">メニュー</div>
        <a class="nav-item" href="${r}index.html"      data-page="home">    <span class="nav-icon">⌂</span>ホーム</a>
        <a class="nav-item" href="${r}pages/releases.html" data-page="releases"><span class="nav-icon">↓</span>ダウンロード</a>
        <a class="nav-item" href="${r}pages/news.html"     data-page="news">    <span class="nav-icon">◎</span>お知らせ</a>
        <a class="nav-item" href="${r}blog/index.html"     data-page="blog">    <span class="nav-icon">✎</span>Blog</a>
        <a class="nav-item" href="${r}pages/faq.html"      data-page="faq">     <span class="nav-icon">?</span>FAQ</a>
        <a class="nav-item" href="${r}pages/about.html"    data-page="about">   <span class="nav-icon">i</span>このアプリについて</a>
        <div class="nav-group" style="margin-top:14px;">リンク</div>
        <a class="nav-item" href="https://discord.gg/nFhkYmf9At" target="_blank"><span class="nav-icon">✦</span>Discord</a>
        <a class="nav-item" href="https://github.com/Tabasco1410/AmongUsModManager" target="_blank"><span class="nav-icon">⌥</span>GitHub</a>
      </nav>
      <div class="nav-footer">
        <div class="version-chip">
          <span class="version-dot"></span>
          最新 <span id="latest-version">—</span>
        </div>
        <button id="theme-toggle" class="theme-btn">☀️  ライトモード</button>
      </div>
    `;

    // Active link
    const normalizePath = value => {
      const pathname = new URL(value, location.href).pathname
        .replace(/\/index(?:\.html)?$/i, '')
        .replace(/\.html$/i, '')
        .replace(/\/+$/, '');
      return pathname || '/';
    };
    const currentPath = normalizePath(location.pathname);
    const matchingLinks = [...sidebar.querySelectorAll('.nav-item[href]')]
      .filter(a => a.origin === location.origin)
      .map(a => ({ link: a, path: normalizePath(a.href) }))
      .filter(({ path }) =>
        currentPath === path ||
        (path !== '/' && currentPath.startsWith(`${path}/`))
      )
      .sort((a, b) => b.path.length - a.path.length);
    if (matchingLinks.length) {
      matchingLinks[0].link.classList.add('active');
      matchingLinks[0].link.setAttribute('aria-current', 'page');
    }

    // Theme toggle
    applyThemeLabel();
    const themeBtn = document.getElementById('theme-toggle');
    if (themeBtn) {
      themeBtn.addEventListener('click', () => {
        document.body.classList.toggle('light');
        localStorage.setItem('theme', document.body.classList.contains('light') ? 'light' : 'dark');
        applyThemeLabel();
      });
    }

    // Fetch version
    fetch('https://api.github.com/repos/Tabasco1410/AmongUsModManager/releases/latest')
      .then(r => r.json())
      .then(d => { const el = document.getElementById('latest-version'); if (el) el.textContent = d.tag_name || '—'; })
      .catch(() => {});
  }

  // ── Init ───────────────────────────────────────────
  window.addEventListener('DOMContentLoaded', () => {
    // rootパスは各ページの <meta name="root"> で指定
    const rootMeta = document.querySelector('meta[name="root"]');
    const root = rootMeta ? rootMeta.content : '';
    injectSidebar(root);

    // Hamburger
    const ham = document.getElementById('hamburger');
    const sidebar = document.getElementById('sidebar');
    if (ham && sidebar) {
      ham.addEventListener('click', () => sidebar.classList.toggle('show'));
      document.addEventListener('click', e => {
        if (!sidebar.contains(e.target) && e.target !== ham) sidebar.classList.remove('show');
      });
    }

    // Back to top
    const btt = document.getElementById('back-to-top');
    if (btt) {
      window.addEventListener('scroll', () => btt.classList.toggle('show', window.scrollY > 300));
      btt.addEventListener('click', () => window.scrollTo({ top: 0, behavior: 'smooth' }));
    }
  });
})();