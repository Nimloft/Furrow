(omega, logo, mark) => {
  if (window !== top) return;
  const style = document.createElement('style');
  style.textContent = `
    .sidebar-logo span:has(> img[data-furrow-logo=wordmark]) {width:136px!important;height:54px!important}
    .sidebar-logo span:has(> img[data-furrow-logo=mark]) {width:43px!important;height:43px!important}
    [data-furrow-logo] {object-fit:contain!important;opacity:1!important;filter:none!important}
    .sidebar-logo,.sidebar-logo:hover {mix-blend-mode:normal!important;opacity:1!important;filter:none!important;background:transparent!important}
    header a:has(img[data-furrow-logo]) {mix-blend-mode:screen!important}
    .sidebar-logo,header a:has(img[data-furrow-logo]) {text-decoration:none!important}
    span:has(> img[data-furrow-logo=wordmark]) {display:flex!important;align-items:center;justify-content:flex-start}
    img[data-furrow-logo=wordmark] {width:33%!important;height:100%!important;filter:brightness(0) invert(1)!important}
    :root[data-fr-theme=Cassette] img[data-furrow-logo=wordmark]{filter:none!important}
    span:has(> img[data-furrow-logo=wordmark]){gap:8px}
    span:has(> img[data-furrow-logo=wordmark])::after {content:"Furrow";font:900 1.36em "Segoe UI",sans-serif;letter-spacing:-.04em;color:var(--foreground,#fafafa)}
    #furrow-omega {display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;
      gap:16px;margin-top:18px;padding:18px 0 0;border-top:1px solid var(--border,#303036);font-size:15px}
    #furrow-omega p {color:var(--muted-foreground,#aaaab5);font-size:14px;margin:4px 0 0}
    #furrow-omega a {color:var(--primary,#f6ae36);border:1px solid var(--border,#38383c);
      border-radius:10px;font-weight:600;text-decoration:none;padding:9px 15px;white-space:nowrap}
    #furrow-omega a:hover {background:color-mix(in srgb,var(--primary,#f6ae36) 10%,transparent)}
  `;
  document.head.append(style);
  const card = document.createElement('div');
  card.id = 'furrow-omega';
  card.innerHTML = '<div><strong>Furrow detected Omega</strong><p>Compare CDN speeds to find your fastest route to Omega.</p></div>' +
    '<a href="https://speedtest.omegamedia.cc/" target="_blank" rel="noreferrer">Find fastest route ↗</a>';
  document.addEventListener("click", e => {
    const link = e.target.closest?.(".sidebar-logo,header a:has(img[data-furrow-logo])");
    if (!link || e.button !== 0 || e.ctrlKey || e.metaKey) return;
    e.preventDefault();
    e.stopImmediatePropagation();
    const home = link.getAttribute("href");
    const url = new URL(home || "/", location.origin);
    location.assign(url.origin === location.origin ? url.pathname : "/");
  },true);
  function update() {
    for (const img of document.querySelectorAll('.sidebar-logo .sidebar-fade img, header a[href="/"] img, a[href="/"] img.object-contain, img[src*="/branding/assets/wordmark"], img[src*="/branding/assets/mark"],img[src$="/silo-wordmark-sidebar.png"]')) {
      if (!img.closest('.sidebar-fade') && !/branding\/assets|silo-wordmark|silo-icon/.test(img.src) && !img.closest('header') && !img.dataset.furrowLogo) continue;
      const small = img.dataset.furrowLogo==='mark' || img.parentElement.classList.contains('w-9') || img.classList.contains('rounded-lg') || img.src.includes('/branding/assets/mark');
      const src = small ? mark : logo;
      if (img.getAttribute('src') !== src) {
        img.dataset.furrowLogo = small ? 'mark' : 'wordmark';
        img.removeAttribute('srcset');
        img.src = src;
        img.alt = 'Furrow';
        const link = img.closest('a[href="/"]');
        if (link) link.setAttribute('aria-label','Furrow');
      }
    }
    if (!omega || !/\/settings\/playback\/?$/.test(location.pathname)) { card.remove(); return; }
    const test = window.frHooks ? window.frHooks.find('speedTest') :
      [...document.querySelectorAll('section.settings-section button')].find(b => /^(test speed|testing[.…]*)$/i.test(b.textContent.trim()));
    if (!test) return;
    const group = test.closest('section.settings-section');
    const host = group ? group.firstElementChild.lastElementChild : test.parentElement.parentElement.parentElement;
    if (host && card.parentElement !== host) host.append(card);
  }
  let queued = false;
  new MutationObserver(changes => {
    if(queued)return;
    if(!changes.some(c=>{
      if(c.target.closest?.('.fr-dash,.fr-pagebar,.fr-lab'))return false;
      if(c.type==='attributes')return c.target.matches('img') && !!c.target.closest('header,aside,.sidebar-logo,a[href="/"]');
      if(omega && location.pathname.startsWith('/settings/'))return true;
      return [...c.addedNodes].some(n=>n.nodeType===1 &&
        (n.matches('header,aside,.sidebar-logo,img')||n.querySelector('header,aside,.sidebar-logo,img.object-contain')));
    }))return;
    queued = true;
    requestAnimationFrame(() => { queued = false; update(); });
  }).observe(document.documentElement,{subtree:true,childList:true,attributes:true,attributeFilter:['src']});
  update();
}
