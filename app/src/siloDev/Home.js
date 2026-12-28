(() => {
  if (window !== top || window.furrowHomeLoaded) return;
  window.furrowHomeLoaded = true;
  const metadata = window.furrowCatalogue ||= new Map();
  const el = (tag,cls,text) => {
    const n=document.createElement(tag); n.className=cls;
    if (text!=null) n.textContent=text;
    return n;
  };
  const button=(title,run,cls='')=>{
    const b=el('button',cls,title); b.type='button'; b.onclick=run; return ['Close','Done','Reset layout','Trailers','Exit cinema','Pick for me'].includes(title)?commandIcon(b):b;
  };
  let editor,pageBar,drawer,timer,library=[],movies=[],blockedIds=new Set();
  const rowName=row=>row.querySelector('h2')?.textContent.trim()||'Library';
  // Only the large Home preview needs original artwork. Silo owns card sizing.
  // Keep access tokens, server-side crops and unknown image providers intact.
  function originalArt(src){
    if(!src || !/^https?:/i.test(src))return src;
    let u;
    try{u=new URL(src)}catch{return src}
    if(u.username||u.password||[...u.searchParams.keys()].some(k=>!/^(w|h|width|height|q|quality|v)$/i.test(k)))return src;
    if(u.hostname==='image.tmdb.org')u.pathname=u.pathname.replace(/^\/t\/p\/[wh]\d+\//,'/t/p/original/');
    else if(u.origin===location.origin&&/\/api\/v\d+\/(images|artwork)\//.test(u.pathname)){
      for(const key of [...u.searchParams.keys()])if(key!=='v')u.searchParams.delete(key);
    }
    return u.href;
  }
  function loadPoster(img,c){
    const m=c.info,source=c.img.currentSrc||c.img.src;
    const path=m.series_poster_url||m.poster_url;
    let best=source;
    if(path)try{
      const u=new URL(path,location.origin);
      if(!u.username&&!u.password&&(u.protocol==='https:'||u.origin===location.origin))best=u.href;
    }catch{}
    // Keep the poster crop and fall back to the card without requesting originals.
    const candidates=[...new Set([best,source])].filter(Boolean);
    const next=()=>{
      if(candidates.length){img.src=candidates.shift();return}
      img.onerror=null;img.style.visibility='hidden';
    };
    img.onerror=next;img.decoding='async';next();
  }
  const remaining=m=>Math.max(0,Math.ceil((m.duration_seconds||m.user_data?.duration_seconds||m.runtime*60||0)-
    (m.position_seconds||m.user_state?.position_seconds||m.user_data?.position_seconds||0)));
  const episode=m=>m.episode_number!=null||m.type==='episode';
  const watched=m=>!!(m.user_state?.played||m.user_data?.played);
  const nameOf=m=>episode(m)?[m.series_title,'S'+m.season_number+' E'+m.episode_number].filter(Boolean).join(' · '):m.title;
  const clock=t=>new Date(t).toLocaleTimeString([],{hour:'2-digit',minute:'2-digit',hour12:false});
  function panel(title){
    editor.refreshMovies=null;
    const heading=el('div','fr-line');
    heading.append(el('strong','',title),button('Close',()=>editor.close()));
    editor.replaceChildren(heading);
    if(!editor.open)editor.showModal();
    editor.scrollTop=0;
  }
  function playable(){
    const items=new Map();
    for(const c of [...library,...wider()]){
      const m=c.info;
      if((m.type==='movie'||episode(m))&&/^[\w:.-]+$/.test(c.id)&&c.id!=='.'&&c.id!=='..')
        items.set(c.id,c);
    }
    return [...items.values()];
  }
  // Films from the whole library join the visible Home rows while Plan is open.
  // Home stays the fallback when the server or profile cannot browse.
  let shelf={scope:'',state:'',at:0,films:[]};
  function browse(){
    const scope=window.frOffline?.scope();
    if(!scope||!window.frOffline.library)return;
    if(shelf.scope===scope&&(shelf.state==='loading'||Date.now()-shelf.at<(shelf.state==='ready'?1800000:60000)))return;
    const mine=shelf={scope,state:'loading',at:Date.now(),films:shelf.scope===scope?shelf.films:[]};
    window.frOffline.library().then(items=>{
      if(shelf!==mine||window.frOffline.scope()!==scope)return;
      mine.films=items.map(info=>{
        const route='/item/'+encodeURIComponent(info.content_id).replaceAll('%3A',':');
        return {id:info.content_id,ids:[info.content_id],info,wide:true,img:{src:'',alt:info.title||''},
          link:{href:route,isConnected:false,click:()=>location.assign(route)}};
      });
      mine.state='ready';
    }).catch(()=>{if(shelf===mine)mine.state='failed'}).finally(()=>{
      if(shelf!==mine)return;
      mine.at=Date.now();
      if(editor?.open)editor.refreshMovies?.();
    });
  }
  window.addEventListener('furrow-profile-leaving',()=>{shelf={scope:'',state:'',at:0,films:[]}});
  function wider(){
    if(!shelf.films.length||shelf.scope!==window.frOffline?.scope())return [];
    const home=new Set(library.flatMap(c=>c.ids));
    return shelf.films.filter(c=>{
      const m=c.info,state=m.user_state;
      c.fresh=!state?.played&&!state?.not_interested&&!(m.position_seconds>0)&&!blockedIds.has(c.id);
      return !home.has(c.id);
    });
  }
  const origin=()=>shelf.films.length?'your library':'your home rows';
  const pending=()=>shelf.state==='loading'&&!shelf.films.length?' Loading your library…':'';
  function finishBy(){
    panel('Finish by');
    const time=el('input','fr-deadline'),results=el('div',''),label=el('label','fr-label','Finish by local time');
    time.type='time';time.value=clock(Date.now()+90*60000);time.ariaLabel='Finish by local time';
    const presets=el('div','fr-line');
    for(const mins of [30,60,90,120])presets.append(button('+'+mins+'m',()=>{time.value=clock(Date.now()+mins*60000);render()}));
    editor.append(label,time,presets,results);
    const following=new Map();
    function render(){
      results.replaceChildren();
      if(!time.value)return;
      const now=Date.now(),end=new Date(now),[h,m]=time.value.split(':').map(Number);
      end.setHours(h,m,0,0);
      const tomorrow=end.getTime()<=now;
      if(tomorrow)end.setDate(end.getDate()+1);
      const budget=Math.floor((end-now)/1000);
      const choices=[],series=new Map();
      for(const c of playable()){
        const info=c.info,seconds=remaining(info);
        if(watched(info)||!seconds||seconds>budget)continue;
        choices.push({list:[c],seconds,wide:!!c.wide});
        if(episode(info)&&info.series_id){
          if(!series.has(info.series_id))series.set(info.series_id,[]);
          series.get(info.series_id).push(c);
        }
      }
      for(const [seriesId,group] of series){
        const first=group[0].info;
        for(const row of following.get(seriesId)||[]){
          if(watched(row)||!remaining(row)||row.episode_number<=first.episode_number||group.some(c=>c.info.episode_number===row.episode_number))continue;
          group.push({info:{...row,series_id:seriesId,series_title:first.series_title}});
        }
        group.sort((a,b)=>a.info.season_number-b.info.season_number||a.info.episode_number-b.info.episode_number);
        for(let i=0;i<group.length;i++){
          if(!group[i].link)continue;
          let seconds=remaining(group[i].info);
          for(let j=i+1;j<group.length;j++){
            const a=group[j-1].info,b=group[j].info;
            seconds+=remaining(b);
            if(seconds>budget||a.season_number!==b.season_number||a.episode_number+1!==b.episode_number)break;
            choices.push({list:group.slice(i,j+1),seconds,wide:false});
          }
        }
      }
      results.append(el('p','fr-count',Math.floor(budget/60)+' min available'+(tomorrow?' · tomorrow':'')+' · estimates from '+origin()+', including saved progress.'+pending()));
      if(!choices.length)results.append(el('p','','No unfinished titles fit. Try a later time.'));
      for(const {list,seconds} of choices.sort((a,b)=>a.wide-b.wide||b.seconds-a.seconds).slice(0,60)){
        const first=list[0],multi=list.length>1;
        const b=button(multi?first.info.series_title+' · S'+first.info.season_number+' E'+first.info.episode_number+'–'+list.at(-1).info.episode_number:nameOf(first.info),
          ()=>{editor.close();(first.play||first.link).click()},'fr-programme');
        b.append(el('small','',Math.ceil(seconds/60)+' min · ends '+clock(now+seconds*1000)+(multi?' · Start first episode':'')));
        results.append(b);
      }
    }
    time.oninput=render;editor.refreshMovies=render;render();
    const seen=new Set();
    for(const {info:m} of library){
      if(!window.frOffline?.following||!episode(m)||!m.series_id||watched(m)||seen.has(m.series_id))continue;
      seen.add(m.series_id);
      window.frOffline.following(m.series_id,m.season_number).then(items=>{
        if(!time.isConnected||!editor.open)return;
        following.set(m.series_id,items);render();
      }).catch(()=>{}); // Home results still work when season details are unavailable.
    }
  }

  // A fixed origin makes a channel advance even while nobody is watching.
  const stationKey='furrow.tuned.v1';
  function lineup(){
    const groups=new Map();
    function add(name,c){
      if(!groups.has(name))groups.set(name,[]);
      groups.get(name).push({id:c.id,seconds:Math.max(1,Math.round(c.info.duration_seconds||c.info.runtime*60)),title:nameOf(c.info)});
    }
    for(const c of playable().sort((a,b)=>a.id.localeCompare(b.id))){
      if(!(c.info.duration_seconds>=1||c.info.runtime>0))continue;
      add('All titles',c);
      add(episode(c.info)?'Series':'Movies',c);
      for(const genre of new Set(c.info.genres||[]))add(genre,c);
    }
    return [...groups].map(([name,items])=>({name,items}));
  }
  function scheduleAt(items,now=Date.now()){
    const cycle=items.reduce((sum,x)=>sum+x.seconds,0);
    let offset=Math.floor(now/1000)%cycle;
    for(let i=0;i<items.length;i++){
      if(offset<items[i].seconds)return {i,offset};
      offset-=items[i].seconds;
    }
  }
  function tune(stations,index,replace=false){
    const channel=stations[index],slot=scheduleAt(channel.items);
    if(!slot)return;
    const current=channel.items[slot.i];
    const data={stations:stations.map(s=>s.items.map(({id,seconds})=>({id,seconds}))),index,id:current.id,
      scope:window.frOffline?.scope()||'',at:Date.now(),offset:slot.offset};
    sessionStorage.setItem(stationKey,JSON.stringify(data));
    const route='/watch/'+encodeURIComponent(current.id).replaceAll('%3A',':');
    if(replace)location.replace(route);else location.assign(route);
  }
  function channels(){
    panel('Furrow Channels');
    const guide=el('div','fr-guide');
    const source=el('p','fr-count');
    editor.append(source,guide);
    function render(){
      source.textContent='Live from '+origin()+' · Join in progress. Page Up / Down changes channels. Playback updates Silo history.'+pending();
      const focused=[...guide.children].indexOf(document.activeElement);
      const stations=lineup();guide.replaceChildren();
      if(!stations.length)guide.append(el('p','','No playable titles with a known runtime in your library or home rows.'));
      stations.forEach(({name,items},index)=>{
        const {i,offset}=scheduleAt(items),current=items[i],next=items[(i+1)%items.length];
        const b=button(String(index+1).padStart(2,'0')+'   '+name,()=>tune(stations,index),'fr-programme');
        const bar=el('progress','');bar.max=current.seconds;bar.value=offset;
        b.append(el('small','','Now · '+current.title),bar,el('small','',clock(Date.now()+(current.seconds-offset)*1000)+' · '+next.title));
        guide.append(b);
      });
      if(focused>=0)guide.children[focused]?.focus({preventScroll:true});
    }
    editor.refreshMovies=render;render();
    const timer=setInterval(()=>{
      if(!guide.isConnected||!editor.open){clearInterval(timer);return}
      render();
    },15000);
  }
  function tuned(){
    if(window.frHooks?.party())return;
    try{
      const state=JSON.parse(sessionStorage.getItem(stationKey));
      if(!state)return;
      const scope=window.frOffline?.scope();
      if(location.pathname.startsWith('/watch/')&&decodeURIComponent(location.pathname.slice(7))===state.id&&
         (!scope||scope===state.scope)&&Date.now()-state.at<86400000)return state;
      sessionStorage.removeItem(stationKey);
    }catch{}
  }
  function changeChannel(delta){
    const state=tuned();if(!state||!state.stations?.length)return false;
    const stations=state.stations.map(items=>({items}));
    tune(stations,(state.index+delta+stations.length)%stations.length,true);
    return true;
  }
  window.frSurf=changeChannel;
  document.addEventListener('keydown',e=>{
    if(['PageUp','PageDown'].includes(e.key)&&changeChannel(e.key==='PageUp'?1:-1))e.preventDefault();
  },true);
  let joined=false;
  window.frChannelPosition=()=>{
    const state=tuned();
    return state?Math.max(0,state.offset+(Date.now()-state.at)/1000):null;
  };
  // Release the tune when Silo returns to browsing via in-page navigation.
  window.addEventListener('pageshow',()=>{if(!location.pathname.startsWith('/watch/'))tuned()});
  function join(e){
    if(joined||!(e.target instanceof HTMLVideoElement))return;
    const target=window.frChannelPosition(),v=e.target;
    if(target===null||!Number.isFinite(v.duration)||v.duration<=0||v!==document.querySelector('video'))return;
    v.currentTime=Math.min(Math.max(0,v.duration-1),target);
    joined=true;
  }
  document.addEventListener('loadedmetadata',join,true);
  document.addEventListener('playing',join,true);
  document.addEventListener('ended',e=>{
    if(!(e.target instanceof HTMLVideoElement)||e.target!==document.querySelector('video'))return;
    const state=tuned();if(!state)return;
    const items=state.stations[state.index],slot=scheduleAt(items);
    // Rounded catalogue runtimes can be longer than the actual media.
    if(items[slot.i].id===state.id){
      const next=items[(slot.i+1)%items.length];
      state.id=next.id;state.at=Date.now();state.offset=0;
      sessionStorage.setItem(stationKey,JSON.stringify(state));
      location.replace('/watch/'+encodeURIComponent(next.id).replaceAll('%3A',':'));
    }else changeChannel(0);
  },true);
  window.addEventListener('popstate',tuned);
  function plan(){
    panel('Plan tonight');browse();
    const hub=el('div','fr-plan');
    for(const [cls,title,text,run] of [
      ['fr-plan-pick','Tonight’s pick','Find a film by mood, genre and running time.',tonight],
      ['fr-plan-finish','Finish by','See what fits before a time you choose.',finishBy],
      ['fr-plan-channels','Channels','Join a live-style schedule built from your library.',channels]
    ]){
      const b=button('',run,'fr-plan-option '+cls);
      b.append(el('strong','',title),el('small','',text));
      hub.append(withIcon(b,cls==='fr-plan-pick'?'shuffle':cls==='fr-plan-finish'?'clock':'episodes'));
    }
    for(const [name,title,icon] of [['My Moments','Saved moments','bookmark'],['Previously On','Episode recap','refresh']]){
      const b=button(title,()=>{editor.close();window.frMoments.open(name)});
      hub.append(withIcon(b,icon));
    }
    editor.append(hub);
    hub.querySelector('button').focus({preventScroll:true});
  }
  function tonight(){
    editor.replaceChildren();browse();
    const films=()=>[...movies,...wider()];
    const mood=el('select',''),limit=el('select',''),genre=el('select',''),unwatched=el('input','');
    unwatched.type='checkbox';unwatched.checked=true;
    const moods={'Any mood':[], 'Light-hearted':['Comedy','Family','Romance'], 'On edge':['Thriller','Horror','Crime'], 'Adventure':['Adventure','Action','Science Fiction','Fantasy']};
    for(const k of Object.keys(moods))mood.add(new Option(k,k));
    for(const t of [0,30,60,90,120,150])limit.add(new Option(t?t+' min or less':'Any duration',t));
    genre.add(new Option('Any genre',''));
    const results=el('div','fr-results'),msg=el('div','fr-count');
    msg.setAttribute('aria-live','polite');
    const label=el('label','','Unwatched only');label.prepend(unwatched);
    const controls=el('div','fr-line fr-filters');
    mood.ariaLabel='Mood';genre.ariaLabel='Genre';limit.ariaLabel='Duration';
    const open=c=>{
      editor.close();
      if(c.link.isConnected)c.link.click();
      else location.assign(c.link.href);
    };
    const pick=button('Pick for me',()=>{
      const list=matches();
      if(list.length)open(list[Math.floor(Math.random()*list.length)]);
      else render();
    },'fr-gold');
    function matches(){
      return films().filter(c=>{
        const m=c.info,g=m.genres||[],wish=moods[mood.value];
        return (!Number(limit.value)||(m.runtime>0&&m.runtime<=Number(limit.value))) &&
          (!genre.value||g.includes(genre.value))&&(!wish.length||wish.some(x=>g.includes(x)))&&
          (!unwatched.checked||c.fresh);
      });
    }
    function render(){
      const known=new Set([...genre.options].map(o=>o.value)),chosen=genre.value;
      const names=[...new Set(films().flatMap(c=>c.info?.genres||[]))].sort();
      if(names.some(g=>!known.has(g))){
        genre.replaceChildren(new Option('Any genre',''),...names.map(g=>new Option(g,g)));
        genre.value=names.includes(chosen)?chosen:'';
      }
      const list=matches();
      pick.disabled=!list.length;
      msg.textContent=list.length?list.length+(list.length===1?' movie':' movies')+' from '+origin()+'.'+pending():pending().trim()||'No matching movies. Try a wider filter.';
      results.replaceChildren();
      for(const c of list.slice(0,120)){
        const m=c.info,b=button('',()=>open(c),'fr-result'),art=el('img','');
        art.alt='';art.loading='lazy';loadPoster(art,c);
        const details=el('span','');
        details.append(el('strong','',m.title||c.img.alt),el('small','',[m.year,m.runtime?m.runtime+' min':'',(m.genres||[])[0]].filter(Boolean).join(' · ')));
        b.append(art,details);results.append(b);
      }
      if(list.length>120)results.append(el('p','fr-count','Showing 120. Choose a genre or mood to narrow the list, or use Pick for me.'));
    }
    controls.append(mood,genre,limit,label,pick);
    controls.onchange=render;
    const heading=el('div','fr-line');
    heading.append(el('strong','','Tonight’s pick'),button('Close',()=>editor.close()));
    editor.append(heading,controls,msg,results);
    editor.refreshMovies=render;
    render();
    if(!editor.open)editor.showModal();
    editor.scrollTop=0;
  }
  // Reuse link references across metadata batches. The observer invalidates
  // only the shelf whose cards or destinations have changed.
  const rowLinks=new WeakMap();
  function linksFor(row){
    let links=rowLinks.get(row);
    if(!links){
      links=Array.from(row.querySelectorAll('a[href^="/item/"]'),link=>{
        const img=link.querySelector('img');
        const play=link.closest('.media-card-longpress')?.querySelector('a[href^="/watch/"]');
        const item=decodeURIComponent(link.pathname.split('/').pop());
        return {link,img,play,item,playId:play?decodeURIComponent(play.pathname.split('/').pop()):null};
      });
      rowLinks.set(row,links);
    }
    return links;
  }
  function refresh(){
    const sections=document.querySelectorAll('main section.section-row');
    // Check the whole row, even when hidden. A series may also appear
    // under its own ID in Watchlist and an episode ID in Continue Watching.
    const found=new Map(),blocked=new Set();
    for(const row of sections){
      const continuing=/^continue watching\b/i.test(rowName(row));
      for(const {link,img,play,item,playId} of linksFor(row)){
        const id=playId||metadata.get(item)?.play_content_id||item;
        const info=metadata.get(id)||metadata.get(item);
        const ids=[item,id,info?.series_id,info?.content_id,info?.play_content_id].filter(Boolean);
        if(continuing||info?.position_seconds>0||info?.user_state?.played||info?.user_state?.watched_count>0)
          for(const key of ids)blocked.add(key);
        if(!info||!img||!(img.currentSrc||img.src))continue;
        if(!found.has(item)||continuing)found.set(item,{id,link,play,img,info,ids,continuing});
      }
    }
    const all=[...found.values()];
    blockedIds=blocked;
    library=all;
    for(const c of all)c.fresh=c.info.user_state?.played===false && !c.info.user_state.not_interested &&
      !c.ids.some(id=>blocked.has(id));
    movies=all.filter(c=>c.info.type?.toLowerCase()==='movie');
    if(editor?.open)editor.refreshMovies?.();
  }
  function addSpeedTest(){
    if(!drawer||!window.frCompareSpeeds||drawer.querySelector('.fr-compare'))return;
    const source=drawer.querySelector('a[href*="/search"],a[href*="source=query"],button[aria-label*="Search" i]')||
      drawer.querySelector('nav a[href]:not(.sidebar-logo),[data-sidebar=menu-button]:not(.sidebar-logo)');
    if(!source)return;
    const entry=button('',()=>window.frCompareSpeeds());
    entry.title=entry.ariaLabel='Compare speeds';
    entry.className=source?.className||'';
    entry.classList.add('fr-compare');
    for(const key of ['slot','sidebar','size','variant'])if(source?.dataset[key])entry.dataset[key]=source.dataset[key];
    entry.dataset.active='false';
    entry.append(el('span',source.querySelector('.sidebar-fade')?'sidebar-fade':'','Compare speeds'));
    withIcon(entry,'speed');
    const item=source?.closest('li,[data-sidebar=menu-item]');
    if(item){
      const li=el(item.localName,item.className);
      li.dataset.frEntry='';
      if(item.dataset.sidebar)li.dataset.sidebar=item.dataset.sidebar;
      li.append(entry);item.after(li);
    }else source.after(entry);
  }
  const glyph={
    grid:'M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z',
    episodes:'M3 5h18v14H3zM10 9l5 3-5 3z',
    people:'M14 8a4 4 0 1 1-8 0 4 4 0 1 1 8 0ZM3 20v-2q0-4 7-4t7 4v2M17 5q5 3 0 6m2 4q3 1 3 5',
    speed:'M3 18a10 10 0 1 1 18 0M12 14l5-6M5 12h1M12 5v1M18 12h1',
    route:'M6 8a3 3 0 1 1 0-6 3 3 0 0 1 0 6ZM18 22a3 3 0 1 1 0-6 3 3 0 0 1 0 6ZM6 8v6q0 5 6 5h3M9 5h9v7m-3-3 3 3 3-3',
    activity:'M2 12h5l3-9 4 18 3-9h5',
    check:'M4 12l5 5L20 6',
    close:'M6 6l12 12M6 18 18 6',
    refresh:'M20 11a8 8 0 1 0-2 7M20 4v7h-7',
    plus:'M4 12h16M12 4v16',
    minus:'M4 12h16',
    settings:'M3 7h5m4 0h9M3 17h10m4 0h4M8 4v6h4V4zM13 14v6h4v-6z',
    shuffle:'M3 6h3c5 0 7 12 12 12h3m-3-3 3 3-3 3M3 18h3c5 0 7-12 12-12h3m-3-3 3 3-3 3',
    stop:'M5 5h14v14H5z',
    clock:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0ZM12 6v6l4 2',
    menu:'M3 5h18M3 12h12M3 19h18',
    bookmark:'M6 3h12v18l-6-4-6 4z',
    search:'M17 10a7 7 0 1 1-14 0 7 7 0 1 1 14 0ZM15 15l6 6',
    download:'M12 3v12m-5-5 5 5 5-5M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4',
    play:'M7 4v16l13-8z',details:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0ZM12 11v5m0-9v.5'
  };
  function withIcon(b,key){
    const ns='http://www.w3.org/2000/svg',svg=document.createElementNS(ns,'svg'),path=document.createElementNS(ns,'path');
    svg.classList.add('fr-icon');svg.setAttribute('width','16');svg.setAttribute('height','16');
    svg.setAttribute('viewBox','0 0 24 24');svg.setAttribute('aria-hidden','true');
    path.setAttribute('d',glyph[key]||key);svg.append(path);b.prepend(svg);
    return b;
  }
  window.frWithIcon=withIcon;
  const commandIcons={
    'Close':'close','Done':'check','Reset layout':'refresh','Trailers':'episodes','Exit cinema':'close',
    'Pick for me':'shuffle','Stop automatic playback':'stop','Shuffle':'shuffle','Delete':'minus',
    'Load episodes':'episodes','Save playlist':'check','Toggle season':'check','Create timeline':'plus',
    'Add title':'plus','Remove':'minus','Revisit':'refresh','Save timer':'clock','Configure cinema':'settings',
    'Play':'play','Details':'details','Episodes':'episodes'
  };
  function commandIcon(b){
    if(!b.textContent||b.querySelector('svg'))return b;
    const icon=commandIcons[b.textContent]||(/^(Replay|Continue franchise) ·/.test(b.textContent)?'play':null);
    return typeof icon==='string'?withIcon(b,icon):b;
  }
  window.frCommandIcon=commandIcon;
  // Silage's marquee follows the active Silo card. No copied shelves,
  // playback links. Home rows carry card-sized artwork, so the large version is
  // loaded ahead of time for the cards on screen and is ready when one is selected.
  const scenes=new Map(),HELD=48,LOADERS=3;
  let waiting=[],loading=0,epoch=0,scanTimer;
  function safeUrl(path){
    try{
      const u=new URL(path,location.href);
      return !u.username&&!u.password&&(u.protocol==='https:'||u.origin===location.origin)?u.href:null;
    }catch{return null}
  }
  async function loadArt(path,cls){
    const href=path&&safeUrl(path);
    if(!href)return null;
    for(const src of new Set([originalArt(href),href])){
      const img=el('img',cls);
      let timeout;
      img.alt='';img.decoding='sync';img.draggable=false;img.src=src;
      try{
        await Promise.race([img.decode(),new Promise((_,fail)=>timeout=setTimeout(fail,20000))]);
        return img;
      }catch{img.removeAttribute('src')}finally{clearTimeout(timeout)}
    }
    return null;
  }
  const canLoad=id=>!!window.frOffline?.preview&&/^(movie|series)[-:]/i.test(id);
  async function loadScene(id){
    if(!canLoad(id)||scenes.has(id)&&!(scenes.get(id).retry<Date.now()))return;
    const mine=epoch,scene={extra:null,art:null,logo:null,done:false,slow:false};
    scenes.set(id,scene);loading++;
    try{
      // The Silo session may not be ready when Home first appears.
      for(let attempt=1;!scene.extra&&attempt<=3&&mine===epoch;attempt++){
        try{scene.extra=await frOffline.preview(id,AbortSignal.timeout(10000))}
        catch{if(attempt<3)await new Promise(r=>setTimeout(r,700*attempt))}
      }
      if(mine!==epoch)return;
      if(scene.extra){
        // Text need not wait for the pictures.
        if(shown?.detail===id&&!shown.ep&&!shown.row?.overview){shown=null;showSelection()}
        [scene.art,scene.logo]=await Promise.all([
          loadArt(scene.extra.backdrop_url,'fr-backdrop-art'),loadArt(scene.extra.logo_url,'fr-title-art')]);
        if(mine!==epoch)return;
      }
      scene.done=true;
      if(shown?.detail===id)shown.arrived(scene);
      // Do not keep asking for artwork Silo does not have.
      if(!scene.art)scene.retry=Date.now()+60000;
      for(const old of scenes.keys()){
        if(scenes.size<=HELD)break;
        if(old!==shown?.detail&&scenes.get(old).done)scenes.delete(old);
      }
    }finally{
      if(mine===epoch){loading--;loadNext()}
    }
  }
  function loadNext(){
    while(loading<LOADERS&&waiting.length)loadScene(waiting.shift());
  }
  function clearScenes(){epoch++;loading=0;waiting=[];scenes.clear();clearTimeout(scanTimer);scanTimer=0}
  function linkIds(link){
    let id;
    try{id=decodeURIComponent(link.pathname.split('/').filter(Boolean).pop())}catch{return null}
    const row=metadata.get(id),ep=row?episode(row):/^episode[-:]/i.test(id);
    // Episodes use their show's artwork.
    return {id,row,ep,detail:ep?row?.series_id||'':id};
  }
  // Queue cards on screen first, then those just outside it.
  function scan(){
    scanTimer=0;
    if(!stage||document.hidden||navigator.connection?.saveData)return;
    const near=new Map();
    for(const link of stage.querySelectorAll(cardLink)){
      const r=link.getBoundingClientRect();
      if(!r.width||r.bottom<0||r.top>innerHeight*1.4||r.right<0||r.left>innerWidth*1.3)continue;
      const id=linkIds(link)?.detail;
      if(!id||!canLoad(id))continue;
      const held=scenes.get(id);
      if(held&&!(held.retry<Date.now())){scenes.delete(id);scenes.set(id,held);continue} // Keep recently seen artwork longest.
      const rank=r.top<innerHeight&&r.left<innerWidth?0:1;
      if(!(near.get(id)<=rank))near.set(id,rank);
    }
    waiting=[...near].sort((a,b)=>a[1]-b[1]).slice(0,HELD-8).map(x=>x[0]);
    loadNext();
  }
  function scanSoon(){if(stage&&!scanTimer)scanTimer=setTimeout(scan,250)}
  document.addEventListener('scroll',scanSoon,{capture:true,passive:true});
  window.addEventListener('resize',scanSoon);
  const cardLink='section.section-row a[href*="/item/"]';
  let stage,rail,marquee,selected,shown,settle;
  function clearSelection(){
    clearTimeout(settle);clearTimeout(shown?.timer);
    selected?.removeAttribute('data-fr-selected');
    selected=shown=null;
    marquee?.replaceChildren();
  }
  function showSelection(){
    if(!stage?.contains(selected))return;
    const ids=linkIds(selected);
    if(!ids)return;
    const {id,row,ep,detail}=ids;
    if(shown?.row===row&&shown?.id===id&&shown.link===selected)return;
    const ready=scenes.get(detail),extra=ready?.extra;
    const item=extra&&!ep?{...extra,...Object.fromEntries(Object.entries(row||{}).filter(([,v])=>v!=null&&v!==''))}:row;
    const title=(ep?item?.series_title:item?.title)||selected.querySelector('img')?.alt||selected.ariaLabel||selected.textContent.trim();
    if(!title)return;
    clearTimeout(shown?.timer);
    const view=shown={id,row,link:selected,detail,ep};
    const copy=el('div','fr-marquee-copy'),name=el('strong','fr-marquee-name',title);
    const art=el('div','fr-scene');
    function picture(path,cls,parent){
      const href=path&&safeUrl(path);
      if(!href)return;
      const img=el('img',cls);
      img.alt='';img.decoding='async';img.draggable=false;
      img.onload=()=>{img.classList.add('fr-ready');if(cls==='fr-title-art')name.hidden=true;else if(img.naturalWidth<innerWidth*.65||img.naturalHeight>img.naturalWidth)img.classList.add('fr-small')};
      img.onerror=()=>{if(img.src!==href)img.src=href;else img.remove()};
      parent.append(img);img.src=originalArt(href);
    }
    // An episode still or synopsis can disclose a spoiler. Only use series
    // artwork for episodes and keep the server's own card masking intact.
    const backdrop=ep?item?.series_backdrop_url||item?.series_poster_url:
      item&&!item.backdrop_is_episode_still&&item.backdrop_url;
    const poster=selected.querySelector('img')||selected.closest('.media-card-longpress')?.querySelector('img');
    const fallback=!ep&&!item?.poster_is_episode_still&&(item?.poster_url||
      (/^(movie|series)[-:]/i.test(id)&&(poster?.currentSrc||poster?.src)));
    const still=!ep&&item?.backdrop_is_episode_still;
    const cardArt=()=>{if(!art.querySelector('img'))picture(backdrop||fallback,'fr-backdrop-art',art)};
    function placeArt(img,fade){
      const old=[...art.children].filter(x=>x!==img);
      img.classList.toggle('fr-small',img.naturalWidth<innerWidth*.65||img.naturalHeight>img.naturalWidth);
      img.classList.toggle('fr-ready',!fade);
      art.append(img);
      if(fade){img.getBoundingClientRect();img.classList.add('fr-ready')}
      if(old.length)setTimeout(()=>old.forEach(x=>x.remove()),320);
    }
    function placeLogo(img){
      const old=copy.querySelector('.fr-title-art');
      if(!item?.logo_url||old===img||old?.naturalWidth>=img.naturalWidth)return;
      img.classList.add('fr-ready');name.hidden=true;
      if(old)old.replaceWith(img);else copy.append(img);
    }
    view.arrived=scene=>{
      clearTimeout(view.timer);
      if(scene.art&&!still)placeArt(scene.art,true);else cardArt();
      if(scene.logo)placeLogo(scene.logo);
    };
    copy.append(name);
    if(ready?.logo&&item?.logo_url)placeLogo(ready.logo);else picture(item?.logo_url,'fr-title-art',copy);
    if(ready?.art&&!still)placeArt(ready.art,false);
    else if(still||ready?.done||ready?.slow||!canLoad(detail))cardArt();
    // Wait for the sharp picture. Use the card's only if it is slow or missing.
    else view.timer=setTimeout(()=>{
      const scene=scenes.get(detail);
      if(scene)scene.slow=true;
      if(shown===view)cardArt();
    },2500);
    const minutes=item?.runtime||Math.round(item?.duration_seconds/60);
    const length=minutes>0?[minutes>=60&&Math.floor(minutes/60)+'h',minutes%60&&minutes%60+'m'].filter(Boolean).join(' '):'';
    const meta=[ep&&item?.season_number!=null&&'S'+item.season_number+' E'+item.episode_number,
      item?.year||'',length,item?.content_rating].filter(Boolean).join('  ·  ');
    if(meta)copy.append(el('div','fr-marquee-meta',meta));
    if(item?.overview&&!ep&&!item.backdrop_is_episode_still)copy.append(el('p','',item.overview));
    marquee.replaceChildren(art,copy);
    loadScene(detail);
  }
  function selectCard(link,first=false){
    if(!stage?.contains(link)||selected===link)return;
    selected?.removeAttribute('data-fr-selected');
    selected=link;selected.dataset.frSelected='';
    clearTimeout(settle);
    // Ready artwork can appear almost at once. Otherwise wait until the pointer settles.
    if(first)showSelection();else settle=setTimeout(showSelection,scenes.get(linkIds(link)?.detail)?.art?50:150);
  }
  function syncHome(page){
    if(stage!==page){
      clearSelection();marquee?.remove();stage?.removeAttribute('data-fr-home');
      stage=page;marquee=null;
    }
    if(stage){
      stage.dataset.frHome='';
      if(!marquee?.isConnected){
        marquee=el('div','fr-marquee');marquee.setAttribute('aria-hidden','true');
        pageBar.after(marquee);shown=null;
      }
      if(!stage.contains(selected))selectCard(stage.querySelector(cardLink),true);
      else if(shown?.link===selected||!shown)showSelection();
      scanSoon();
    }
    const next=pageBar&&drawer?.querySelector('nav a svg,[data-sidebar=menu-button]:not(.fr-compare) svg')?drawer:null;
    if(rail!==next){
      rail?.removeAttribute('data-fr-rail');rail=next;
      if(rail)rail.dataset.frRail='';
    }
  }
  for(const event of ['pointerover','focusin'])document.addEventListener(event,e=>{
    if(!stage||e.pointerType==='touch')return;
    const card=e.target.closest?.('.media-card-longpress,.media-card,.embla__slide');
    const link=e.target.closest?.(cardLink)||card?.querySelector(cardLink);
    if(link)selectCard(link);
  });
  window.addEventListener('furrow-profile-leaving',()=>{clearSelection();metadata.clear();clearScenes()});
  function tools(page){
    drawer=document.querySelector('aside:has(.sidebar-logo),.sidebar-inner,[data-sidebar=sidebar]');
    addSpeedTest();
    if(pageBar?.isConnected&&pageBar.parentElement===page)return;
    pageBar?.remove();editor?.remove();
    pageBar=editor=null;
    if(!page)return;
    const home=location.pathname==='/';
    pageBar=el('nav','fr-pagebar fr-nav');
    pageBar.ariaLabel='Desktop tools';
    if(home){
      editor=el('dialog','fr-editor');
      editor.ariaLabel='Plan tonight';
      editor.onclose=e=>{e.target.refreshMovies=null};
      pageBar.append(withIcon(button('Plan',()=>{refresh();plan()},'fr-plan-open'),'clock'));
      document.body.append(editor);
    }
    if(!home)pageBar.append(withIcon(button('Moments',()=>window.frMoments.open('My Moments'),'fr-moments'),'bookmark'));
    pageBar.append(withIcon(button('Downloads',()=>window.open('#furrow-downloads','_blank'),'fr-downloads'),'download'));
    for(const b of pageBar.querySelectorAll('button'))b.title=b.ariaLabel=b.textContent;
    page.prepend(pageBar);
  }
  window.addEventListener('furrow-theme',schedule);
  window.addEventListener('furrow-omega',addSpeedTest);
  // menus, router links, playback state and its own artwork visibility rules.
  const detailNodes=new Map();
  let jumps;
  function clearDetail(){
    for(const [node] of detailNodes)node.removeAttribute('data-fr-detail');
    detailNodes.clear();jumps?.remove();jumps=null;
  }
  // Mark only the episode track. Keep Silo's season picker, carousel controls,
  // watch progress and unavailable cards mounted with their original handlers.
  function markEpisodes(section,heading,tags){
    const named=/^episodes?\b/i.test(heading.textContent.trim());
    const episode='[data-episode],.episode-card,a[href*="episode:" i],a[href*="episode%3a" i]';
    const carousel='.embla__container,[data-slot=carousel-content],[data-slot=episode-list]';
    if(!named&&!section.querySelector(episode+',[data-slot=episode-list],[role=tablist]'))return;
    for(const track of section.querySelectorAll(carousel+',.flex,.grid,[class*=overflow-x],ul')){
      if(track.closest('nav,[role=tablist],.embla__slide,.media-card,dialog')||
        track.contains(heading)||track.querySelector('[role=tab],[role=tablist],'+carousel))continue;
      const card=track.firstElementChild;
      if(!card||!card.matches('.embla__slide,[data-slot=carousel-item],[data-episode],.episode-card,[class*=shrink-0],[class*=flex-none],[class*=snap-start],a,article,li,button'))continue;
      // Some servers render the season buttons in a second carousel.
      const explicit=track.dataset.slot==='episode-list'||track.querySelector(episode);
      if(!explicit){
        const numbered=/S\d+\s*E\d+/i.test(track.textContent);
        if(!numbered&&(!named||!track.querySelector('img,[class*=aspect-video],[class*=aspect-\\[16]')))continue;
      }
      tags.set(track,track.classList.contains('grid')?'episode-grid':'episode-track');
    }
  }
  function detailPage(page){
    if(!page||!document.documentElement.dataset.frTheme||!/\/item\/[^/]+\/?$/.test(location.pathname)){
      if(detailNodes.size||jumps)clearDetail();
      return;
    }
    const tags=new Map([[page,'page']]);
    const heading=page.querySelector('h1,[data-slot="title-logo"],img[src*="/logo" i],img[class*="logo" i],[role=heading][aria-level="1"]');
    const play=page.querySelector('a[href*="/watch/"],[data-slot=play-button],button:has(.lucide-play),button:has(.lucide-resume)');
    const seed=heading||play;
    if(seed&&!seed.closest('.section-row,.media-card,[role=dialog]')){
      let info=seed.parentElement;
      while(info&&info!==page&&(!info.querySelector('p,[data-slot=overview]')||
        !info.querySelector('button,a[href*="/watch/"]')))info=info.parentElement;
      if(info&&info!==page&&!info.querySelector('h2,.section-row,video')){
        tags.set(info,'info');
        if(heading)tags.set(heading,'title');
        let block=info,posterFound=false;
        // Follow the branch containing the metadata up to the hero. Avoid
        // stretching any library shelves or turning them into flex items.
        while(block.parentElement&&block.parentElement!==page){
          const parent=block.parentElement;
          if(parent.querySelector('h2,.section-row,[data-episode],video')||parent.children.length>12)break;
          const siblings=[...parent.children].filter(n=>n!==block);
          const cover=siblings.find(n=>n.matches('img,[data-slot=poster]')||n.querySelector('img'));
          if(cover&&!posterFound&&!cover.matches('[class*="absolute"],[class*="backdrop"],picture')&&
             !cover.querySelector('[class*="backdrop"]')&&!tags.has(cover)&&!cover.matches('nav')){
            posterFound=true;tags.set(cover,'poster');tags.set(parent,'spread');
          }else tags.set(parent,'wrap');
          block=parent;
        }
        if(block!==info)tags.set(block,tags.get(block)==='spread'?'spread hero':'hero');
        const groups=new Map();
        for(const control of info.querySelectorAll('button,a[href*="/watch/"],[role=button]')){
          const row=control.parentElement;
          if(row===info||!row.matches('div,ul')||row.closest('[role=radiogroup],[role=menu],[role=dialog],[data-slot=rating]'))continue;
          groups.set(row,(groups.get(row)||0)+1);
        }
        for(const [row,count] of groups)if(count>=2)tags.set(row,'actions');
      }
    }
    const sections=[];
    // Silo can put every row after Episodes inside one centred container.
    // Widen the entire chain, applying the horizontal inset only once per row.
    for(const h of page.querySelectorAll('h2,h3,[role=heading][aria-level="2"]')){
      if(!h.textContent.trim()||h.closest('dialog,[role=dialog],.media-card,.media-card-longpress,.embla__slide,[data-episode],nav,button,[role=tablist],a[href*="/item/"]'))continue;
      let section=h.closest('section,.section-row,[data-slot=carousel]');
      if(!section||section.contains(seed)||section.querySelectorAll('h2').length>1){
        section=h.parentElement;
        while(section&&section.parentElement!==page&&section.parentElement&&
          !section.parentElement.contains(seed)&&section.parentElement.querySelectorAll('h2,h3,[role=heading]').length===1)
          section=section.parentElement;
      }
      if(!section||section===page||section.contains(seed)||!page.contains(section)||sections.some(s=>s.section.contains(h)))continue;
      if(tags.has(section)&&tags.get(section)!=='rows')continue;
      sections.push({h,section});tags.set(section,'section');
      markEpisodes(section,h,tags);
      for(let n=section.parentElement;n&&n!==page;n=n.parentElement){
        if(tags.has(n))break;
        tags.set(n,'rows');
      }
    }
    for(const [node] of detailNodes)if(!tags.has(node))node.removeAttribute('data-fr-detail');
    detailNodes.clear();
    for(const [node,role] of tags){
      if(node.dataset.frDetail!==role)node.dataset.frDetail=role;
      detailNodes.set(node,role);
    }
    if(!pageBar?.isConnected||!sections.length){jumps?.remove();jumps=null;return}
    const labels=sections.slice(0,4).map(s=>s.h.textContent.trim());
    const key=JSON.stringify(labels);
    if(jumps?.isConnected&&jumps.dataset.key===key&&jumps.targets.every((n,i)=>n===sections[i].h))return;
    jumps?.remove();jumps=el('div','fr-chapters');jumps.dataset.key=key;
    jumps.targets=sections.slice(0,4).map(s=>s.h);
    labels.forEach((label,i)=>{
      const h=sections[i].h;
      const jump=button('',()=>{h.scrollIntoView({block:'start'});h.tabIndex=-1;h.focus({preventScroll:true})});
      jump.title=label;jump.append(el('span','',label));
      jumps.append(withIcon(jump,/cast|crew/i.test(label)?'people':/episode|season/i.test(label)?'episodes':'grid'));
    });
    pageBar.prepend(jumps);
  }
  function mount(){
    if(!document.body)return;
    if(joined&&!location.pathname.startsWith('/watch/')){joined=false;tuned()}
    const page=document.querySelector('main');
    const home=location.pathname==='/'&&page?.querySelector('section.section-row');
    const item=location.pathname.includes('/item/');
    const enabled=document.documentElement.dataset.frTheme;
    if(pageBar&&!!editor!==!!home){pageBar.remove();editor?.remove()}
    tools(enabled&&(home||item)?page:null);
    syncHome(enabled&&home&&!page.querySelector('[data-slot=hero],.home-hero,.featured-hero')?page:null);
    detailPage(page);
    if(home&&editor?.open)refresh();
  }
  let route=location.pathname;
  function schedule(){
    if(timer)return;
    timer=requestAnimationFrame(()=>{
      timer=0;route=location.pathname;mount();
    });
  }
  const relevant='main,aside,.sidebar-inner,.section-row,.media-card-longpress,.media-card,a[href^="/item/"],a[href^="/watch/"],.fr-pagebar';
  function affectsLayout(change){
    if(!document.body || change.target.closest?.('.fr-marquee,.fr-editor,.fr-context,.fr-pagebar,[role=menu],[role=tooltip]'))return false;
    if(location.pathname.includes('/item/')&&change.target.closest?.('main')&&!change.target.closest?.('[data-fr-detail=section] .embla__slide')&&
       (change.type==='attributes'||[...change.addedNodes,...change.removedNodes].some(n=>n.nodeType===1)))return true;
    if(change.type==='attributes')return !!change.target.closest?.('section.section-row');
    if(change.target.closest?.("h2,.media-card,.media-card-longpress"))return true;
    for(const nodes of [change.addedNodes,change.removedNodes]){
      for(const n of nodes){
        if(n.nodeType===1 && (n.matches(relevant)||n.querySelector(relevant)))return true;
      }
    }
    return !!change.target.closest?.('aside,.sidebar-inner');
  }
  // The shared observer already batches per frame, so mount straight away.
  const watch=changes=>{
    if(location.pathname.startsWith('/watch/')&&route===location.pathname&&!pageBar)return;
    for(const c of changes){
      const row=c.target.closest?.('section.section-row');
      if(row && c.attributeName!=='src')rowLinks.delete(row);
    }
    if(!timer && (route!==location.pathname || changes.some(affectsLayout))){route=location.pathname;mount()}
  };
  if(window.frHooks)window.frHooks.observe(watch);
  else new MutationObserver(watch).observe(document.body,{childList:true,subtree:true,attributeFilter:['src','href']});
  window.addEventListener('furrow-items',()=>{if(location.pathname==='/')schedule()});
  window.addEventListener('popstate',schedule);
  mount();
})();
