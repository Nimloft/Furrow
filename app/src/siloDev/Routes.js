// Play a title on another address of the same Silo server, and keep it playing when
// the stream runs dry: the host tries each address in turn, then a lower quality.
// Every change loads the page again before Silo asks to start, so no session is moved.
// Each address keeps its own sign-in. Only the route, position and history state travel.
(()=>{
  if(window!==top||!/^https?:$/.test(location.protocol))return;
  const request=window.fetch.bind(window),key='furrow.route.v1',mark='#furrow-route=',stash='furrow.quality.v1';
  let chosen=false,started=false,refuse=null;
  const watching=()=>/\/watch\/[^/]+\/?$/.test(location.pathname);
  // What Furrow asked for, and what Silo is sending. Both belong to one title.
  let path=location.pathname,quality=null,plan=null,auto=true,resumeAt=0,resumed=null,cancel=null;
  const apart=()=>!!(window.frHooks?.party?.()||sessionStorage.getItem('furrow.tuned.v1')||window.frMoments?.busy?.());
  function resumeFrom(at){
    if(!(at>5))return;
    // Silo may have saved a slightly earlier position. A current server takes it with the
    // start request. An older one gets a seek, which needs a clock that starts at zero.
    resumeAt=at;
    const resume=e=>{
      const v=e.target;
      if(!(v instanceof HTMLVideoElement)||!(v.duration>at))return;
      cancel();
      if(Math.abs(v.currentTime-at)>4)v.currentTime=at;
    };
    cancel=()=>document.removeEventListener('playing',resume,true);
    document.addEventListener('playing',resume,true);
    setTimeout(cancel,60000);
  }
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
    resumeFrom(at);
  }
  try{
    const value=JSON.parse(sessionStorage.getItem(stash));sessionStorage.removeItem(stash);
    if(value&&value.path===path&&Date.now()<value.until&&watching()){
      chosen=true;quality=value.label;resumeFrom(value.at);
    }
  }catch{}
  function offer(value){
    try{if(value)sessionStorage.setItem(key,JSON.stringify(value));else sessionStorage.removeItem(key)}catch{}
  }
  function take(){
    try{const value=JSON.parse(sessionStorage.getItem(key));sessionStorage.removeItem(key);return value}catch{return null}
  }
  function target(init){
    const o=take();
    if(!o||!(Date.now()<o.until)||apart())return null;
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
  // Another title starts with Silo's own quality again.
  function sameTitle(){
    if(location.pathname===path)return;
    path=location.pathname;quality=plan=null;auto=true;resumeAt=0;resumed=position=null;cancel?.();
    settled=stalled=false;dry=[];since=0;
  }
  const automatic=value=>/^(?:auto|original|source|max)?$/i.test(value||'');
  // Silo's own player lowers Auto when it buffers. Addresses come first, so it waits.
  const lowering=b=>b.operation==='quality_change'&&automatic(b.quality_preference)&&b.bandwidth_estimate_kbps>0&&
    (b.bandwidth_estimate_source==='observed_rebuffer'||dry.length>=4);
  function withQuality(b){
    // A quality chosen in Silo is never changed.
    if(!quality||!auto)return false;
    b.quality_preference=quality;
    delete b.bandwidth_estimate_kbps;delete b.bandwidth_estimate_source;
    return true;
  }
  function parse(init){try{const b=JSON.parse(init.body);return b&&typeof b==='object'?b:null}catch{return null}}
  function begin(init){
    const b=parse(init);
    if(!b||b.watch_party_preparation||window.frHooks?.party?.())return init;
    auto=automatic(b.quality_preference);
    let changed=withQuality(b);
    // Silo repeats a lost start with the same body, so change every copy alike.
    if(resumeAt&&b.protocol_version===3&&(resumed===null||resumed===b.playback_attempt_id)){
      resumed=b.playback_attempt_id;b.start_position=resumeAt;cancel?.();changed=true;
    }
    return changed?{...init,body:JSON.stringify(b)}:init;
  }
  let release=null;
  async function replan(input,init){
    const b=parse(init);
    if(!b||window.frHooks?.party?.())return request(input,init);
    if(lowering(b)){
      // Hold it only while the host is listening. It answers within a few seconds.
      if(!settled&&Date.now()-asked<8000&&!apart()){
        stalled=true;
        if(b.position_seconds>0)position={at:b.position_seconds,seen:Date.now()};
        await new Promise(resolve=>{release=resolve;setTimeout(resolve,15000)});
        release=null;
      }
      // Nothing else is left. Silo can go below what Furrow asked for.
      quality=null;
    }else if(b.operation==='quality_change'){auto=automatic(b.quality_preference);quality=null}
    else if(withQuality(b))init={...init,body:JSON.stringify(b)};
    const response=await request(input,init);
    learn(response);
    return response;
  }
  function learn(response){
    if(!response.ok)return;
    const at=path;
    response.clone().json().then(data=>{
      const p=data?.playback_plan;
      if(!p||at!==path)return;
      const recipe=p.effective_recipe||{},source=p.source||{};
      const wide=recipe.width||source.width||0,high=recipe.height||source.height||0;
      plan={kbps:recipe.bitrate_kbps||source.bitrate_kbps||0,above:wide>2560||high>1440,
        offset:Number(p.timeline?.timeline_offset_seconds)||0,
        menu:Array.isArray(p.available_qualities)?p.available_qualities.filter(q=>typeof q?.label==='string'):[]};
    }).catch(()=>{});
  }
  // 1080p first, then a transcode to a lower bitrate at 1080p. Silo names both.
  function lowerQuality(){
    if(!plan||!auto||apart())return null;
    const menu=plan.menu.filter(q=>q.label.startsWith('1080p'));
    if(!menu.length)return null;
    if(!quality&&plan.above)return {label:'1080p',name:'1080p'};
    const now=menu.find(q=>q.label===quality)?.bitrate_kbps||Infinity;
    const next=menu.filter(q=>/^1080p-(?:medium|low)$/.test(q.label)&&q.bitrate_kbps>0&&q.bitrate_kbps<now&&
      (!plan.kbps||q.bitrate_kbps<=plan.kbps*.75)).sort((a,b)=>b.bitrate_kbps-a.bitrate_kbps)[0];
    return next?{label:next.label,name:next.display_name||next.label}:null;
  }
  // Title time. The video's own clock can start in the middle of the title.
  let position=null;
  function here(){
    if(position&&Date.now()-position.seen<30000)return position.at;
    const v=document.querySelector('video');
    return v?.currentTime>0?v.currentTime+(plan?.offset||0):0;
  }
  function lower(){
    const next=watching()&&lowerQuality();
    if(!next)return '';
    try{sessionStorage.setItem(stash,JSON.stringify({path:location.pathname,label:next.label,at:here(),until:Date.now()+60000}))}catch{return ''}
    document.querySelector('video')?.pause();
    setTimeout(()=>location.reload(),0);
    return next.name;
  }
  window.fetch=async function(input,init){
    const url=new URL(input instanceof Request?input.url:input,location.href);
    const post=url.origin===location.origin&&(init?.method||input.method||'GET').toUpperCase()==='POST';
    const start=post&&/\/api\/v2\/playback\/start$/.test(url.pathname);
    if(!start)return post&&/\/api\/v2\/playback\/[^/]+\/replan$/.test(url.pathname)?(sameTitle(),replan(input,init)):request(input,init);
    sameTitle();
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
    const response=await request(input,begin(init));
    if(response.ok)started=true;
    learn(response);
    return response;
  };
  // Notice a stream that keeps running dry. Seeking and the first seconds do not count.
  let dry=[],since=0,quietUntil=0,stalled=false,settled=false,asked=0;
  document.addEventListener('seeking',()=>{quietUntil=Date.now()+8000;since=0},true);
  function observeStall(now=Date.now()){
    sameTitle();
    const v=document.querySelector('video');
    // Without a network every address looks slow.
    if(!navigator.onLine||!started||!watching()||!v||v.paused||v.ended||v.seeking||v.error||!(v.currentTime>0)||now<quietUntil||v.readyState>=3){
      since=0;return;
    }
    since||=now;
    dry=dry.filter(t=>now-t<180000);dry.push(now);
    // One sample is half a second.
    if(!settled&&(now-since>=8000||dry.length>=30))stalled=true;
  }
  setInterval(observeStall,500);
  // Called by the host when the stream has run dry and another address answers.
  function move(o){
    const next=watching()&&!apart()&&address(o,here());
    if(!next)return false;
    document.querySelector('video')?.pause();location.replace(next);return true;
  }
  // The host has nothing left to try for this title. An outage can end, so it may ask again.
  function pass(done){settled=!!done;release?.()}
  document.addEventListener('DOMContentLoaded',()=>window.frHooks?.observe(()=>{if(!watching()){chosen=started=stalled=false;dry=[];sameTitle()}}),{once:true});
  window.frRoutes={offer,refuse:()=>refuse?.(),started:()=>started,move,lower,pass,stalled(){asked=Date.now();const value=stalled;if(value){stalled=false;dry=[];since=0}return value}};
})();
