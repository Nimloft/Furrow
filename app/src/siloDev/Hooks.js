// Furrow's contract with the Silo web client. Every Silo selector or English
// label a Furrow feature relies on is listed in hooks.json, which the host
// prepends as window.frHookList. Features look hooks up here, and F2 →
// Integration health reports which ones the current server still provides.
// scripts/check-silo-hooks.ps1 checks the same list against a server's bundle.
(()=>{
  if(window!==top || window.frHooks)return;
  const list=Array.isArray(window.frHookList)?window.frHookList:[];
  const byName=new Map(list.map(h=>[h.name,h]));
  const key='furrow.hooks.v1';
  let seen;
  try{seen=JSON.parse(localStorage.getItem(key))||{}}catch{seen={}}
  const applies=h=>{
    const re=new RegExp(h.route||'^/'),path=location.pathname;
    return re.test(path)||re.test(path.replace(/^\/[^/]+(?=\/)/,''));
  };
  function all(name,root=document){
    const h=byName.get(name);
    if(!h)return [];
    if(h.text){
      const re=new RegExp(h.text,'i');
      return [...root.querySelectorAll(h.within||'*')].filter(e=>re.test((e.getAttribute('aria-label')||e.innerText||e.textContent||'').trim()));
    }
    try{return [...root.querySelectorAll(h.selector)]}catch{return []}
  }
  const find=(name,root)=>all(name,root)[0]||null;
  let dirty=false;
  function record(){
    const now=Date.now();
    for(const h of list){
      if(applies(h) && find(h.name)){
        if(!seen[h.name]||now-seen[h.name]>60000){seen[h.name]=now;dirty=true}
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
    clearTimeout(recordTimer);recordTimer=setTimeout(record,1500);
  }
  function start(){
    new MutationObserver(changes=>{
      pending.push(...changes);
      // requestAnimationFrame pauses while the window is hidden or minimised.
      if(!frame)frame=document.hidden?setTimeout(flush,250):requestAnimationFrame(flush);
    }).observe(document.body,{childList:true,subtree:true});
  }
  if(document.body)start();else document.addEventListener('DOMContentLoaded',start,{once:true});

  window.frHooks={list,find,all,health,applies:name=>byName.has(name)&&applies(byName.get(name)),
    observe(run){subscribers.add(run);return ()=>subscribers.delete(run)}};
})();
