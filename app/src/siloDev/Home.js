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
    const b=el('button',cls,title); b.type='button'; b.onclick=run; return b;
  };
  const read=()=>{try{return JSON.parse(localStorage.getItem('furrow.home.v1'))||{}}catch{return {}}};
  const prefs=read();
  const save=()=>{try{localStorage.setItem('furrow.home.v1', JSON.stringify(prefs))}catch{}};
  let manual=false;
  let main, dashboard, hero, editor, cards=[], movies=[], library=[], sections=[], slide=0, timer, focusId, picker;
  const hash=s=>[...s].reduce((a,c)=>Math.imul(31,a)+c.charCodeAt(0)|0,1).toString(36);
  const rowName=row=>row.querySelector('h2')?.textContent.trim()||'Library';
  const rowKey=row=>hash(rowName(row));
  const applyRows=()=>{
    for (const row of sections) {
      const key=rowKey(row), index=(prefs.order||[]).indexOf(key);
      row.classList.add('fr-row');
      row.classList.toggle('fr-hidden',(prefs.hidden||[]).includes(key));
      row.style.order=index<0?1000:index;
      row.parentElement.classList.add('fr-rows');
    }
    main.dataset.frDensity=prefs.density||'regular';
    main.dataset.frTone=document.documentElement.dataset.frTheme||'Press Play';
    main.dataset.frCards=prefs.cards||'theme';
  };
  function syncTheme(){
    const selected=document.documentElement.dataset.frTheme;
    if(main)main.dataset.frTone=selected||'Press Play';
    if(dashboard?.isConnected)updateReel();
    for(const b of editor?.querySelectorAll('[data-theme-choice]')||[])
      b.setAttribute('aria-pressed',b.dataset.themeChoice===selected);
  }
  window.addEventListener('furrow-theme',syncTheme);
  function themePicker(){
    const group=el('div','fr-choice fr-themes');
    group.append(el('strong','','Theme'));
    for(const name of ['Press Play','Cassette','Junction','Panorama']){
      const b=button('',()=>window.open('#furrow-theme-'+name,'_blank'));
      b.dataset.themeChoice=name;
      b.setAttribute('aria-pressed',document.documentElement.dataset.frTheme===name);
      const mini=el('span','fr-mini');
      mini.setAttribute('aria-hidden','true');
      mini.append(el('i',''),el('i',''),el('i',''));
      b.append(mini,el('span','',name));
      group.append(b);
    }
    return group;
  }
  function previewThemes(){
    if(!dashboard?.isConnected||!window.frThemeLab)return;
    const visible=library.filter(c=>!protectedEpisode(c.info));
    if(!visible.length)return;
    const destinations=[...drawer?.querySelectorAll('nav a[href]')||[]].map(a=>a.innerText.trim()||a.textContent.trim()).filter(Boolean);
    window.frThemeLab(visible,cards[slide],destinations);
  }
  window.addEventListener('furrow-preview',previewThemes);
  function edit(){
    editor.replaceChildren();
    const heading=el('div','fr-line');
    heading.append(el('strong','','Customise home'),button('Done',()=>editor.close(),'fr-gold'));
    editor.append(heading,button('Preview 10 new themes    ›',()=>{editor.close();previewThemes()},'fr-lab-link'));
    function select(name,key,options) {
      const group=el('div','fr-choice '+key);
      group.append(el('strong','',name));
      for(const [id,text] of options){
        const b=button(text,()=>{
          prefs[key]=id;save();applyRows();
          for(const option of group.querySelectorAll('button')) option.setAttribute('aria-pressed',option===b);
        },'fr-'+id);
        b.setAttribute('aria-pressed',(prefs[key]||options[0][0])===id);
        group.append(b);
      }
      return group;
    }
    const opts=el('div','fr-line');
    opts.append(themePicker(),
      select('Card presentation','cards',[['theme','Theme'],['clean','Clean'],['artwork','Art only']]),
      select('Card size','density',[['regular','Regular'],['compact','Compact'],['large','Large']]));
    editor.append(opts,el('strong','fr-label','Home rows'));
    const rows=sections.slice().sort((a,b)=>Number(a.style.order)-Number(b.style.order));
    rows.forEach((row,i)=>{
      const key=rowKey(row), line=el('div','fr-line'), visible=el('input','');
      visible.type='checkbox';visible.checked=!(prefs.hidden||[]).includes(key);
      visible.setAttribute('aria-label','Show '+rowName(row));
      visible.onchange=()=>{
        prefs.hidden=(prefs.hidden||[]).filter(x=>x!==key);
        if (!visible.checked) prefs.hidden.push(key);
        save(); applyRows();refresh();
      };
      const swap=d=>{let j=i+d;if(j<0||j>=rows.length)return;
        [rows[i],rows[j]]=[rows[j],rows[i]];prefs.order=rows.map(rowKey);save();applyRows();edit()};
      const up=button('↑',()=>swap(-1)), down=button('↓',()=>swap(1));
      up.disabled=i===0;down.disabled=i===rows.length-1;
      up.title='Move '+rowName(row)+' up';down.title='Move '+rowName(row)+' down';
      line.classList.add('fr-sort');
      line.append(visible,el('span','fr-grow',rowName(row)),up,down);editor.append(line);
    });
    const shield=el('input','');shield.type='checkbox';shield.checked=!!prefs.shield;
    const note=el('small','fr-shield-note','');
    shield.onchange=()=>{prefs.shield=shield.checked;save();maskEpisodes();refresh();siloSpoilers(shield.checked,note)};
    const guard=el('label','fr-line','Spoiler Shield · hide future episode details');
    guard.prepend(shield);editor.append(guard,note);
    editor.append(button('Reset layout',()=>{const kept=prefs.siloSpoilers;siloSpoilers(false);for(const k of Object.keys(prefs)) delete prefs[k];if(kept)prefs.siloSpoilers=kept;save();maskEpisodes();applyRows();refresh();edit()}));
  }
  // Silo can blur stills and hide descriptions itself, in all its apps and on
  // pages Furrow does not mask. prefs.siloSpoilers lists the switches Furrow turned on.
  // Calls run in order, so a quick on-off still restores what it changed.
  let spoilerQueue=Promise.resolve();
  function siloSpoilers(on,note){
    if(!window.frOffline)return;
    spoilerQueue=spoilerQueue.then(async()=>{
      const off=prefs.siloSpoilers||[];
      if(!on&&!off.length)return;
      try{
        const r=await window.frOffline.spoilers(on,on?undefined:off);
        if(on)prefs.siloSpoilers=[...new Set([...off,...r.changed])];else delete prefs.siloSpoilers;
        save();
        if(note)note.textContent=!r.supported?'This Silo server has no spoiler settings of its own.':
          on?'Silo also blurs unwatched episode images and descriptions in its own apps.':'Silo’s own spoiler settings are back as they were.';
      }catch(e){if(note)note.textContent='Silo spoiler settings unchanged: '+e.message}
    });
  }
  // Keep decoded artwork, focus and hover state while Silo fills other rows.
  function unchanged(previous,item){
    return previous && previous.link===item.link && previous.play===item.play &&
      previous.info===item.info && previous.src===(item.img.currentSrc||item.img.src);
  }
  function snapshot(item){
    return {link:item.link,play:item.play,info:item.info,src:item.img.currentSrc||item.img.src};
  }
  function showCard(i) {
    if (!cards.length){dashboard.querySelector('.fr-resume')?.remove();if(!hero.hidden){hero.hidden=true;hero.replaceChildren();hero.feature=null}return}
    hero.hidden=false;
    slide=(i+cards.length)%cards.length;
    const c=cards[slide];focusId=c.id;
    const info=c.info||{}, title=info.series_title||info.title||c.img.alt;
    const cinemaMode=main.classList.contains('fr-cinema');
    if(unchanged(hero.feature,c) && hero.feature.cinema===cinemaMode){
      const step=hero.querySelector('.fr-step'),count=step.querySelector('span');
      const value=String(slide+1).padStart(2,'0')+' / '+cards.length;
      if(count.textContent!==value)count.textContent=value;
      step.hidden=cards.length<2;
      updateResume();return;
    }
    hero.feature={...snapshot(c),cinema:cinemaMode};
    const art=el('img','fr-art');
    const original=c.img.currentSrc||c.img.src;
    art.decoding="async";
    art.src=original;art.alt='';
    const backdrop=info.series_backdrop_url||info.backdrop_url;
    if(backdrop) {
      try {
        const large=new URL(backdrop,location.origin);
        if(!large.username && !large.password && (large.protocol==='https:' || large.origin===location.origin)){
          art.onerror=()=>{art.onerror=null;art.src=original};
          art.src=large.href;
        }
      }catch{}
    }
    const copy=el('div','fr-copy'),meta=[info.year,info.runtime?info.runtime+' min':'',(info.genres||[]).slice(0,2).join(' · ')].filter(Boolean);
    const ep=info.episode_number ? 'S'+info.season_number+'  /  E'+info.episode_number+'    '+info.title:'';
    const eyebrow=info.type==='series'?'SERIES SPOTLIGHT':'FILM SPOTLIGHT';
    if(!main.classList.contains('fr-cinema'))copy.append(button('★  Tonight’s pick',tonight,'fr-sticker'));
    copy.append(el('div','fr-kicker',eyebrow),el('div','fr-title',title),el('div','fr-meta',ep||meta.join('   ·   ')));
    if (info.overview && !ep) copy.append(el('p','',info.overview));
    const actions=el('div','fr-actions');
    if(c.play) actions.append(button('▶   Play',()=>c.play.click(),'fr-gold'));
    actions.append(button('Details',()=>c.link.click(),c.play?'':'fr-gold'));
    if(main.classList.contains('fr-cinema')) actions.append(button('Trailers',()=>{
      const path=c.link.pathname;
      c.link.click();
      // Wait for the title page to render its trailer control, for up to six seconds.
      const look=()=>{
        if(location.pathname!==path)return false;
        // Skip Furrow's own Trailers button while Home is still mounted.
        const target=window.frHooks?.all('trailer').find(e=>!e.closest('.fr-dash,.fr-pagebar,.fr-lab'));
        if(target){target.scrollIntoView({block:'center'});if(target.tagName==='BUTTON')target.click()}
        return !!target;
      };
      // Let the route settle before the first look, then react to each render.
      if(!window.frHooks)return;
      let found=false;
      const attempt=()=>{if(!found&&look()){found=true;stop();clearTimeout(limit)}};
      const stop=window.frHooks.observe(attempt);
      const limit=setTimeout(stop,6000);
      setTimeout(attempt,150);
    }),button('Exit cinema',cinema));
    copy.append(actions);
    const arrows=el('div','fr-step');arrows.addEventListener('click',()=>manual=true,true);
    arrows.append(button('‹',()=>showCard(slide-1)),el('span','',String(slide+1).padStart(2,'0')+' / '+cards.length),button('›',()=>showCard(slide+1)));
    arrows.querySelector('button').ariaLabel='Previous feature';
    arrows.lastChild.ariaLabel='Next feature';
    arrows.hidden=cards.length<2;
    const active=hero.querySelector('.fr-step button:focus');
    hero.replaceChildren(art,copy,arrows);
    if(active)arrows.querySelector('[aria-label="'+active.ariaLabel+'"]')?.focus({preventScroll:true});
    updateResume();
  }
  function updateResume(){
    const resume=library.find(x=>x.continuing&&x.play&&!protectedEpisode(x.info))||library.find(x=>x.play&&x.info.position_seconds>0&&!protectedEpisode(x.info));
    let tile=dashboard.querySelector('.fr-resume');
    // In Press Play, Continue Watching sits right under this tile. When its first
    // card is the same title, suggest tonight's film rather than repeating it.
    const pick=resume&&main.dataset.frTone==='Press Play'&&leadsContinueWatching(resume)?dailyPick():null;
    const shown=pick||resume;
    if(!shown){tile?.remove();return}
    if(!tile){tile=button('',null,'fr-resume');dashboard.querySelector('.fr-finish').after(tile)}
    if(tile.kind===(pick?'pick':'resume')&&unchanged(tile.feature,shown))return;
    tile.feature=snapshot(shown);tile.kind=pick?'pick':'resume';
    const image=el('img','');image.src=shown.img.currentSrc||shown.img.src;image.alt='';
    const m=shown.info;
    if(pick){
      tile.onclick=()=>pick.link.click();
      tile.replaceChildren(el('span','','TONIGHT’S PICK   ↗'),image,el('strong','',m.title||pick.img.alt),
        el('small','',[m.runtime?m.runtime+' min':'',(m.genres||[])[0]].filter(Boolean).join(' · ')||'Open details'));
      return;
    }
    tile.onclick=()=>resume.play.click();
    tile.replaceChildren(el('span','','JUMP BACK IN   ↗'),image,el('strong','',m.series_title||m.title||resume.img.alt),
      el('small','',remaining(m)>0?Math.ceil(remaining(m)/60)+' min left':'Resume playback'));
  }
  function leadsContinueWatching(item){
    const row=sections.find(r=>!r.classList.contains('fr-hidden')&&/^continue watching\b/i.test(rowName(r)));
    const lead=row?.querySelector('a[href^="/item/"]');
    return !!lead&&item.ids.includes(decodeURIComponent(lead.pathname.split('/').pop()));
  }
  // The same unwatched film all evening, changing each day.
  function dailyPick(){
    const pool=movies.filter(c=>c.fresh&&!protectedEpisode(c.info)&&c.link.isConnected);
    if(!pool.length)return null;
    const day=new Date().toDateString();
    return pool[Math.abs(parseInt(hash(day+pool.length),36))%pool.length];
  }
  function cinema(){
    if(!cards.length)return;
    main.classList.toggle('fr-cinema');
    showCard(slide);
    if (main.classList.contains('fr-cinema')) {
      hero.querySelector('button')?.focus();
      if (!document.fullscreenElement) {
        const target=hero;
        // A quick exit can arrive before the fullscreen request resolves.
        target.requestFullscreen().then(()=>{
          if(document.fullscreenElement===target && (target!==hero || !main?.classList.contains('fr-cinema')))
            return document.exitFullscreen();
        }).catch(()=>{});
      }
    } else if(document.fullscreenElement===hero)document.exitFullscreen().catch(()=>{});
  }
  document.addEventListener('fullscreenchange',()=>{if(!document.fullscreenElement&&main?.classList.contains('fr-cinema')){main.classList.remove('fr-cinema');showCard(slide)}});
  document.addEventListener('keydown',e=>{
    if (!main?.classList.contains('fr-cinema'))return;
    manual=true;
    if(e.key==='Escape')cinema();
    if (e.key==='ArrowRight'||e.key==='ArrowLeft'){e.preventDefault();showCard(slide+(e.key==='ArrowLeft'?-1:1))}
  });
  const remaining=m=>Math.max(0,Math.ceil((m.duration_seconds||m.user_data?.duration_seconds||m.runtime*60||0)-
    (m.position_seconds||m.user_state?.position_seconds||m.user_data?.position_seconds||0)));
  const episode=m=>m.episode_number!=null||m.type==='episode';
  const watched=m=>!!(m.user_state?.played||m.user_data?.played);
  const protectedEpisode=m=>prefs.shield&&episode(m)&&!watched(m)&&!m.previous_played;
  const nameOf=m=>episode(m)?[m.series_title,'S'+m.season_number+' E'+m.episode_number,protectedEpisode(m)?'':m.title].filter(Boolean).join(' · '):m.title;
  const clock=t=>new Date(t).toLocaleTimeString([],{hour:'2-digit',minute:'2-digit',hour12:false});
  function panel(title){
    picker=true;
    editor.refreshMovies=null;
    const heading=el('div','fr-line');
    heading.append(el('strong','',title),button('Close',()=>editor.close()));
    editor.replaceChildren(heading);
    if(!editor.open)editor.showModal();
    editor.scrollTop=0;
  }
  function playable(){
    const items=new Map();
    for(const c of library){
      const m=c.info;
      if((m.type==='movie'||episode(m))&&/^[\w:.-]+$/.test(c.id)&&c.id!=='.'&&c.id!=='..')
        items.set(c.id,c);
    }
    return [...items.values()];
  }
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
        choices.push({list:[c],seconds});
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
            choices.push({list:group.slice(i,j+1),seconds});
          }
        }
      }
      results.append(el('p','fr-count',Math.floor(budget/60)+' min available'+(tomorrow?' · tomorrow':'')+' · estimates from home rows, including saved progress.'));
      if(!choices.length)results.append(el('p','','No unfinished titles fit. Try a later time.'));
      for(const {list,seconds} of choices.sort((a,b)=>b.seconds-a.seconds).slice(0,60)){
        const first=list[0],multi=list.length>1;
        const b=button(multi?first.info.series_title+' · S'+first.info.season_number+' E'+first.info.episode_number+'–'+list.at(-1).info.episode_number:nameOf(first.info),
          ()=>{editor.close();(first.play||first.link).click()},'fr-programme');
        b.append(el('small','',Math.ceil(seconds/60)+' min · ends '+clock(now+seconds*1000)+(multi?' · Start first episode':'')));
        results.append(b);
      }
    }
    time.oninput=render;editor.refreshMovies=render;render();
    const seen=new Set();
    for(const {info:m} of playable()){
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
      if(!(c.info.duration_seconds>=1||c.info.runtime>0)||protectedEpisode(c.info))continue;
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
    editor.append(el('p','fr-count','Live from your home rows · Join in progress. Page Up / Down changes channels. Playback updates Silo history.'),guide);
    function render(){
      const stations=lineup();guide.replaceChildren();
      if(!stations.length)guide.append(el('p','','No playable titles with a known runtime in your visible rows.'));
      stations.forEach(({name,items},index)=>{
        const {i,offset}=scheduleAt(items),current=items[i],next=items[(i+1)%items.length];
        const b=button(String(index+1).padStart(2,'0')+'   '+name,()=>tune(stations,index),'fr-programme');
        const bar=el('progress','');bar.max=current.seconds;bar.value=offset;
        b.append(el('small','','Now · '+current.title),bar,el('small','',clock(Date.now()+(current.seconds-offset)*1000)+' · '+next.title));
        guide.append(b);
      });
    }
    editor.refreshMovies=render;render();
    const timer=setInterval(()=>{
      if(!guide.isConnected||!editor.open){clearInterval(timer);return}
      const focused=[...guide.children].indexOf(document.activeElement);
      render();
      if(focused>=0)guide.children[focused]?.focus({preventScroll:true});
    },15000);
  }
  function tuned(){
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
    panel('Plan tonight');
    const hub=el('div','fr-plan');
    for(const [cls,title,text,run] of [
      ['fr-plan-pick','Tonight’s pick','Find a film by mood, genre and running time.',tonight],
      ['fr-plan-finish','Finish by','See what fits before a time you choose.',finishBy],
      ['fr-plan-channels','Channels','Join a live-style schedule built from your rows.',channels]
    ]){
      const b=button('',run,'fr-plan-option '+cls);
      b.append(el('strong','',title),el('small','',text));
      hub.append(b);
    }
    editor.append(hub);
    hub.querySelector('button').focus({preventScroll:true});
  }
  function tonight(){
    picker=true;
    editor.replaceChildren();
    const mood=el('select',''),limit=el('select',''),genre=el('select',''),unwatched=el('input','');
    unwatched.type='checkbox';unwatched.checked=true;
    const moods={'Any mood':[], 'Light-hearted':['Comedy','Family','Romance'], 'On edge':['Thriller','Horror','Crime'], 'Adventure':['Adventure','Action','Science Fiction','Fantasy']};
    for(const k of Object.keys(moods))mood.add(new Option(k,k));
    for(const t of [0,30,60,90,120,150])limit.add(new Option(t?t+' min or less':'Any duration',t));
    genre.add(new Option('Any genre',''));
    for(const g of [...new Set(movies.flatMap(c=>c.info?.genres||[]))].sort())genre.add(new Option(g,g));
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
      return movies.filter(c=>{
        const m=c.info,g=m.genres||[],wish=moods[mood.value];
        return (!Number(limit.value)||(m.runtime>0&&m.runtime<=Number(limit.value))) &&
          (!genre.value||g.includes(genre.value))&&(!wish.length||wish.some(x=>g.includes(x)))&&
          (!unwatched.checked||c.fresh);
      });
    }
    function render(){
      const list=matches();
      pick.disabled=!list.length;
      msg.textContent=list.length?list.length+(list.length===1?' movie':' movies')+' from your home rows':'No matching movies in these rows. Try a wider filter.';
      results.replaceChildren();
      for(const c of list){
        const m=c.info,b=button('',()=>open(c),'fr-result'),art=el('img','');
        art.alt='';art.loading='lazy';art.src=c.img.currentSrc||c.img.src;
        const details=el('span','');
        details.append(el('strong','',m.title||c.img.alt),el('small','',[m.year,m.runtime?m.runtime+' min':'',(m.genres||[])[0]].filter(Boolean).join(' · ')));
        b.append(art,details);results.append(b);
      }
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
  function refresh(){
    if(!dashboard?.isConnected)return;
    const previous=sections.map(rowKey).join(',');
    sections=[...main.querySelectorAll('section.section-row')].filter(row=>row.querySelector('h2')?.textContent.trim());
    applyRows();
    if(editor.open&&!picker&&previous!==sections.map(rowKey).join(','))edit();
    // Check the whole row, even when hidden. A series may also appear
    // under its own ID in Watchlist and an episode ID in Continue Watching.
    const found=new Map(),blocked=new Set();
    for(const row of sections){
      const continuing=/^continue watching\b/i.test(rowName(row));
      for(const link of row.querySelectorAll('a[href^="/item/"]')){
        const img=link.querySelector('img');
        const play=link.closest('.media-card-longpress')?.querySelector('a[href^="/watch/"]');
        const item=decodeURIComponent(link.pathname.split('/').pop());
        const id=play?decodeURIComponent(play.pathname.split('/').pop()):metadata.get(item)?.play_content_id||item;
        const info=metadata.get(id)||metadata.get(item);
        const ids=[item,id,info?.series_id,info?.content_id,info?.play_content_id].filter(Boolean);
        if(continuing||info?.position_seconds>0||info?.user_state?.played||info?.user_state?.watched_count>0)
          for(const key of ids)blocked.add(key);
        if(!info||!img||!(img.currentSrc||img.src)||row.classList.contains('fr-hidden'))continue;
        if(!found.has(item)||continuing)found.set(item,{id,link,play,img,info,ids,continuing});
      }
    }
    const all=[...found.values()];
    library=all;
    for(const c of all)c.fresh=c.info.user_state?.played===false && !c.info.user_state.not_interested &&
      !c.ids.some(id=>blocked.has(id));
    cards=all.filter(c=>c.fresh&&!protectedEpisode(c.info));
    movies=all.filter(c=>c.info.type?.toLowerCase()==='movie');
    if(picker && editor.open)editor.refreshMovies?.();
    updateReel();
    dashboard.querySelector('.fr-nav>button:nth-of-type(3)').disabled=!cards.length;
    showCard(manual?Math.max(0,cards.findIndex(c=>c.id===focusId)):0);
  }
  function updateReel(){
    const reel=dashboard.querySelector('.fr-reel');
    const queue=[];
    if(main.dataset.frTone==='Panorama'){
      for(const c of library){
        if(c.continuing&&!protectedEpisode(c.info))queue.push(c);
        if(queue.length===4)break;
      }
      queue.push(...cards.slice(0,4-queue.length));
    }
    while(reel.children.length>queue.length)reel.lastChild.remove();
    for(const [index,item] of queue.entries()){
      const old=reel.children[index];
      if(unchanged(old?.feature,item))continue;
      const preview=button('',()=>(item.play||item.link).click(),'fr-preview');
      preview.title=(item.play?'Play ':'Details for ')+(item.info.series_title||item.info.title||item.img.alt);
      preview.setAttribute('aria-label',preview.title);
      const img=el('img','');
      img.alt='';img.src=item.img.currentSrc||item.img.src;
      preview.feature=snapshot(item);
      preview.append(img);
      if(old)old.replaceWith(preview);else reel.append(preview);
    }
  }
  let hasMasks=false;
  function maskEpisodes(){
    if(!prefs.shield&&!hasMasks)return;
    hasMasks=!!prefs.shield;
    const marked=new Set(document.querySelectorAll('[data-fr-masked]'));
    if(prefs.shield&&window.frArt!==false){
      for(const link of document.querySelectorAll('main a:is([href^="/item/"],[href^="/watch/"]),main [data-episode-id]')){
        const id=link.dataset.episodeId||decodeURIComponent(link.pathname?.split('/').pop()||'');
        const m=metadata.get(id);
        if(!(m&&episode(m)?protectedEpisode(m):/^episode[:-]/.test(id)))continue;
        const card=link.closest('.media-card-longpress,.media-card,li[data-episode],[data-episode-id],.episode-card,article,li')||link;
        if(!card.querySelector('img')&&!card.textContent.trim())continue;
        card.dataset.frMasked=m?.episode_number!=null?'S'+m.season_number+' · E'+m.episode_number:'Episode';
        marked.delete(card);
      }
      if(location.pathname.startsWith('/item/')){
        const m=metadata.get(decodeURIComponent(location.pathname.slice(6)));
        if(m?protectedEpisode(m):/^\/item\/episode(?::|-|%3A)/i.test(location.pathname))for(const node of document.querySelectorAll('main h1,main [data-slot=overview],main .overview,main [class*="backdrop"],main h1 ~ p')){
          node.dataset.frMasked='Episode details hidden';marked.delete(node);
        }
      }
    }
    for(const node of marked)delete node.dataset.frMasked;
  }
  // Leave server navigation mounted. Its actions, custom libraries, profile menu
  // and dynamically added links keep their own Silo handlers.
  let shell,drawer,opener,backdrop,pageBar;
  function closeMenu(restore=true){
    if(!drawer?.hasAttribute('data-fr-open'))return;
    drawer.removeAttribute('data-fr-open');
    backdrop.hidden=true;
    opener?.setAttribute('aria-expanded','false');
    if(restore)opener?.focus({preventScroll:true});
  }
  function openMenu(trigger){
    if(!drawer)return;
    if(drawer.hasAttribute('data-fr-open'))return closeMenu();
    window.frOmega?.menu(drawer,()=>closeMenu());
    opener=trigger;
    trigger.setAttribute('aria-expanded','true');
    drawer.dataset.frOpen='';
    backdrop.hidden=false;
    const first=drawer.querySelector('a[aria-current=page],a[href],button:not(:disabled)');
    first?.focus({preventScroll:true});
  }
  function resetShell(){
    closeMenu(false);
    drawer?.querySelector('.fo-menu')?.remove();
    backdrop?.remove();pageBar?.remove();
    document.querySelectorAll('.fr-brand').forEach(n=>n.remove());
    document.querySelectorAll('[data-fr-drawer],[data-fr-stage],[data-fr-shell],[data-fr-spacer]').forEach(n=>{
      for(const key of ['frDrawer','frStage','frShell','frSpacer'])delete n.dataset[key];
    });
    drawer=backdrop=pageBar=shell=opener=null;
  }
  function brand(){
    const group=el('div','fr-brand');
    const menu=button('',e=>openMenu(e.currentTarget),'fr-menu');
    menu.ariaLabel='Open navigation';menu.title='Libraries, search and profile';
    menu.setAttribute('aria-expanded','false');
    menu.append(el('span','','☰'),el('b','','Menu'));
    const home=button('Furrow',()=>{
      if(location.pathname==='/' && !location.search && !location.hash){
        if(window.scrollY>1||dashboard?.getBoundingClientRect().top < -1){
          dashboard?.scrollIntoView({block:'start',behavior:'instant'});
          window.scrollTo({top:0,behavior:'instant'});
        }else openMenu(home);
        return;
      }
      const a=drawer.querySelector('a[href="/"],a.sidebar-logo');
      if(a)a.click();else location.assign('/');
    },'fr-wordmark');
    home.ariaLabel=home.title=location.pathname==='/'?'Furrow · Back to top or open navigation':'Furrow home';
    const studio=el('span','fr-studio-link');
    studio.append(button('Studio',()=>window.frStudio.open(),'fr-studio-open'));
    group.append(home,menu,studio);
    return group;
  }
  function updateShell(host){
    const root=document.documentElement;
    const side=drawer?.isConnected?drawer:document.querySelector('aside:has(.sidebar-logo),.sidebar-inner,[data-sidebar=sidebar]:has(a[href="/"])');
    const nav=side?.closest('aside,[data-slot=sidebar-container]')||side;
    const page=host||document.querySelector('main');
    if(!root.dataset.frTheme||window.frArt===false||!page||!nav||nav.contains(page)||page.contains(nav)||
       !nav.querySelector('a[href]')||location.pathname.startsWith('/watch/')||innerWidth<760){
      if(shell)resetShell();
      return;
    }
    if(!shell||shell.page!==page||drawer!==nav||!backdrop?.isConnected){
      resetShell();
      // Find the two branches of the layout, including Silo's reserved rail width.
      let common=nav.parentElement;
      while(common&&!common.contains(page))common=common.parentElement;
      if(!common||common===document.body&&nav.parentElement!==common&&!nav.closest('aside'))return;
      let stage=page,rail=nav;
      while(stage.parentElement!==common)stage=stage.parentElement;
      while(rail.parentElement!==common)rail=rail.parentElement;
      if(rail!==nav && rail.querySelector('main,video'))return;
      shell={page};drawer=nav;
      common.dataset.frShell='';
      stage.dataset.frStage='';
      drawer.dataset.frDrawer='';
      if(rail!==nav&&rail!==document.body)rail.dataset.frSpacer='';
      backdrop=button('',()=>closeMenu(),'fr-backdrop');
      backdrop.hidden=true;backdrop.ariaLabel='Close navigation';
      document.body.append(backdrop);
    }
    if(dashboard?.isConnected&&host===page&&location.pathname==='/'){
      pageBar?.remove();pageBar=null;
      const bar=dashboard.querySelector('.fr-nav');
      if(!bar.querySelector('.fr-brand')){
        const group=brand();
        const search=drawer.querySelector('a[href*="/search"],a[href*="source=query"],button[aria-label*="Search" i]');
        if(search)group.append(button('Search',()=>search.click(),'fr-find'));
        bar.prepend(group);
      }
    }else if(!pageBar?.isConnected){
      pageBar=el('nav','fr-pagebar');pageBar.ariaLabel='Furrow';
      pageBar.append(brand());
      const search=drawer.querySelector('a[href*="/search"],a[href*="source=query"],button[aria-label*="Search" i]');
      if(search)pageBar.append(button('Search',()=>search.click()));
      pageBar.append(button('Downloads',()=>window.open('#furrow-downloads','_blank'),'fr-downloads'));
      page.prepend(pageBar);
    }
  }
  document.addEventListener('click',e=>{
    if(!drawer?.hasAttribute('data-fr-open'))return;
    // A profile popup is portalled outside the sidebar. Let Silo run the
    // selected action before dismissing the drawer underneath it.
    if(e.target.closest('[role=menu] [role=menuitem]'))setTimeout(()=>closeMenu(false),0);
    else if(drawer.contains(e.target)&&e.target.closest('a[href]'))closeMenu(false);
  },true);
  document.addEventListener('keydown',e=>{
    if(!drawer?.hasAttribute('data-fr-open')||document.querySelector('dialog[open],[role=menu],[role=dialog]'))return;
    if(e.key==='Escape'){e.preventDefault();e.stopPropagation();closeMenu()}
    if(e.key==='Tab'){
      const nodes=[...drawer.querySelectorAll('a[href],button:not(:disabled),input,[tabindex="0"]')].filter(n=>n.getClientRects().length);
      if(!nodes.length)return;
      if(document.activeElement===nodes[e.shiftKey?0:nodes.length-1]){
        e.preventDefault();nodes[e.shiftKey?nodes.length-1:0].focus();
      }
    }
  },true);
  // Normal resizes are CSS-only. Rebuild the drawer at its breakpoint.
  matchMedia('(min-width:760px)').addEventListener('change',schedule);
  window.addEventListener('furrow-theme',schedule);

  const dressed=new WeakMap();
  function dressCards(page){
    if(!page||!document.documentElement.dataset.frTheme)return;
    // Measure all new cards first. Interleaving data attributes and layout reads
    // forces the browser to recompute the entire shelf for each poster.
    const pending=[];
    for(const card of page.querySelectorAll('.media-card-longpress,.media-card:not(:has(.media-card-longpress))')){
      if(card.closest('.fr-dash')||card.parentElement.closest('.media-card-longpress'))continue;
      const img=card.querySelector('a[href*="/item/"] img,img');
      if(!img||dressed.get(card)===img&&card.querySelector('[data-fr-caption]'))continue;
      dressed.set(card,img);
      const frame=img.closest('[class*="aspect-"],[data-slot=poster],.poster')||img.parentElement;
      const framed=frame!==card&&card.contains(frame)&&!frame.querySelector('p,h3,h4');
      const captions=[];
      let shape;
      const slide=card.closest('.embla__slide');
      if(slide&&!slide.dataset.frShape){
        const aspect=frame.getBoundingClientRect();
        if(aspect.height>0)shape=aspect.width>aspect.height?'wide':'portrait';
      }
      const clip=frame.closest('a[href*="/item/"]');
      // Only label siblings outside the artwork. Keep progress and actions intact.
      for(let node=frame;node&&node!==card&&card.contains(node);node=node.parentElement){
        for(const sibling of node.parentElement.children){
          if(sibling===node||sibling===clip||!sibling.textContent.trim()||
            sibling.matches('button,svg,[role=button],[data-slot=watch-progress],a[href*="/watch/"]')||
            sibling.querySelector('img,button,video,[role=progressbar],a[href*="/watch/"]'))continue;
          if(sibling.matches('p,h3,h4,span,div,a[href*="/item/"]')&&getComputedStyle(sibling).position!=='absolute')
            captions.push(sibling);
        }
      }
      pending.push({card,frame,framed,slide,shape,captions});
    }
    for(const {card,frame,framed,slide,shape,captions} of pending){
      if(framed)frame.dataset.frFrame='';
      card.dataset.frCard='';
      if(shape)slide.dataset.frShape=shape;
      for(const caption of captions)caption.dataset.frCaption='';
    }
  }
  function mount(){
    if(!document.body)return;
    if(joined&&!location.pathname.startsWith('/watch/')){joined=false;tuned()}
    maskEpisodes();
    const host=document.querySelector('main:has(section.section-row)');
    if(location.pathname!=='/'||!host||!getComputedStyle(document.documentElement).getPropertyValue('--furrow-home').trim()){
      if(dashboard){
        document.querySelector('dialog.fr-lab')?.close();
        dashboard.remove();dashboard=null;
        main.classList.remove('fr-cinema');delete main.dataset.frDensity;delete main.dataset.frCards;delete main.dataset.frTone;
        for(const row of sections){row.classList.remove('fr-row','fr-hidden');row.style.order='';row.parentElement?.classList.remove('fr-rows')}
      }
      updateShell(null);dressCards(document.querySelector('main'));
      return;
    }
    if(!dashboard?.isConnected||host!==main){
      if(dashboard)dashboard.remove();
      manual=false;main=host;dashboard=el('div','fr-dash');hero=el('div','fr-hero');editor=el('dialog','fr-editor');editor.setAttribute('aria-label','Home settings');
      editor.onclick=e=>{if(e.target===editor && e.clientX<editor.getBoundingClientRect().left)editor.close()};
      editor.onclose=()=>{if(!editor.open){picker=false;editor.refreshMovies=null}};
      const nav=el('nav','fr-nav');nav.setAttribute('aria-label','Furrow home');
      const browse=button('Browse',()=>main.querySelector('section.fr-row:not(.fr-hidden)')?.scrollIntoView({block:'start'}));
      // Four primary destinations. Tonight's pick, Finish by and Channels live in Plan.
      nav.append(el('strong','fr-grow','Furrow'),browse,button('Plan',plan,'fr-plan-open'),button('Cinema',cinema),button('Customise',()=>{picker=false;if(!editor.open)editor.showModal();edit()}));
      const glyphs=[
        'M3 4h7v7H3z M14 4h7v7h-7z M3 15h7v5H3z M14 15h7v5h-7z',
        'M10 3Q10 11 2 12Q10 13 10 21Q11 13 19 12Q11 11 10 3Z M19 2v6 M16 5h6',
        'M2 5h20v14H2z M9 9l6 3-6 3z',
        'M3 7h5m4 0h9M3 17h10m4 0h4 M8 4v6h4V4z M13 14v6h4v-6z'
      ];
      nav.querySelectorAll('button').forEach((b,i)=>{
        const ns='http://www.w3.org/2000/svg',svg=document.createElementNS(ns,'svg'),path=document.createElementNS(ns,'path');
        svg.setAttribute('viewBox','0 0 24 24');svg.setAttribute('aria-hidden','true');
        path.setAttribute('d',glyphs[i]);svg.append(path);b.prepend(svg);
      });
      nav.insertBefore(el('div','fr-reel'),nav.lastChild);
      const finish=button('',finishBy,'fr-finish');
      finish.append(el('span','','Finish by'),el('strong','','Tonight ↗'));
      dashboard.append(nav,hero,finish,editor);main.prepend(dashboard);
    }
    updateShell(host);
    dressCards(host);
    refresh();
  }
  let route=location.pathname;
  function schedule(){
    if(timer)return;
    timer=requestAnimationFrame(()=>{
      timer=0;route=location.pathname;mount();
    });
  }
  const relevant='main,aside,.sidebar-inner,.section-row,.media-card-longpress,.media-card,[data-episode],[data-episode-id],a[href^="/item/"],a[href^="/watch/"],.fr-dash,.fr-pagebar';
  function affectsLayout(change){
    if(!document.body || change.target.closest?.('.fr-dash,.fr-pagebar,.fr-lab,[role=menu],[role=tooltip]'))return false;
    if(change.target===document.body || !drawer?.isConnected && shell)return true;
    if(change.target.closest?.('h2,.media-card,.media-card-longpress,[data-episode],[data-episode-id]'))return true;
    for(const nodes of [change.addedNodes,change.removedNodes]){
      for(const n of nodes){
        if(n.nodeType===1 && (n.matches(relevant)||n.querySelector(relevant)))return true;
      }
    }
    return !shell && change.target.closest?.('aside,.sidebar-inner');
  }
  // The shared observer already batches per frame, so mount straight away.
  const watch=changes=>{
    if(!timer && (route!==location.pathname || changes.some(affectsLayout))){route=location.pathname;mount()}
  };
  if(window.frHooks)window.frHooks.observe(watch);
  else new MutationObserver(changes=>{
    if(!timer && (route!==location.pathname || changes.some(affectsLayout)))schedule();
  }).observe(document.body,{childList:true,subtree:true});
  window.addEventListener('furrow-items',schedule);
  window.addEventListener('popstate',schedule);
  mount();
})();
