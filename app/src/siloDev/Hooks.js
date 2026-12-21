// Furrow's contract with the Silo web client. Every Silo selector or English
// label a Furrow feature relies on is listed in hooks.json, which the host
// prepends as window.frHookList. Features look hooks up here, and Shift+F2 →
// Integration health reports which ones the current server still provides.
// scripts/check-silo-hooks.ps1 checks the same list against a server's bundle.
(()=>{
  if(window!==top || window.frHooks)return;
  const list=Array.isArray(window.frHookList)?window.frHookList:[];
  const byName=new Map(list.map(h=>[h.name,h]));
  const key='furrow.hooks.v1';
  let seen;
  try{seen=JSON.parse(localStorage.getItem(key))||{}}catch{seen={}}
  const routes=new Map(list.map(h=>[h,new RegExp(h.route||'^/')]));
  const applies=h=>{
    const re=routes.get(h),path=location.pathname;
    return re.test(path)||re.test(path.replace(/^\/[^/]+(?=\/)/,''));
  };
  // Silo translates its labels. hookLabels.json holds every language's text for
  // the message keys a hook names (scripts/check-silo-hooks.ps1 -UpdateLabels).
  // A prefix keeps its separator ("Subtitles, "), so "Subtitles tools" is not a match.
  const lower=s=>(s||'').normalize('NFC').trim().toLocaleLowerCase();
  const bare=s=>lower(s).replace(/[\s,:;.…]+$/,'');
  const labelSets=new Map(list.filter(h=>h.labels).map(h=>{
    const texts=h.labels.flatMap(k=>(window.frHookLabels||{})[k]||[]).filter(Boolean);
    return [h.name,texts.map(t=>({full:lower(t),bare:bare(t)})).filter(t=>t.bare)];
  }));
  const label=(h,e)=>(h.attr==='aria-label'?e.getAttribute('aria-label'):(e.getAttribute('aria-label')||e.innerText||e.textContent))||'';
  function translated(h,root){
    const texts=labelSets.get(h.name);
    if(!texts?.length)return [];
    return [...root.querySelectorAll(h.within||'*')].filter(e=>{
      const raw=label(h,e),value=bare(raw);
      return value && texts.some(t=>value===t.bare||(h.match==='prefix'&&lower(raw).startsWith(t.full)));
    });
  }
  function all(name,root=document){
    const h=byName.get(name);
    if(!h)return [];
    let found;
    if(h.text){
      const re=new RegExp(h.text,'i');
      found=[...root.querySelectorAll(h.within||'*')].filter(e=>re.test(label(h,e).trim()));
    }else{
      try{found=[...root.querySelectorAll(h.selector)]}catch{found=[]}
    }
    if(!h.labels)return found;
    const extra=translated(h,root).filter(e=>!found.includes(e));
    if(!extra.length)return found;
    // Keep document order so find() returns the first match on the page.
    return [...found,...extra].sort((a,b)=>a===b?0:a.compareDocumentPosition(b)&Node.DOCUMENT_POSITION_FOLLOWING?-1:1);
  }
  function find(name,root=document){
    const hook=byName.get(name);
    if(hook?.selector&&!hook.labels&&!hook.text)return root.querySelector(hook.selector);
    return all(name,root)[0]||null;
  }
  const party=()=>/(?:^|[/?&#])(?:watch[-_]?party|watch[-_]?together|party)(?:[-_]?id)?(?:[=/&#?]|$)/i.test(location.pathname+location.search+location.hash);
  let dirty=false;
  function record(){
    const now=Date.now();
    for(const h of list){
      if((!seen[h.name]||now-seen[h.name]>60000) && applies(h) && find(h.name)){
        seen[h.name]=now;dirty=true
      }
    }
    if(dirty){dirty=false;try{localStorage.setItem(key,JSON.stringify(seen))}catch{}}
  }
  function health(){
    record();
    return list.map(h=>({name:h.name,feature:h.feature,optional:!!h.optional,
      applies:applies(h),found:applies(h)?!!find(h.name):null,lastSeen:seen[h.name]||0}));
  }

  // One shared, frame-batched observer for every Furrow script. Subscribers get
  // the mutation records collected since the last frame instead of each script
  // observing the whole document separately.
  const subscribers=new Set();
  let pending=[],frame=0,recordTimer=0;
  function flush(){
    frame=0;
    const changes=pending;pending=[];
    for(const run of subscribers){try{run(changes)}catch(e){console.warn('Furrow observer',e)}}
    if(!recordTimer)recordTimer=setTimeout(()=>{recordTimer=0;record()},1500);
  }
  function start(){
    new MutationObserver(changes=>{
      pending.push(...changes);
      // requestAnimationFrame pauses while the window is hidden or minimised.
      if(!frame)frame=document.hidden?setTimeout(flush,250):requestAnimationFrame(flush);
    }).observe(document.body,{childList:true,subtree:true,attributeFilter:['src','srcset','href']});
  }
  if(document.body)start();else document.addEventListener('DOMContentLoaded',start,{once:true});

  window.frHooks={party,list,find,all,health,applies:name=>byName.has(name)&&applies(byName.get(name)),
    observe(run){subscribers.add(run);return ()=>subscribers.delete(run)}};
})();
