(omega, logo, compactLogo) => {
  if (window !== top) return;
  // WebView2 focuses the first link on mouse activation and route changes.
  // Only reveal the skip target when the user is navigating with Tab.
  const keyboard=on=>document.documentElement.toggleAttribute('data-fr-tab',on);
  document.addEventListener('keydown',e=>{if(e.key==='Tab')keyboard(true)},true);
  document.addEventListener('pointerdown',()=>keyboard(false),true);
  window.addEventListener('blur',()=>keyboard(false));
  const style = document.createElement('style');
  style.textContent = `
    :root:not([data-fr-tab]) a[href="#main-content"]:focus{
      clip-path:inset(50%)!important;pointer-events:none!important;opacity:0!important
    }
    .sidebar-logo span:has(> img[data-furrow-logo=wordmark]) {width:136px!important;height:54px!important}
    .sidebar-logo span:has(> img[data-furrow-logo=mark]) {width:43px!important;height:43px!important}
    img[data-furrow-logo=mark]{width:32px!important;height:32px!important;margin:auto;border-radius:0!important}
    [data-furrow-logo] {object-fit:contain!important;opacity:1!important;filter:none!important}
    .sidebar-logo,.sidebar-logo:hover {mix-blend-mode:normal!important;opacity:1!important;filter:none!important;background:transparent!important}
    header a:has(img[data-furrow-logo]) {mix-blend-mode:screen!important}
    .sidebar-logo,header a:has(img[data-furrow-logo]) {text-decoration:none!important}
    span:has(> img[data-furrow-logo=wordmark]) {display:flex!important;align-items:center;justify-content:flex-start}
    img[data-furrow-logo=wordmark] {width:44px!important;height:44px!important;flex:none;filter:none!important}
    span:has(> img[data-furrow-logo=wordmark]){gap:8px}
    span:has(> img[data-furrow-logo=wordmark])::after {content:"Furrow";font:600 20px/24px "Segoe UI",sans-serif;
      letter-spacing:normal;text-shadow:none;color:var(--foreground,#fafafa)}
    #furrow-omega {margin-top:18px;padding-top:18px;border-top:1px solid var(--border,#303036)}
    #furrow-omega > div {display:flex;align-items:flex-start;justify-content:space-between;gap:16px;flex-wrap:wrap}
    #furrow-omega button {flex:none}
    #furrow-settings {display:flex;align-items:center;gap:16px;width:100%;text-align:left;
      background:var(--fr-panel,var(--card,#17171a));color:inherit;border:1px solid var(--fr-edge,var(--border,#333));
      border-radius:var(--fr-banner,14px);padding:16px 20px;margin-bottom:16px;cursor:pointer;font:inherit}
    #furrow-settings:hover,#furrow-settings:focus-visible {border-color:var(--fr-key,#f2bc62)}
    #furrow-settings img {width:32px;height:32px}
    #furrow-settings small {display:block;color:var(--fr-muted,var(--muted-foreground,#aaa));margin-top:3px}
    #furrow-settings::after {content:'›';margin-left:auto;font-size:24px}
  `;
  document.head.append(style);
  const compareSpeeds=()=>window.open('https://speedtest.omegamedia.cc/','_blank','noreferrer');
  if(omega){window.frCompareSpeeds=compareSpeeds;window.dispatchEvent(new Event('furrow-omega'))}
  let card,template;
  // Mirror the live Connection row without copying IDs, handlers or test state.
  function setting(test,host){
    let row=test;
    while(row.parentElement!==host && !row.previousElementSibling)row=row.parentElement;
    const label=row.previousElementSibling;
    const title=label?.children.length>1?label.firstElementChild:label;
    const hint=(title!==label&&title?.nextElementSibling)||host.querySelector('p');
    function part(source,tag,text){
      const nativeTag=source?.localName;
      const node=document.createElement(['strong','span','p','label','small'].includes(nativeTag)?nativeTag:tag);
      if(source){
        node.className=source.className;
        for(const key of ['slot','size','variant'])if(source.dataset[key])node.dataset[key]=source.dataset[key];
        const css=getComputedStyle(source);
        if(tag!=='button')for(const key of ['display','marginTop','marginBottom'])node.style[key]=css[key];
        for(const key of ['fontFamily','fontSize','fontWeight','lineHeight','letterSpacing','color'])node.style[key]=css[key];
      }
      if(text)node.textContent=text;
      return node;
    }
    const wrap=document.createElement('div'),line=document.createElement('div'),copy=document.createElement('div');
    wrap.id='furrow-omega';
    if(row.parentElement!==host)line.className=row.parentElement.className;
    if(title!==label)copy.className=label.className;
    const caption=part(title,'div','Omega routes');
    const note=part(hint,'div','Compare CDN speeds to find your fastest route to Omega.');
    if(!hint)note.style.color='var(--muted-foreground)';
    copy.append(caption,note);
    const compare=part(test,'button','Compare speeds');
    compare.style.removeProperty('color');
    compare.type='button';compare.onclick=compareSpeeds;
    if(row===test)line.append(copy,compare);
    else {const actions=document.createElement('div');actions.className=row.className;actions.append(compare);line.append(copy,actions)}
    wrap.append(line);
    return wrap;
  }
  document.addEventListener("click", e => {
    const link = e.target.closest?.(".sidebar-logo,header a:has(img[data-furrow-logo])");
    if (!link || e.button !== 0 || e.ctrlKey || e.metaKey) return;
    e.preventDefault();
    e.stopImmediatePropagation();
    const home = link.getAttribute("href");
    const url = new URL(home || "/", location.origin);
    location.assign(url.origin === location.origin ? url.pathname : "/");
  },true);
  let primary,full,compact;
  const settingsRoute=()=>/\/settings(?:\/|$)/.test(location.pathname);
  function desktopSettings(){
    const existing=document.getElementById('furrow-settings');
    const first=settingsRoute() && document.querySelector('section.settings-section');
    const host=first?.parentElement || (settingsRoute() && document.querySelector('main'));
    if(!host){existing?.remove();return}
    if(existing?.parentElement===host)return;
    const button=existing||document.createElement('button');
    button.type='button';
    button.id='furrow-settings';
    button.innerHTML='<img alt=""><span><strong>Furrow</strong><small>About · Updater · What’s new</small></span>';
    button.firstChild.src=compact;
    button.onclick=e=>{if(e.isTrusted)window.open('#furrow-settings','_blank')};
    host.insertBefore(button,first||host.firstChild);
  }
  function update() {
    const colour=getComputedStyle(document.documentElement).getPropertyValue('--fr-key').trim()||'#f2bc62';
    if(colour!==primary){
      primary=colour;
      const svg=atob(logo.split(',')[1]).replace(/#f2bc62/g,colour);
      full='data:image/svg+xml;base64,'+btoa(svg);
      compact='data:image/svg+xml;base64,'+btoa(atob(compactLogo.split(',')[1]).replace(/#f2bc62/g,colour));
    }
    for (const img of document.querySelectorAll('.sidebar-logo .sidebar-fade img, header a[href="/"] img, a[href="/"] img.object-contain, img[src*="/branding/assets/wordmark"], img[src*="/branding/assets/mark"],img[src$="/silo-wordmark-sidebar.png"]')) {
      if (!img.closest('.sidebar-fade') && !/branding\/assets|silo-wordmark|silo-icon/.test(img.src) && !img.closest('header') && !img.dataset.furrowLogo) continue;
      const small = img.dataset.furrowLogo==='mark' || img.parentElement.classList.contains('w-9') || img.classList.contains('rounded-lg') || img.src.includes('/branding/assets/mark');

      const src=small?compact:full;
      if (img.getAttribute('src') !== src) {
        img.dataset.furrowLogo = small ? 'mark' : 'wordmark';
        img.removeAttribute('srcset');
        img.src = src;
        img.alt = 'Furrow';
        const link = img.closest('a[href="/"]');
        if (link) link.setAttribute('aria-label','Furrow');
      }
    }
    desktopSettings();
    if (!omega || !/\/settings\/playback\/?$/.test(location.pathname)) { card?.remove(); return; }
    const test = window.frHooks ? window.frHooks.find('speedTest') :
      [...document.querySelectorAll('section.settings-section button')].find(b => /^(test speed|testing[.…]*)$/i.test(b.textContent.trim()));
    if (!test){card?.remove();return;}
    const group = test.closest('section.settings-section');
    const host = group ? group.firstElementChild.lastElementChild : test.parentElement.parentElement.parentElement;
    if(host!==test&&host?.contains(test)&&(template!==test||card?.parentElement!==host)){
      card?.remove();
      template=test;
      card=setting(test,host);
      host.append(card);
    }
  }
  const watch=changes=>{
    if(!changes.some(c=>{
      if(c.target.closest?.('.fr-pagebar'))return false;
      if(c.type==='attributes')return c.target.matches('img') && !!c.target.closest('header,aside,.sidebar-logo,a[href="/"]');
      if(settingsRoute() || document.getElementById('furrow-settings'))return true;
      return [...c.addedNodes].some(n=>n.nodeType===1 &&
        (n.matches('header,aside,.sidebar-logo,img')||n.querySelector('header,aside,.sidebar-logo,img.object-contain')));
    }))return;
    update();
  };
  if(window.frHooks)window.frHooks.observe(watch);
  else new MutationObserver(watch).observe(document.documentElement,{subtree:true,childList:true,attributeFilter:['src']});
  window.addEventListener('furrow-theme',update);
  update();
}
