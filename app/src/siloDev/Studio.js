(()=>{
  'use strict';
  const scope=()=>window.frOffline?.scope(),catalogue=window.furrowCatalogue ||= new Map();
  const valid=id=>typeof id==='string'&&/^[\w:.-]{1,200}$/.test(id)&&! /^\.+$/.test(id);
  const current=()=>{try{return decodeURIComponent(location.pathname.match(/^\/watch\/([^/]+)/)?.[1]||'')}catch{return ''}};
  const read=(k,s=localStorage)=>{try{return JSON.parse(s.getItem(k))}catch{return null}};
  let key,db,queue,session,detail={},dialog,body,tab,notice,clock,lastSave=0;
  let completed=new Set();
  function ready(){
    const next=scope()?'furrow.studio.1.'+scope():'';
    if(key!==next){
      dialog?.close();key=next;session=null;detail={};
      db=key&&read(key)||{moments:[],logs:[],lists:[],paths:[],recaps:[],episodes:[]};
      completed=new Set(db.logs.filter(l=>l.done).map(l=>l.id));
      queue=key&&read(key,sessionStorage);
    }
    return !!key;
  }
  function save(){
    try{localStorage.setItem(key,JSON.stringify(db));lastSave=Date.now();return true}
    catch{message('Storage full. Remove some saved moments.');return false}
  }
  function setQueue(q){queue=q;sessionStorage.setItem(key,JSON.stringify(q))}
  const names=x=>[x].flat().map(v=>typeof v==='string'?v:v?.name||v?.title).filter(Boolean);
  const idOf=x=>x.play_content_id||x.content_id;
  const title=x=>[x.series_title,x.episode_number!=null?'S'+x.season_number+' E'+x.episode_number:'',x.title].filter(Boolean).join(' · ')||idOf(x);
  const mins=x=>Math.ceil(x.duration_seconds/60||Number(x.runtime)||0);
  const seen=x=>!!(x.user_state?.played||x.user_state?.watched_count||completed.has(idOf(x)));
  const items=()=>[...new Map([...db.episodes,...catalogue.values()].filter(x=>valid(idOf(x))).map(x=>[idOf(x),x])).values()];
  const stamp=s=>[Math.floor(s/3600),Math.floor(s/60)%60,Math.floor(s)%60].map(x=>String(x).padStart(2,'0')).join(':');
  const finish=s=>new Date(Date.now()+s*1000).toLocaleTimeString([],{hour:'2-digit',minute:'2-digit'});
  function el(tag,value,cls){
    const n=document.createElement(tag);if(value!=null)n.textContent=value;if(cls)n.className=cls;return n;
  }
  function btn(label,action,cls){
    const n=el('button',label,cls);n.type='button';
    n.onclick=async()=>{try{await action()}catch(e){message(e.message)}};return n;
  }
  function field(label,type='text',value=''){
    const n=el('input');n.type=type;n.placeholder=label;n.ariaLabel=label;n.value=value;n.maxLength=120;return n;
  }
  function select(label,values){
    const n=el('select');n.ariaLabel=label;
    values.forEach(x=>n.add(new Option(x,x)));return n;
  }
  function line(...children){const n=el('div',null,'fs-line');n.append(...children);return n}
  function message(s){
    if(dialog?.open){notice.textContent=s;return}
    const toast=el('div',s,'fs-toast');document.body.append(toast);setTimeout(()=>toast.remove(),3500);
  }
  function show(...nodes){body.append(...nodes)}
  function info(s){show(el('p',s))}
  function play(id,options={}){
    if(!valid(id)||!ready())throw Error('Select a playable title.');
    sessionStorage.removeItem('furrow.tuned.v1');
    setQueue({...options,id});dialog?.close();
    const route='/watch/'+encodeURIComponent(id).replaceAll('%3A',':');
    if(session?.leaving)location.replace(route);else location.assign(route);
  }
  function launch(x){
    if(x.type==='series'&&!x.play_content_id)location.assign('/item/'+encodeURIComponent(x.content_id));
    else play(idOf(x));
  }
  function card(x){
    const label=el('strong',title(x));
    label.append(el('small',[x.year,mins(x)?mins(x)+' min':'',...names(x.genres),seen(x)?'Watched':''].filter(Boolean).join('  ·  ')));
    return line(label,btn(x.type==='series'&&!x.play_content_id?'Details':'Play',()=>launch(x)));
  }
  function render(name){
    tab=name;body.replaceChildren();notice.textContent='';
    dialog.querySelectorAll('nav button').forEach(n=>n.setAttribute('aria-pressed',n.textContent===name));
    show(el('h2',name));body.scrollTop=0;
    if(!ready()){info('Select a Silo profile and load your library first.');return}
    if(queue?.list||queue?.clips)show(btn('Stop automatic playback',()=>{setQueue(null);render(name)}));
    pages[name]();
  }
  function open(name='Furrow Mixes'){
    ready();
    if(!dialog){
      dialog=el('dialog',null,'fs-studio');
      const nav=el('nav');nav.append(el('strong','Furrow  /  Studio'));
      for(const k of Object.keys(pages))nav.append(btn(k,()=>render(k)));
      body=el('div',null,'fs-body');notice=el('output');
      dialog.append(nav,body,notice,btn('Close',()=>dialog.close(),'fs-close'));
      document.body.append(dialog);
    }
    dialog.showModal();render(name);
  }
  function mixes(){
    const all=items(),watched=all.filter(seen),fresh=all.filter(x=>!seen(x));
    const started=new Set(db.logs.map(l=>l.id));
    const lately=new Set(db.logs.filter(l=>Date.now()-l.at<90*86400000).map(l=>l.id));
    const recent=db.logs.at(-1),favs=new Set(watched.flatMap(x=>names(x.directors)));
    const remaining=new Map();
    for(const x of db.episodes)if(!seen(x))remaining.set(x.series_id,1+(remaining.get(x.series_id)||0));
    const groups={
      'Forgotten favourites':watched.filter(x=>!lately.has(idOf(x))&&x.user_state?.watched_count>1),
      'Short & brilliant':fresh.filter(x=>mins(x)>0&&mins(x)<=100&&x.rating>=8),
      'Hidden gems':fresh.filter(x=>x.rating>=7&&x.popularity<30),
      '90s weekend':all.filter(x=>x.year>=1990&&x.year<2000),
      ['Because you watched '+(recent?.title||'recent picks')]:fresh.filter(x=>recent&&idOf(x)!==recent.id&&names(x.genres).some(g=>recent.genres.includes(g))),
      'You started these':fresh.filter(x=>x.position_seconds>0||started.has(idOf(x))),
      'Under 90 minutes':fresh.filter(x=>mins(x)>0&&mins(x)<90),
      'Worth watching again':watched,
      'One season wonders':all.filter(x=>x.season_count===1),
      'From your favourite directors':fresh.filter(x=>names(x.directors).some(d=>favs.has(d))),
      'Only one episode left':db.episodes.filter(x=>!seen(x)&&remaining.get(x.series_id)===1),
      'Recently added & already popular':all.filter(x=>Date.parse(x.added_at)>Date.now()-30*86400000&&x.popularity>=50)
    };
    info('Based on loaded Silo titles and local viewing. Load shows in Shuffle to include full seasons.');
    const list=select('Mix',Object.keys(groups).filter(k=>groups[k].length));
    if(!list.length){info('Browse more library rows to unlock mixes.');return}
    const results=el('div');show(list,results);
    list.onchange=()=>results.replaceChildren(...groups[list.value].map(card));list.onchange();
  }
  function choose(list,recent=[]){
    const included=new Set(list.ids);
    const pool=db.episodes.filter(x=>included.has(idOf(x))&&(list.filter==='All'||seen(x)===(list.filter==='Watched')));
    let blocked=new Set(recent);
    while(pool.length){
      const eligible=pool.filter(x=>!blocked.has(idOf(x)));
      if(eligible.length)return idOf(eligible[Math.floor(Math.random()*eligible.length)]);
      recent=recent.slice(1);blocked=new Set(recent);
    }
  }
  function shuffle(){
    for(const l of db.lists)show(line(el('strong',l.name+' · '+l.filter),btn('Shuffle',()=>{
      const id=choose(l);if(!id)throw Error('No matching episodes left.');
      play(id,{list:l,recent:[id],seek:0});
    }),btn('Delete',()=>{db.lists.splice(db.lists.indexOf(l),1);save();render(tab)})));
    const shows=new Map();
    for(const x of items()){
      const id=x.series_id||(x.type==='series'||x.content_id?.startsWith('series:')?x.content_id:null);
      if(valid(id))shows.set(id,x.series_title||x.title||id);
    }
    info('Load shows, then tick the seasons or episodes to include. Shuffle skips marked intros and credits and avoids the last five picks when possible.');
    if(!shows.size){info('Browse a series first.');return}
    const pick=select('Series',[...shows.values()]),owner=key;
    show(line(pick,btn('Load episodes',async()=>{
      const series=[...shows.keys()][pick.selectedIndex],series_title=pick.value;
      message('Loading seasons…');
      const rows=await frOffline.studio(series,true);
      if(!ready()||owner!==key)return;
      if(!rows.length)throw Error('No episodes available.');
      db.episodes=db.episodes.filter(x=>x.series_id!==series).concat(rows.map(x=>({...x,series_title})));
      save();if(tab==='Furrow Shuffle')render(tab);
    })));
    if(!db.episodes.length)return;
    const name=field('Playlist name'),filter=select('Include',['All','Watched','Unwatched']);
    show(line(name,filter,btn('Save playlist',()=>{
      const ids=[...body.querySelectorAll('[data-episode]:checked')].map(n=>n.value);
      if(!name.value.trim()||!ids.length)throw Error('Name the playlist and select episodes.');
      db.lists=db.lists.filter(l=>l.name!==name.value);
      db.lists.push({name:name.value,ids,filter:filter.value});save();render(tab);
    })));
    const seasons=new Map();
    for(const x of db.episodes){
      const k=x.series_id+'/'+x.season_number;
      if(!seasons.has(k)){
        const section=el('details'),head=el('summary',x.series_title+' · Season '+x.season_number);
        section.append(head,btn('Toggle season',()=>{
          const checks=[...section.querySelectorAll('input')],on=checks.some(n=>!n.checked);
          checks.forEach(n=>n.checked=on);
        }));seasons.set(k,section);show(section);
      }
      const box=field(title(x),'checkbox',idOf(x));box.dataset.episode='';
      const label=el('label');label.append(box,title(x),seen(x)?'  ✓':'');seasons.get(k).append(label);
    }
  }
  function franchise(){
    const all=items(),paths=new Map(db.paths.map(p=>[p.name,p]));
    for(const x of all){
      if(!x.collection_name)continue;
      if(!paths.has(x.collection_name))paths.set(x.collection_name,{name:x.collection_name,rows:[]});
      const p=paths.get(x.collection_name);
      if(!p.rows.some(r=>r.id===idOf(x)))p.rows.push({id:idOf(x),name:title(x),year:x.release_date||x.year,story:x.chronological_order,rank:x.recommended_order});
    }
    info('Use Silo collections or build a timeline across films and shows. Add unavailable titles by name. Set story and recommended positions below.');
    const name=field('Franchise name');
    show(line(name,btn('Create timeline',()=>{
      if(!name.value.trim()||paths.has(name.value))throw Error('Choose a unique name.');
      db.paths.unshift({name:name.value,rows:[]});save();render(tab);
    })));
    if(!paths.size)return;
    const pick=select('Franchise',[...paths.keys()]),sort=select('Order',['Release','Chronological','Recommended']);
    const add=select('Title',['Missing title',...all.map(title)]),missing=field('Missing title'),year=field('Year','number');
    function store(p){if(!db.paths.includes(p))db.paths.push(p);save();draw()}
    const timeline=el('div');
    show(line(pick,sort),line(add,missing,year,btn('Add title',()=>{
      const p=paths.get(pick.value),x=all[add.selectedIndex-1];
      if(!x&&!missing.value.trim())throw Error('Enter a missing title.');
      p.rows.push({id:x&&idOf(x),name:x?title(x):missing.value,year:year.value||x?.year});store(p);
    })),timeline);
    function draw(){
      timeline.replaceChildren();
      const p=paths.get(pick.value),k=['year','story','rank'][sort.selectedIndex];
      const rows=p.rows.slice().sort((a,b)=>String(a[k]||99999).localeCompare(String(b[k]||99999),undefined,{numeric:true}));
      const find=r=>all.find(x=>idOf(x)===r.id),done=r=>find(r)&&seen(find(r)),next=rows.find(r=>find(r)&&!done(r));
      timeline.append(el('p',rows.filter(done).length+' / '+rows.length+' watched'));
      if(next)timeline.append(btn('Continue franchise · '+next.name,()=>launch(find(next))));
      for(const r of rows){
        const row=line(el('strong',(done(r)?'✓ ':'')+r.name+(!find(r)?' · Missing':'')));
        for(const [prop,label] of [['year','Year'],['story','Story'],['rank','Recommended']]){
          const f=field(label,'number',String(r[prop]||'').split('-')[0]);f.onchange=()=>{r[prop]=+f.value;store(p)};row.append(f);
        }
        if(find(r))row.append(btn('Play',()=>launch(find(r))));
        row.append(btn('Remove',()=>{p.rows.splice(p.rows.indexOf(r),1);store(p)}));timeline.append(row);
      }
    }
    pick.onchange=sort.onchange=draw;draw();
  }
  function together(){
    const people=[],films=items().filter(x=>x.type!=='series'&&!x.episode_number);
    const genres=[...new Set(films.flatMap(x=>names(x.genres)))].sort();
    function turn(){
      body.replaceChildren(el('h2','Viewer '+(people.length+1)));
      info('Pass the screen after each vote. Mark anything you have already watched.');
      const genre=select('Genre',['Any genre',...genres]),limit=field('Max minutes','number'),checks=new Map();
      function vote(){
        people.push({genre:genre.value,max:+limit.value||Infinity,seen:new Set([...checks].filter(([,c])=>c.checked).map(([x])=>x))});
      }
      show(line(genre,limit,btn('Next viewer',()=>{vote();turn()})));
      if(people.length)show(btn('Find a match',()=>{
        vote();body.replaceChildren(el('h2','Group picks'));
        const score=x=>people.filter(p=>p.genre==='Any genre'||names(x.genres).includes(p.genre)).length;
        const picks=films.filter(x=>!people.every(p=>p.seen.has(x))&&people.every(p=>p.max===Infinity||mins(x)>0&&mins(x)<=p.max))
          .sort((a,b)=>score(b)-score(a));
        if(!picks.length)info('No matches. Try a longer runtime.');
        picks.slice(0,10).forEach(x=>{const row=card(x);row.append(el('small',score(x)+' / '+people.length+' genre votes'));show(row)});
      }));
      films.forEach(x=>{
        const c=field(title(x),'checkbox');c.checked=!people.length&&seen(x);checks.set(x,c);
        const label=el('label');label.append(c,title(x));show(label);
      });
    }
    turn();
  }
  function director(x,t){
    const scene=x.scenes?.find?.(s=>s.start_seconds<=t&&s.end_seconds>t)||{};
    const lines=[];
    for(const k of ['directors','cast','actors','locations','filming_locations','trivia','soundtrack']){
      const values=[scene[k]||x[k]].flat().filter(v=>v&&(v.start_seconds==null||v.start_seconds<=t&&(!v.end_seconds||v.end_seconds>t)))
        .map(v=>[names(v)[0]||v.actor||v.text,v.character||v.artist].filter(Boolean).join(' · ')).filter(Boolean);
      if(values.length)lines.push(k.replace('_',' ')+' · '+values.join(', '));
    }
    return [title(x)||current(),...lines.length?lines:['No extra credits from Silo for this scene.']].join('\n');
  }
  function moments(){
    info('Press B during playback to save a moment. Add a note here.');
    for(const m of db.moments){
      const note=field('Optional note','text',m.note);note.onchange=()=>{m.note=note.value;save()};
      const row=line(el('strong',m.title+' · '+stamp(m.time)),note,btn('Revisit',()=>play(m.id,{seek:m.time})),
        btn('Delete',()=>{db.moments.splice(db.moments.indexOf(m),1);save();render(tab)}));
      if(m.image?.startsWith('data:image/jpeg;base64,')){const img=el('img');img.src=m.image;row.prepend(img)}
      show(row);
    }
  }
  function insights(){
    const period=select('Report',['This month','Furrow Wrapped · '+new Date().getFullYear(),...new Set(db.logs.map(l=>new Date(l.at).getFullYear().toString()))]);
    const report=el('div');show(period,report);
    info('Local Studio activity · Most recent 3,000 sessions. Series completion uses seasons loaded in Shuffle.');
    period.onchange=()=>{
      const now=new Date(),logs=db.logs.filter(l=>{
        const d=new Date(l.at);
        return period.selectedIndex?period.value.endsWith(d.getFullYear()):d.getMonth()===now.getMonth()&&d.getFullYear()===now.getFullYear();
      });
      const top=values=>{
        const counts=new Map();
        for(const v of values)counts.set(v,(counts.get(v)||0)+1);
        return [...counts].sort((a,b)=>b[1]-a[1])[0]?.[0]||'—';
      };
      const done=logs.filter(l=>l.done),series=new Set(done.map(l=>l.series).filter(Boolean));
      const count=episodic=>new Set(done.filter(l=>!!l.series===episodic).map(l=>l.id)).size;
      report.replaceChildren(el('h3',Math.floor(logs.reduce((s,l)=>s+l.seconds,0)/60)+' minutes watched'));
      for(const [label,value] of [
        ['Films finished',count(false)],['Episodes finished',count(true)],['Favourite genre',top(logs.flatMap(l=>l.genres))],
        ['Busiest day',top(logs.map(l=>new Date(l.at).toLocaleDateString([],{weekday:'long'})))],
        ['Longest session',stamp(Math.max(0,...logs.map(l=>l.seconds)))],
        ['Series completed',[...series].filter(id=>{const eps=db.episodes.filter(x=>x.series_id===id);return eps.length&&eps.every(seen)}).length],
        ['Most visited',top(logs.map(l=>l.title))]
      ])report.append(line(el('strong',label),el('b',value)));
    };
    period.onchange();
  }
  const pages={
    'Furrow Mixes':mixes,'Furrow Shuffle':shuffle,'Franchise Navigator':franchise,'Watch Together Picks':together,
    'Previously On':()=>{
      info('A short replay from your most recently watched episode. Only sections you played are included. Replays may update your Silo resume point.');
      const r=db.recaps[0];
      if(!r){info('Watch an episode for at least five seconds first.');return}
      show(btn('Replay · '+r.title,()=>play(r.id,{clips:r.clips,seek:r.clips[0].from})));
      for(const c of r.clips)info(stamp(c.from)+'  –  '+stamp(c.to)+'   '+c.quote);
    },
    'Smart Intermission':()=>{
      info('Pause to see remaining time and revised finish. Set an optional automatic resume timer in minutes. Zero leaves playback paused.');
      const n=field('Minutes','number',db.timer||0);n.min=0;n.max=120;
      show(line(n,btn('Save timer',()=>{db.timer=Math.min(120,Math.max(0,+n.value));save();message('Timer saved')})));
    },
    'Director’s View':()=>info(current()?director(detail,session?.time||0):'Press F9 during playback for scene notes and credits supplied by Silo.'),
    'Cinema Automation':()=>{
      info('Configure automatic fullscreen, audio and local WLED lighting for native playback on this PC.');
      show(btn('Configure cinema',()=>window.open('#furrow-routine')));
    },
    'My Moments':moments,'Furrow Insights':insights
  };
  function mark(time,image){
    const id=current();if(!ready()||!valid(id))return false;
    db.moments.unshift({id,title:title(detail)||id,time,image,note:''});
    if(save())return true;
    db.moments[0].image='';if(save())return true;
    db.moments.shift();return false;
  }
  function tick(time,duration,paused,ended,quote='',now=Date.now()){
    const id=current();
    if(!ready()||!valid(id))return {};
    if(session?.id!==id){
      if(session?.log)save();
      if(queue&&queue.id!==id)setQueue(null);
      session={id,at:now,time,paused:true};detail={...db.episodes.find(x=>idOf(x)===id),...catalogue.get(id),content_id:id};
      const started=session;
      frOffline.studio(id).then(x=>{if(session===started&&x.content_id===id)detail={...detail,...x}}).catch(()=>{});
    }
    const s=session,dt=(now-s.at)/1000,step=time-s.time;
    const running=!s.paused&&dt>0&&dt<4&&step>0&&step<=dt*3+.2;
    Object.assign(s,{time,at:now,paused});
    if(s.leaving)return {};
    if(queue?.seek!=null&&!(duration>0))return {};
    if(queue?.seek!=null){
      const seek=queue.seek;delete queue.seek;setQueue(queue);s.paused=true;return {seek};
    }
    if(queue?.clips){
      const clip=queue.clips[0];
      if(time>=clip.to||ended){
        queue.clips.shift();
        if(!queue.clips.length){setQueue(null);s.leaving=true;location.assign('/');return {stop:true}}
        setQueue(queue);return {seek:queue.clips[0].from};
      }
    }
    if(running&&!queue?.clips){
      if(!s.log){
        s.log={id,at:now,seconds:0};db.logs.push(s.log);
        if(db.logs.length>3000)db.logs.shift();
      }
      Object.assign(s.log,{title:title(detail),series:detail.series_id,genres:names(detail.genres)});
      s.log.seconds+=dt;
      if(detail.series_id){
        if(!s.clip||Math.abs(s.clip.to-(time-step))>.5||s.clip.to-s.clip.from>=10)
          s.clip={from:time-step,to:time,quote:''};
        s.clip.to=time;
        if(quote)s.clip.quote=quote.slice(0,200);
        if(s.clip.to-s.clip.from>=5){
          if(!s.recap){
            s.recap={id,title:title(detail),clips:[]};db.recaps=[s.recap];
          }
          const clips=s.recap.clips;
          if(!clips.includes(s.clip)){
            if(clips.length>1&&s.clip.from-clips.at(-1).from<90)clips.pop();
            clips.push(s.clip);if(clips.length>3)clips.splice(1,1);
          }
        }
      }
      if(now-lastSave>10000)save();
    }
    const {intro,credits}=detail;
    if(queue?.list&&!paused&&time>=intro?.start_seconds&&time<intro.end_seconds-.5)return {seek:intro.end_seconds};
    if(ended||queue?.list&&credits?.start_seconds>0&&time>=credits.start_seconds){
      if(s.log){s.log.done=true;completed.add(id);save()}
      if(queue?.list){
        const next=choose(queue.list,queue.recent);
        if(next){
          s.leaving=true;
          play(next,{list:queue.list,recent:[...queue.recent,next].slice(-5),seek:0});return {stop:true};
        }
        setQueue(null);
      }
      return {};
    }
    if(paused&&duration>time){
      if(!s.pauseAt){s.pauseAt=now;if(s.log)save()}
      const left=duration-time,wait=db.timer?Math.ceil(db.timer*60-(now-s.pauseAt)/1000):0;
      if(db.timer&&wait<=0){s.pauseAt=0;return {resume:true}}
      return {status:stamp(left)+' left   ·   Finish '+finish(left+wait)+(wait?'   ·   Resume in '+stamp(wait):'')};
    }
    s.pauseAt=0;return {};
  }
  function release(){if(session?.log&&ready())save();session=null;detail={}}
  const video=()=>document.querySelector('video');
  function webTick(v){
    if(window.frClock||!current()||!v?.readyState||!Number.isFinite(v.duration)){clock?.remove();return}
    const quote=[...v.textTracks].map(t=>t.activeCues?.[0]?.text).find(Boolean);
    const a=tick(v.currentTime,v.duration,v.paused,v.ended,quote);
    if(a.seek!=null){v.currentTime=a.seek;if(v.ended)v.play().catch(()=>{})}
    if(a.resume)v.play().catch(()=>{});
    if(a.stop)v.pause();
    if(!a.status){clock?.remove();return}
    clock ||= el('div',null,'fs-toast');clock.textContent=a.status+'   ·   B  Save moment   ·   F9  Credits';
    if(!clock.isConnected)(document.fullscreenElement||document.body).append(clock);
  }
  let timer;
  function monitor(e){
    if(e.target!==video()||!current()||window.frClock)return;
    clearInterval(timer);webTick(e.target);
    if(!e.target.ended)timer=setInterval(()=>{
      if(!current()||window.frClock||!e.target.isConnected){clearInterval(timer);clock?.remove();if(!window.frClock)release();return}
      webTick(e.target);
    },500);
  }
  for(const event of ['playing','pause','ended','seeked'])document.addEventListener(event,monitor,true);
  document.addEventListener('keydown',e=>{
    if(dialog?.open||e.repeat||e.altKey||e.ctrlKey||e.metaKey||e.target.isContentEditable||e.target.matches?.('input,textarea,select')||!current()||window.frClock)return;
    const v=video();if(!v)return;
    if(e.key==='F9'){open('Director’s View');e.preventDefault()}
    if(e.key.toLowerCase()==='b'){
      e.preventDefault();let image='';
      try{
        const c=el('canvas');c.width=160;c.height=90;c.getContext('2d').drawImage(v,0,0,160,90);
        image=c.toDataURL('image/jpeg',.65);
      }catch{}
      message(mark(v.currentTime,image)?'Saved to My Moments':'Unable to save moment');
    }
  },true);
  window.addEventListener('pagehide',release);
  window.addEventListener('furrow-profile-leaving',()=>{
    release();dialog?.close();clock?.remove();clearInterval(timer);
    if(key)sessionStorage.removeItem(key);
    key=null;queue=null;db=null;
  });
  window.frStudio={open,tick,mark,release,credits:()=>director(detail,session?.time||0)};
})();
