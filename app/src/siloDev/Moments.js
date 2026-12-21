(()=>{
  'use strict';
  const scope=()=>window.frOffline?.scope(),catalogue=window.furrowCatalogue ||= new Map();
  const valid=id=>typeof id==='string'&&/^[\w:.-]{1,200}$/.test(id)&&! /^\.+$/.test(id);
  const current=()=>{if(window.frHooks?.party())return '';try{return decodeURIComponent(location.pathname.match(/^\/watch\/([^/]+)/)?.[1]||'')}catch{return ''}};
  const read=(k,s=localStorage)=>{try{return JSON.parse(s.getItem(k))}catch{return null}};
  let key,db,queue,session,detail={},dialog,body,tab,notice,clock,lastSave=0;
  function ready(){
    const next=scope()?'furrow.studio.1.'+scope():'';
    if(key!==next){
      dialog?.close();key=next;session=null;detail={};
      db=key&&read(key)||{moments:[],recaps:[]};
      queue=key&&read(key,sessionStorage);
      if(queue?.list)setQueue(null);
    }
    return !!key;
  }
  function save(){
    try{localStorage.setItem(key,JSON.stringify(db));lastSave=Date.now();return true}
    catch{message('Storage full. Remove some saved moments.');return false}
  }
  function setQueue(q){queue=q;sessionStorage.setItem(key,JSON.stringify(q))}
  const idOf=x=>x.play_content_id||x.content_id;
  const title=x=>[x.series_title,x.episode_number!=null?'S'+x.season_number+' E'+x.episode_number:'',x.title].filter(Boolean).join(' · ')||idOf(x);
  const stamp=s=>[Math.floor(s/3600),Math.floor(s/60)%60,Math.floor(s)%60].map(x=>String(x).padStart(2,'0')).join(':');
  const finish=s=>new Date(Date.now()+s*1000).toLocaleTimeString([],{hour:'2-digit',minute:'2-digit'});
  function el(tag,value,cls){
    const n=document.createElement(tag);if(value!=null)n.textContent=value;if(cls)n.className=cls;return n;
  }
  function btn(label,action,cls){
    const n=el('button',label,cls);n.type='button';
    n.onclick=async()=>{try{await action()}catch(e){message(e.message)}};return window.frCommandIcon(n);
  }
  function field(label,type='text',value=''){
    const n=el('input');n.type=type;n.placeholder=label;n.ariaLabel=label;n.value=value;n.maxLength=120;return n;
  }
  function line(...children){const n=el('div',null,'fs-line');n.append(...children);return n}
  function message(s){
    if(dialog?.open){notice.textContent=s;return}
    const toast=el('div',s,'fs-toast');(document.fullscreenElement||document.body).append(toast);setTimeout(()=>toast.remove(),3500);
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
  function render(name){
    tab=name;body.replaceChildren();notice.textContent='';
    show(el('h2',name));body.scrollTop=0;
    if(!ready()){info('Select a Silo profile first.');return}
    if(queue?.clips)show(btn('Stop automatic playback',()=>{setQueue(null);render(name)}));
    pages[name]();
  }
  function open(name){
    ready();
    if(!dialog){
      dialog=el('dialog',null,'fr-context');
      body=el('div',null,'fs-body');notice=el('output');
      dialog.append(body,notice,btn('Close',()=>dialog.close(),'fs-close'));
      dialog.onclick=e=>{if(e.target===dialog)dialog.close()};
    }
    if(!dialog.open){
      (document.fullscreenElement||document.body).append(dialog);
      dialog.showModal();
    }
    dialog.ariaLabel=name;render(name);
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
  const pages={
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
    'My Moments':moments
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
      if(session?.recap)save();
      if(queue&&queue.id!==id)setQueue(null);
      session={id,at:now,time,paused:true};detail={...catalogue.get(id),content_id:id};
      const started=session;
      frOffline.playbackTitle(id).then(x=>{if(session===started&&x.content_id===id)detail={...detail,...x}}).catch(()=>{});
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
      if(s.recap&&now-lastSave>10000)save();
    }
    if(ended){
      if(s.recap)save()
      return {};
    }
    if(paused&&duration>time){
      if(!s.pauseAt){s.pauseAt=now;if(s.recap)save()}
      const left=duration-time,wait=db.timer?Math.ceil(db.timer*60-(now-s.pauseAt)/1000):0;
      if(db.timer&&wait<=0){s.pauseAt=0;return {resume:true}}
      return {status:stamp(left)+' left   ·   Finish '+finish(left+wait)+(wait?'   ·   Resume in '+stamp(wait):'')};
    }
    s.pauseAt=0;return {};
  }
  function release(){if(session?.recap&&ready())save();session=null;detail={}}
  const video=()=>document.querySelector('video');
  function webTick(v){
    if(!current()||!v?.readyState||v.error||!Number.isFinite(v.duration)){clock?.remove();return}
    const quote=[...v.textTracks].map(t=>t.activeCues?.[0]?.text).find(Boolean);
    const a=tick(v.currentTime,v.duration,v.paused,v.ended,quote);
    if(a.seek!=null){v.currentTime=a.seek;if(v.ended)v.play().catch(()=>{})}
    if(a.resume)v.play().catch(()=>{});
    if(a.stop)v.pause();
    if(!a.status||v.duration-v.currentTime<1||dialog?.open){clock?.remove();return}
    if(!clock){
      clock=el('div',null,'fs-toast fr-paused');
      clock.append(el('span'),btn('Save moment',()=>message(mark(video().currentTime,'')?'Moment saved':'Unable to save moment')),
        btn('Moments',()=>open('My Moments')),btn('Intermission',()=>open('Smart Intermission')));
    }
    clock.firstChild.textContent=a.status;
    const parent=document.fullscreenElement||document.body;
    if(clock.parentElement!==parent)parent.append(clock);
  }
  let timer;
  function monitor(e){
    if(e.target!==video()||!current())return;
    clearInterval(timer);webTick(e.target);
    if(!e.target.ended)timer=setInterval(()=>{
      if(!current()||!e.target.isConnected){clearInterval(timer);clock?.remove();release();return}
      webTick(e.target);
    },500);
  }
  for(const event of ['playing','pause','ended','seeked'])document.addEventListener(event,monitor,true);
  document.addEventListener('keydown',e=>{
    if(dialog?.open||e.repeat||e.altKey||e.ctrlKey||e.metaKey||e.target.isContentEditable||e.target.matches?.('input,textarea,select')||!current())return;
    const v=video();if(!v)return;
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
  window.frMoments={open,tick,mark,release};
})();
