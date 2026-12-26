// Open a title on the fastest address of the same Silo server. The choice is made
// once, before Silo asks to start playback, so no session is ever moved midway.
// Each address keeps its own sign-in. Only the route and history state travel.
(()=>{
  if(window!==top||!/^https?:$/.test(location.protocol))return;
  const request=window.fetch.bind(window),key='furrow.route.v1',mark='#furrow-route=';
  let chosen=false,started=false,refuse=null;
  const watching=()=>/\/watch\/[^/]+\/?$/.test(location.pathname);
  if(location.hash.startsWith(mark)&&watching()){
    // The fragment never reaches the server. Remove it before Silo reads the route.
    let state=null,at=0;
    try{
      const value=JSON.parse(decodeURIComponent(location.hash.slice(mark.length)));
      if(value?.state&&typeof value.state==='object')state=value.state;
      if(Number.isFinite(value?.at))at=value.at;
    }catch{}
    history.replaceState(state,'',location.pathname+location.search);
    chosen=true; // This is the chosen address. Later episodes stay here too.
    if(at>5){
      // Moved in the middle of a title. Silo may have saved a slightly earlier position.
      const resume=e=>{
        const v=e.target;
        if(!(v instanceof HTMLVideoElement)||!(v.duration>at))return;
        document.removeEventListener('playing',resume,true);
        if(Math.abs(v.currentTime-at)>4)v.currentTime=at;
      };
      document.addEventListener('playing',resume,true);
      setTimeout(()=>document.removeEventListener('playing',resume,true),60000);
    }
  }
  function offer(value){
    try{if(value)sessionStorage.setItem(key,JSON.stringify(value));else sessionStorage.removeItem(key)}catch{}
  }
  function take(){
    try{const value=JSON.parse(sessionStorage.getItem(key));sessionStorage.removeItem(key);return value}catch{return null}
  }
  function target(init){
    const o=take();
    if(!o||!(Date.now()<o.until)||window.frHooks?.party?.()||sessionStorage.getItem('furrow.tuned.v1')||window.frMoments?.busy?.())return null;
    const scope=window.frOffline?.scope();
    if(!scope||JSON.parse(scope)[2]!==o.profile)return null;
    if(typeof init?.body!=='string')return null;
    const body=JSON.parse(init.body);
    if(body.watch_party_preparation||body.operation==='failure_recovery')return null;
    return address(o,0);
  }
  function address(o,at){
    if(!location.pathname.startsWith(o.home))return null;
    const root=new URL(o.root);
    if(!/^https?:$/.test(root.protocol)||root.origin===location.origin)return null;
    const state=encodeURIComponent(JSON.stringify({state:history.state,at}));
    // Losing a chosen version or start point would be worse than a slower route.
    if(state.length>12000)return null;
    return root.origin+root.pathname.replace(/\/?$/,'/')+location.pathname.slice(o.home.length).replace(/^\//,'')+location.search+mark+state;
  }
  window.fetch=async function(input,init){
    const url=new URL(input instanceof Request?input.url:input,location.href);
    const start=url.origin===location.origin&&/\/api\/v2\/playback\/start$/.test(url.pathname)&&
      (init?.method||input.method||'GET').toUpperCase()==='POST';
    if(!start)return request(input,init);
    if(!chosen&&watching()){
      chosen=true;
      let next=null;
      try{next=target(init)}catch{/* Play here. */}
      if(next){
        // Hold Silo's request while the page changes. If that takes too long, play here.
        const moved=await new Promise(resolve=>{
          refuse=()=>resolve(false);setTimeout(()=>resolve(true),8000);
          location.replace(next);
        });
        refuse=null;
        if(moved)window.stop();
      }
    }
    const response=await request(input,init);
    if(response.ok)started=true;
    return response;
  };
  // Notice a stream that keeps running dry. Seeking and the first seconds do not count.
  let dry=[],since=0,quietUntil=0,stalled=false;
  document.addEventListener('seeking',()=>{quietUntil=Date.now()+8000;since=0},true);
  function observeStall(now=Date.now()){
    const v=document.querySelector('video');
    if(!started||!watching()||!v||v.paused||v.ended||v.seeking||v.error||!(v.currentTime>0)||now<quietUntil||v.readyState>=3){
      since=0;return;
    }
    since||=now;
    dry=dry.filter(t=>now-t<180000);dry.push(now);
    // One sample is half a second.
    if(now-since>=8000||dry.length>=30)stalled=true;
  }
  setInterval(observeStall,500);
  // Called by the host after someone chooses another address during playback.
  function move(o){
    const v=document.querySelector('video'),next=watching()&&address(o,v?.currentTime>0?v.currentTime:0);
    if(!next)return false;
    v?.pause();location.replace(next);return true;
  }
  document.addEventListener('DOMContentLoaded',()=>window.frHooks?.observe(()=>{if(!watching()){chosen=started=stalled=false;dry=[]}}),{once:true});
  window.frRoutes={offer,refuse:()=>refuse?.(),started:()=>started,move,stalled(){const value=stalled;if(value){stalled=false;dry=[];since=0}return value}};
})();
