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
  let main, dashboard, hero, editor, cards=[], sections=[], slide=0, timer, focusId, picker;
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
    main.dataset.frTone=prefs.tone||'amber';
    main.dataset.frPoster=prefs.poster||'soft';
  };
  function edit(){
    editor.replaceChildren();
    const heading=el('div','fr-line');
    heading.append(el('strong','','Customise home'),button('Done',()=>editor.close(),'fr-gold'));
    editor.append(heading);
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
    opts.append(select('Palette','tone',[['amber','Dusk'],['ocean','Tide'],['rose','Merlot']]),
      select('Posters','poster',[['soft','Soft'],['square','Square'],['round','Rounded']]),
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
    editor.append(button('Reset layout',()=>{for(const k of Object.keys(prefs)) delete prefs[k];save();applyRows();refresh();edit()}));
  }
  function showCard(i) {
    if (!cards.length){hero.hidden=true;return}
    hero.hidden=false;
    slide=(i+cards.length)%cards.length;
    const c=cards[slide];focusId=c.id;
    const info=c.info||{}, title=info.series_title||info.title||c.img.alt;
    const art=el('img','fr-art');
    const original=c.img.currentSrc||c.img.src;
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
    const eyebrow=info.position_seconds>0?'CONTINUE WATCHING':picker?'TONIGHT’S PICK':'IN THE SPOTLIGHT';
    copy.append(el('div','fr-kicker',eyebrow),el('div','fr-title',title),el('div','fr-meta',ep||meta.join('   ·   ')));
    if (info.overview && !ep) copy.append(el('p','',info.overview));
    const actions=el('div','fr-actions');
    if(c.play) actions.append(button(info.position_seconds?'▶   Resume':'▶   Play',()=>c.play.click(),'fr-gold'));
    actions.append(button('Details',()=>c.link.click(),c.play?'':'fr-gold'));
    if(main.classList.contains('fr-cinema')) actions.append(button('Trailers',()=>{
      const path=c.link.pathname;
      c.link.click();
      let attempts=0;
      const tick=setInterval(()=>{
        if(++attempts>28){clearInterval(tick);return}
        if(location.pathname!==path)return;
        const target=[...document.querySelectorAll('main button,main h2,main h3')].find(e=>/^(play trailer|watch trailer|trailers|trailers & extras)$/i.test((e.getAttribute('aria-label')||e.innerText).trim()));
        if(target){clearInterval(tick);target.scrollIntoView({block:'center'});if(target.tagName==='BUTTON')target.click()}
      },200);
    }),button('Exit cinema',cinema));
    copy.append(actions);
    const arrows=el('div','fr-step');arrows.addEventListener('click',()=>manual=true,true);
    arrows.append(button('‹',()=>showCard(slide-1)),el('span','',String(slide+1).padStart(2,'0')+' / '+cards.length),button('›',()=>showCard(slide+1)));
    hero.replaceChildren(art,copy,arrows);
  }
  function cinema(){
    main.classList.toggle('fr-cinema');
    showCard(slide);
    if (main.classList.contains('fr-cinema')) {
      hero.querySelector('button')?.focus();
      if (!document.fullscreenElement) hero.requestFullscreen().catch(()=>{});
    } else if(document.fullscreenElement===hero)document.exitFullscreen().catch(()=>{});
  }
  document.addEventListener('fullscreenchange',()=>{if(!document.fullscreenElement&&main?.classList.contains('fr-cinema')){main.classList.remove('fr-cinema');showCard(slide)}});
  document.addEventListener('keydown',e=>{
    if (!main?.classList.contains('fr-cinema'))return;
    manual=true;
    if(e.key==='Escape')cinema();
    if (e.key==='ArrowRight'||e.key==='ArrowLeft'){e.preventDefault();showCard(slide+(e.key==='ArrowLeft'?-1:1))}
  });
  function tonight(){
    picker=true;
    if(!editor.open)editor.showModal();editor.replaceChildren();
    const mood=el('select',''),limit=el('select',''),genre=el('select',''),unwatched=el('input','');
    unwatched.type='checkbox';unwatched.checked=true;
    const moods={'Any mood':[], 'Light-hearted':['Comedy','Family','Romance'], 'On edge':['Thriller','Horror','Crime'], 'Adventure':['Adventure','Action','Science Fiction','Fantasy']};
    for(const k of Object.keys(moods))mood.add(new Option(k,k));
    for(const t of [0,30,60,90,120,150])limit.add(new Option(t?t+' min or less':'Any duration',t));
    genre.add(new Option('Any genre',''));
    for(const g of [...new Set(cards.flatMap(c=>c.info?.genres||[]))].sort())genre.add(new Option(g,g));
    const msg=el('span','fr-grow',''),label=el('label','','Unwatched ');label.append(unwatched);
    const controls=el('div','fr-line');
    controls.append(mood,genre,limit,label,button('Pick for me',()=>{
      const list=cards.filter(c=>{
        let m=c.info;if(!m)return false;
        let g=m.genres||[],wish=moods[mood.value];
        return (!Number(limit.value)||(m.runtime>0&&m.runtime<=Number(limit.value))) &&
          (!genre.value||g.includes(genre.value))&&(!wish.length||wish.some(x=>g.includes(x)))&&
          (!unwatched.checked||(!m.user_state?.played&&!m.position_seconds));
      });
      if(!list.length){msg.textContent='No matches in the loaded rows. Try a wider filter.';return}
      manual=true;showCard(cards.indexOf(list[Math.floor(Math.random()*list.length)]));
      msg.textContent=list.length+' matches in your home rows';
    },'fr-gold'),button('Done',()=>{editor.close();picker=false}));
    editor.append(el('strong','','Tonight’s pick'),controls,msg);
  }
  function refresh(){
    if(!dashboard?.isConnected)return;
    const previous=sections.map(rowKey).join(',');
    sections=[...main.querySelectorAll('section.section-row')].filter(row=>row.querySelector('h2')?.textContent.trim());
    applyRows();
    if(editor.open&&!picker&&previous!==sections.map(rowKey).join(','))edit();
    const found=new Map();
    for(const row of sections.filter(s=>!s.classList.contains('fr-hidden'))){
      for(const img of row.querySelectorAll('a[href^="/item/"] img')){
        const link=img.closest('a'), play=link.closest('.media-card-longpress')?.querySelector('a[href^="/watch/"]');
        const id=decodeURIComponent((play||link).pathname.split('/').pop());
        if(!found.has(id)&&(img.currentSrc||img.src))found.set(id,{id,link,play,img,info:metadata.get(id)||metadata.get(decodeURIComponent(link.pathname.split('/').pop()))});
      }
    }
    cards=[...found.values()];
    showCard(manual?Math.max(0,cards.findIndex(c=>c.id===focusId)):0);
  }
  function mount(){
    if(!document.body)return;
    const host=document.querySelector('main:has(section.section-row)');
    if(location.pathname!=='/'||!host||!getComputedStyle(document.documentElement).getPropertyValue('--furrow-home').trim()){
      if(dashboard){
        dashboard.remove();dashboard=null;
        main.classList.remove('fr-cinema');delete main.dataset.frDensity;delete main.dataset.frPoster;delete main.dataset.frTone;
        for(const row of sections){row.classList.remove('fr-row','fr-hidden');row.style.order='';row.parentElement?.classList.remove('fr-rows')}
      }
      return;
    }
    if(!dashboard?.isConnected||host!==main){
      manual=false;main=host;dashboard=el('div','fr-dash');hero=el('div','fr-hero');editor=el('dialog','fr-editor');editor.setAttribute('aria-label','Home settings');
      editor.onclick=e=>{if(e.target===editor && e.clientX<editor.getBoundingClientRect().left)editor.close()};
      editor.onclose=()=>{picker=false};
      const nav=el('nav','fr-nav');nav.setAttribute('aria-label','Furrow home');
      const browse=button('Browse ↓',()=>main.querySelector('section.fr-row:not(.fr-hidden)')?.scrollIntoView({block:'start'}));
      nav.append(el('strong','fr-grow','Home'),browse,button('Tonight’s pick',tonight),button('Cinema',cinema),button('Customise',()=>{picker=false;if(!editor.open)editor.showModal();edit()}));
      dashboard.append(nav,hero,editor);main.prepend(dashboard);
    }
    refresh();
  }
  function schedule(){if(timer)return;timer=setTimeout(()=>{timer=null;mount()},130)}
  new MutationObserver(changes=>{if(changes.some(x=>!x.target.closest?.('.fr-dash')))schedule()})
    .observe(document.documentElement,{childList:true,subtree:true});
  window.addEventListener('furrow-items',schedule);
  window.addEventListener('popstate',schedule);
  schedule();
})();
