// Installed only by the desktop host on a recognised Omega origin.
(()=>{
  if(window.frOmega||window!==top)return;
  const catalogue=new Map(),limit=5000;
  const identity=()=>window.frOffline?.scope();
  const safe=id=>typeof id==='string'&&/^[\w:.-]{1,200}$/.test(id)&&!/^\.+$/.test(id);
  const normal=s=>s.trim().normalize('NFKC').replace(/\s+/g,' ').toLowerCase();
  let owner,db,stored,dialog,content,notice,menu,tab,filter='All',busy=false,dirty=false,flush;
  function reset(){
    stopMonitor?.();
    clearTimeout(flush);
    if(dirty)save();
    dialog?.close();dialog?.remove();dialog=content=notice=null;
    owner=db=stored=null;dirty=busy=false;filter='All';catalogue.clear();badge();
  }
  function ready(){
    const id=identity();
    if(owner&&owner!==id)reset();
    if(!id)return false;
    if(!owner){
      owner=id;stored='furrow.omega.radar.v1.'+id;
      try{db=JSON.parse(localStorage.getItem(stored))}catch{}
      db ||= {started:0,known:{},events:[],wanted:[],shows:[]};
    }
    return true;
  }
  const unseen=()=>db?.events.filter(e=>!e.read).length||0;
  function badge(){
    if(menu)menu.textContent='Ω   Omega Hub'+(unseen()?'   ·   '+unseen()+' new':'');
  }
  function save(){
    clearTimeout(flush);
    try{localStorage.setItem(stored,JSON.stringify(db));dirty=false}
    catch{dirty=true;if(notice)notice.textContent='Storage full. Radar changes are temporary.'}
    badge();
  }
  function quality(row){
    const levels=Array.isArray(row.formats)?row.formats.map(quality):[];
    const width=Number(row.video_width||row.width);
    const value=String(row.resolution||'');
    const height=Number(row.video_height||row.height||value.match(/(?:^|x)(\d{3,4})p?$/i)?.[1]);
    if(levels.includes(2)||width>=3840||row.is_4k===true||height>=2160||/\b(4k|uhd)\b/i.test(value))return 2;
    return levels.includes(1)||row.is_4k===false||height>0||width>0||/^(hd|fhd|sd)$/i.test(value)?1:0;
  }
  function alert(kind,id,title){
    db.events.unshift({kind,id,title,at:Date.now(),read:false});
    db.events.length=Math.min(200,db.events.length);
  }
  function observe(rows,baseline=false){
    if(!ready()||!Array.isArray(rows))return;
    for(const x of rows){
      const id=x.content_id;
      if(!safe(id))continue;
      const row={...catalogue.get(id),...x},q=quality(x)||quality(row);
      catalogue.set(id,row);
      if(!db.started)continue;
      const key='id:'+id,previous=db.known[key];
      const show=row.series_title||'',name=row.title||show;
      if(!name)continue;
      const label=row.episode_number!=null?
        (show||name)+' · S'+row.season_number+' E'+row.episode_number:name;
      if(previous===1&&q===2)alert('4K upgrades',id,label);
      let found=false;
      for(const w of db.wanted){
        if(!w.id&&normal(w.name)===normal(name)&&(!w.year||w.year===String(row.year))){
          w.id=id;found=true;alert('Requested',id,label);
        }
      }
      if(!baseline&&!found&&previous==null&&row.episode_number==null)alert('First seen',id,label);
      if(previous!=null)delete db.known[key];
      db.known[key]=Math.max(previous||0,q);
    }
    if(catalogue.size>limit)for(const id of [...catalogue.keys()].slice(0,-limit))catalogue.delete(id);
    if(!db.started)return;
    const keys=Object.keys(db.known);
    for(let i=0;i<keys.length-limit;i++)delete db.known[keys[i]];
    dirty=true;clearTimeout(flush);flush=setTimeout(save,500);badge();
    if(dialog?.open&&tab==='Feed')render();
  }
  function start(){
    if(!db.started){db.started=Date.now();observe([...catalogue.values()],true);save()}
  }
  // Only complete season responses can establish a gap. Never infer an episode
  // was removed from a partial home row or a failed request.
  async function scan(show){
    const context=db;
    notice.textContent='';
    busy=true;render();
    try{
      const rows=await frOffline.studio(show.id,true);
      if(!ready()||context!==db)return;
      if(!rows.length)throw Error('No episodes returned. Try again later.');
      const seasons=new Map(),current=[],holes=[];
      for(const row of rows){
        const s=row.season_number,n=row.episode_number;
        if(!Number.isInteger(s)||s<=0||!Number.isInteger(n)||n<1||n>10000)continue;
        if(!seasons.has(s))seasons.set(s,new Set());
        seasons.get(s).add(n);
        const code='S'+s+' E'+n;
        current.push(code);
        if(show.checked&&!show.episodes.includes(code))
          alert('Episodes',row.content_id,show.name+' · '+code+(show.gaps.includes(code)?' · Gap filled':''));
      }
      if(!current.length)throw Error('No numbered episodes returned.');
      for(const [s,nums] of seasons){
        const last=Math.max(...nums);
        for(let i=1;i<last;i++)if(!nums.has(i))holes.push('S'+s+' E'+i);
      }
      show.episodes=current;show.gaps=holes;show.checked=Date.now();
      observe(rows.map(x=>({...x,series_title:show.name})),true);save();
    }catch(e){if(context===db)notice.textContent=e.message}
    finally{if(context===db){busy=false;render()}}
  }
  function el(tag,text,cls){
    const n=document.createElement(tag);if(cls)n.className=cls;if(text!=null)n.textContent=text;return n;
  }
  function button(label,fn,cls){
    const b=el('button',label,cls);b.type='button';b.onclick=fn;return b;
  }
  function row(...nodes){const r=el('div',null,'fo-row');r.append(...nodes);return r}
  function label(name,sub){
    const n=el('strong',name);n.append(el('small',sub));return n;
  }
  function openItem(id){
    return button('View title',()=>{
      if(!safe(id))return;
      dialog.close();location.assign('/item/'+encodeURIComponent(id).replaceAll('%3A',':'));
    });
  }
  const date=ms=>new Date(ms).toLocaleString([],{day:'numeric',month:'short',hour:'2-digit',minute:'2-digit'});
  const info=t=>content.append(el('p',t));
  function events(rows){
    for(const e of rows){
      const r=row(label(e.title,e.kind+'  ·  '+date(e.at)),openItem(e.id));
      if(!e.read)r.classList.add('fo-new');
      content.append(r);
    }
  }
  let stopMonitor;
  function streams(){
    const panel=el('section',null,'fo-monitor');
    const heading=el('h2','Omega Stream Monitor');
    const limit=el('select');limit.ariaLabel='Omega plan limit';
    limit.add(new Option('Set plan limit',''));
    for(const n of [3,5])limit.add(new Option(n+' streams',String(n)));
    limit.value=String(db.planLimit||'');
    const refresh=button('Refresh',check),status=el('small','Checking Silo…');
    status.setAttribute('role','status');
    const summary=el('div',null,'fo-usage'),devices=el('div');
    panel.append(row(heading,limit,refresh),summary,status,devices,
      el('p','Only playback visible to your Silo profile appears here. Paused streams may still count. Other Omega apps can use the same allowance, so remaining slots are an estimate. Set your limit from your Omega plan.'));
    content.append(panel);
    let data,timer,request,stopped=false;
    function draw(){
      if(!data)return;
      const n=data.items.length,paused=data.items.filter(x=>x.paused).length;
      const cap=Number(limit.value),left=Math.max(0,cap-n);
      const count=el('strong',n+(data.partial?'+':'')+(cap?' / '+cap:''));
      const text=label('Silo streams', (n-paused)+' playing  ·  '+paused+' paused');
      const head=row(count,text);
      if(cap){
        const bar=el('progress');bar.max=cap;bar.value=Math.min(n,cap);bar.ariaLabel='Visible streams versus plan limit';
        const warning=n>=cap?'Plan limit reached':data.partial?'Partial list':left===1?'Only 1 slot left (estimated)':left+' slots left (estimated)';
        const note=el('b',warning);
        if(left<=1)note.className='fo-warning';
        head.append(note);summary.replaceChildren(head,bar);
      }else summary.replaceChildren(head);
      devices.replaceChildren();
      if(!n&&!data.partial)devices.append(el('p','No playback reported by Silo.'));
      for(const x of data.items){
        const episode=x.episode==null?'':'S'+(x.season??'–')+' E'+x.episode;
        const title=[x.series,episode,x.title].filter(Boolean).join(' · ')||'Unknown title';
        const device=[x.profile,x.device,x.app].filter(Boolean).join(' · ')||'Unknown device';
        const elapsed=x.duration>0&&Number.isFinite(x.position)?Math.min(100,Math.max(0,Math.floor(100*x.position/x.duration)))+'%':'';
        devices.append(row(label(title,device),label(x.paused?'Paused':'Playing',[x.quality,elapsed].filter(Boolean).join(' · '))));
      }
    }
    limit.onchange=()=>{
      if(!ready()||stopped)return;
      db.planLimit=Number(limit.value);save();draw();
    };
    async function check(){
      if(stopped||request||document.hidden||!dialog?.open)return;
      clearTimeout(timer);refresh.disabled=true;
      const controller=request=new AbortController();
      const deadline=setTimeout(()=>controller.abort(),10000);
      try{
        const result=await frOffline.streams(controller.signal);
        if(stopped||owner!==identity())return;
        data=result;draw();
        status.textContent=(data.partial?'Partial list · ':'')+'Updated '+new Date().toLocaleTimeString()+'  ·  Refreshes every 15 seconds';
      }catch(e){
        if(stopped)return;
        data=null;summary.replaceChildren(el('strong','Usage unavailable'));devices.replaceChildren();
        status.textContent=e.name==='AbortError'?'Silo timed out. Try again.':e.message;
      }finally{
        clearTimeout(deadline);request=null;refresh.disabled=false;
        if(!stopped&&!document.hidden)timer=setTimeout(check,15000);
      }
    }
    function visibility(){
      if(document.hidden){clearTimeout(timer);request?.abort()}
      else check();
    }
    stopMonitor=()=>{
      stopped=true;clearTimeout(timer);request?.abort();data=null;panel.remove();
      document.removeEventListener('visibilitychange',visibility);stopMonitor=null;
    };
    document.addEventListener('visibilitychange',visibility);check();
  }
  function go(page){tab=page;notice.textContent='';render();content.scrollTop=0}
  function hub(){
    const hero=el('div',null,'fo-hero');
    const host=location.hostname;
    const route=({'silo.ompremium.cc':'Direct','silo.cdn.ompremium.cc':'CDN','silocdn2.ompremium.cc':'CDN 2'})[host]||'Omega';
    hero.append(el('small','CURRENT ROUTE'),el('h2',route),el('span',host),
      row(button('Compare speeds',()=>window.open('https://speedtest.omegamedia.cc/','_blank','noreferrer'),'fo-primary'),
        button('Routes & recovery',()=>window.open('#furrow-omega-routes','_blank'))));
    content.append(hero);
    if(!db){info('Select a Silo profile to use Library Radar.');return}
    content.append(el('h2','Library Radar'));
    if(!db.started){
      info('Use loaded titles as your starting point. Radar remembers changes on this device for this profile and route.');
      content.append(button('Start tracking',()=>{start();go('Feed')},'fo-primary'));
      return;
    }
    const cards=el('div',null,'fo-stats');
    for(const [page,count,caption] of [['Feed',unseen(),'Unread updates'],['Shows',db.shows.length,'Followed shows'],
      ['Requests',db.wanted.filter(w=>!w.id).length,'Waiting for titles']]){
      const b=button('',()=>go(page));b.append(el('b',count),el('span',caption+'  ↗'));cards.append(b);
    }
    content.append(cards);
    if(db.events.length)events(db.events.slice(0,3));
    else info('Tracking since '+date(db.started)+'. New matches will appear here as you browse.');
  }
  function feed(){
    const help=el('details');
    help.append(el('summary','How Radar works'));
    content.append(help);
    help.append(el('p','Radar compares up to 5,000 titles loaded on this route. First seen means new to your radar. A 4K upgrade requires a known lower resolution first. The feed keeps the latest 200 updates.'));
    if(!db.started){content.append(button('Start tracking',()=>{start();render()},'fo-primary'));return}
    const filters=el('div',null,'fo-filters');
    for(const name of ['All','First seen','4K upgrades','Episodes','Requested']){
      const b=button(name,()=>{filter=name;render()});b.ariaPressed=String(filter===name);filters.append(b);
    }
    content.append(filters);
    const list=db.events.filter(e=>filter==='All'||filter===e.kind);
    if(!list.length){info('No updates here yet. Browse more titles or check a followed show.');return}
    content.append(row(label(list.length+' updates',list.filter(e=>!e.read).length+' unread'),
      button('Mark shown as read',()=>{list.forEach(e=>e.read=true);save();render()})));
    events(list);
  }
  function shows(){
    content.append(el('h2','Follow shows'));
    info('Choose a series from your loaded titles. Check for new episodes and possible gaps in numbered seasons. Specials and unaired episodes are excluded from gap checks.');
    const choices=new Map();
    for(const x of catalogue.values()){
      const id=x.series_id||(x.type==='series'||x.content_id.startsWith('series:')?x.content_id:null);
      if(safe(id)&&!db.shows.some(s=>s.id===id))choices.set(id,x.series_title||x.title||id);
    }
    if(choices.size){
      const list=el('select');list.ariaLabel='Choose show';
      choices.forEach((name,id)=>list.add(new Option(name,id)));
      content.append(row(list,button('Follow show',()=>{
        start();const show={name:choices.get(list.value),id:list.value,episodes:[],gaps:[]};
        db.shows.unshift(show);save();scan(show);
      },'fo-primary')));
    }else info('Browse a series to add more shows.');
    if(busy)info('Checking seasons…');
    for(const show of db.shows){
      const gaps=show.gaps.length?'Possible gaps · '+show.gaps.slice(0,20).join(', ')+(show.gaps.length>20?' …':''):'No numbered gaps';
      const note=show.checked?show.episodes.length+' episodes · '+date(show.checked)+' · '+gaps:'Awaiting first scan';
      content.append(row(label(show.name,note),openItem(show.id),button('Check now',()=>{notice.textContent='';scan(show)}),
        button('Unfollow',()=>{db.shows.splice(db.shows.indexOf(show),1);save();render()})));
    }
    if(busy)content.querySelectorAll('button,select').forEach(b=>b.disabled=true);
  }
  function requests(){
    content.append(el('h2','Track requests'));
    info('Enter titles you’ve already requested from Omega. Radar checks for exact title and optional year matches as you browse. This local list doesn’t submit or import requests.');
    const name=el('input'),year=el('input');
    name.placeholder=name.ariaLabel='Requested title';name.maxLength=180;
    year.placeholder=year.ariaLabel='Year';year.type='number';year.min=1800;year.max=2200;
    const add=button('Track title',()=>{
      const title=name.value.trim();
      if(!title||!year.validity.valid){notice.textContent='Enter a title and check the year.';return}
      if(db.wanted.some(w=>normal(w.name)===normal(title)&&w.year===year.value)){
        notice.textContent='Already tracking this title.';return;
      }
      start();db.wanted.unshift({name:title,year:year.value});
      observe([...catalogue.values()],true);save();go('Requests');
    },'fo-primary');
    name.onkeydown=year.onkeydown=e=>{if(e.key==='Enter')add.click()};
    content.append(row(name,year,add));
    for(const w of db.wanted){
      const r=row(label(w.name+(w.year?' ('+w.year+')':''),w.id?'Found in your library':'Waiting for a match'));
      if(w.id)r.append(openItem(w.id));
      r.append(button('Remove',()=>{db.wanted.splice(db.wanted.indexOf(w),1);save();render()}));content.append(r);
    }
  }
  const pages={Hub:hub,Streams:streams,Feed:feed,Shows:shows,Requests:requests};
  function render(){
    if(!dialog?.open)return;
    stopMonitor?.();
    content.dataset.view=tab;
    content.replaceChildren();
    dialog.querySelectorAll('[data-page]').forEach(b=>b.ariaPressed=String(b.dataset.page===tab));
    if(!db&&tab!=='Hub'){info('Select a Silo profile first.');return}
    pages[tab]();
    if(dirty)save();
  }
  function open(){
    ready();
    if(!dialog){
      dialog=el('dialog',null,'fo-hub');dialog.ariaLabel='Omega Hub';
      const head=row(el('strong','Ω   Omega Hub'),button('Close',()=>dialog.close()));
      const tabs=el('div',null,'fo-tabs');
      for(const page of Object.keys(pages)){
        const b=button(({Hub:'Overview',Streams:'Stream Monitor',Feed:'Library Radar',Shows:'Shows',Requests:'Requests'})[page],()=>go(page));
        b.dataset.page=page;tabs.append(b);
      }
      content=el('div',null,'fo-content');notice=el('output');
      dialog.onclose=()=>{if(!dialog?.open)stopMonitor?.()};
      dialog.append(head,tabs,content,notice);document.body.append(dialog);
    }
    dialog.showModal();go('Hub');
  }
  window.frOmega={menu(drawer,close){
    ready();
    menu=drawer.querySelector('.fo-menu')||button('',()=>{close();open()},'fo-menu');
    badge();if(!menu.isConnected)drawer.prepend(menu);
  }};
  window.addEventListener('furrow-items',e=>observe(e.detail));
  window.addEventListener('furrow-profile-leaving',reset);
  window.addEventListener('pagehide',()=>{if(dirty)save()});
  observe([...new Set(window.furrowCatalogue?.values()||[])]);
})();
