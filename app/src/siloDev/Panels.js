;(()=>{
  if(window!==top)return;
  const el=(tag,cls='',text='')=>{
    const n=document.createElement(tag);n.className=cls;n.textContent=text;return n;
  };
  const style=el('style','',`
    dialog.fr-surface{box-sizing:border-box;--key:var(--primary,#f2bc62);--edge:var(--border,#303238);--sub:var(--muted-foreground,#a6a7ad);
      margin:auto;padding:clamp(20px,3vw,52px);width:min(94vw,1370px);max-width:none;max-height:94vh;
      background:var(--background,#090a0b);color:var(--foreground,#fafafa);font:14px/1.4 "Segoe UI Variable","Segoe UI",sans-serif;border:1px solid var(--edge);
      border-radius:16px;overscroll-behavior:contain;scrollbar-width:thin;box-shadow:0 28px 100px #0009}
    .fr-surface{color-scheme:dark;scrollbar-color:var(--fr-edge,#303238) var(--fr-bg,#090a0b)}
    .fr-surface::backdrop{background:#000b}
    .fr-surface :is(.fr-surface-head,.fr-actions,.fr-surface-row,h2,button){display:flex;align-items:center;gap:10px}
    .fr-surface :is(.fr-surface-head,.fr-actions,.fr-surface-row){flex-wrap:wrap}
    .fr-surface .fr-surface-head{margin-bottom:28px;gap:24px}
    .fr-surface :is(.fr-surface-head,.fr-surface-row)>div:first-child{flex:1 1 270px;min-width:0;overflow-wrap:anywhere}
    .fr-surface h2{margin:0;font:inherit;font-size:clamp(21px,1.6vw,30px);font-weight:650;letter-spacing:-.035em}
    .fr-surface .fr-icon{width:16px;height:16px;stroke:currentColor;stroke-width:1.8;fill:none;stroke-linejoin:round;stroke-linecap:round;flex:none}
    .fr-surface h2 .fr-icon,.fr-surface .fr-empty>div:first-child>.fr-icon{color:var(--key);width:1em;height:1em}
    .fr-surface p,.fr-surface-head>span{margin:5px 0 0;color:var(--sub);font-size:14px;line-height:1.5}
    .fr-surface button{font:inherit;font-weight:600;font-size:14px;line-height:20px;min-height:36px;padding:7px 14px;cursor:pointer;
      background:var(--secondary,#1c1d21);border:1px solid var(--edge);border-radius:8px;color:inherit;text-align:left;overflow-wrap:anywhere}
    .fr-surface button.fr-primary{background:var(--key);color:var(--primary-foreground,#111);border-color:transparent}
    .fr-surface button:hover{filter:brightness(1.18);border-color:var(--sub)}
    .fr-surface button:focus-visible{outline:2px solid var(--key);outline-offset:3px}
    .fr-surface-body{display:grid;grid-template-columns:minmax(0,1fr);gap:12px}
    .fr-surface :is(.fr-actions,button,section,div){min-width:0;max-width:100%;box-sizing:border-box}
    .fr-surface :is(.fr-actions,button){overflow-wrap:anywhere}
    .fr-surface .fr-surface-row{border-radius:12px;background:var(--card,#141518);border:1px solid var(--edge);padding:clamp(18px,2vw,32px)}
    .fr-surface strong{font-size:17px;font-weight:620;letter-spacing:-.015em}
    .fr-surface .fr-empty{flex-direction:column;text-align:center;gap:20px;padding-block:7vh}
    .fr-surface .fr-empty>div:first-child{flex:none}
    .fr-surface .fr-empty>div:first-child>.fr-icon{display:block;margin:0 auto 20px;width:42px;height:42px;stroke-width:1.35}
    .fr-surface progress{display:block;width:100%;height:6px;margin-top:12px;accent-color:var(--key)}
    .fr-surface .fr-media{padding:14px 20px;gap:20px}
    .fr-media>div.fr-copy{flex:1 1 245px;min-width:0;overflow-wrap:anywhere}
    .fr-cover{width:64px;aspect-ratio:2/3;background:linear-gradient(145deg,var(--edge),transparent),var(--background,#090a0b);
      border-radius:6px;overflow:hidden;display:grid;place-items:center;box-shadow:0 3px 9px #0004;color:var(--key);font-size:24px;font-weight:650}
    .fr-cover img{width:100%;height:100%;object-fit:cover}
    .fr-surface .fr-media progress{width:min(100%,480px);height:5px}
    .fr-surface .fr-media:has(.fr-transfer){border-color:var(--key)}
    .fr-surface .fr-actions:empty{display:none}
    .fr-surface .fr-show{margin-top:14px;padding-inline:4px}
    .fr-surface .fr-show h3{margin:0;font:inherit;font-size:19px;font-weight:650;letter-spacing:-.02em}
    :root[data-fr-density=compact] .fr-surface{padding:18px}
    :root[data-fr-density=compact] .fr-surface-head{margin-bottom:14px}
    :root[data-fr-density=compact] .fr-surface-body{gap:6px}
    :root[data-fr-density=compact] .fr-surface-row:not(.fr-lane){padding:8px 14px;gap:12px}
    :root[data-fr-density=compact] .fr-cover{width:42px}
    :root[data-fr-density=compact] .fr-surface button{min-height:32px;padding:5px 10px}
    @media(prefers-reduced-motion:no-preference){
      :root[data-fr-motion=on] dialog.fr-surface[open]{animation:fr-arrive .16s ease-out}
      @keyframes fr-arrive{from{opacity:0;translate:0 8px}to{opacity:1;translate:0 0}}
    }
    dialog.fr-surface.fr-routes{width:min(94vw,2000px)}
    .fr-surface .fr-lane{display:grid;grid-template-columns:15% 1fr 18%;gap:3%;font-variant-numeric:tabular-nums}
    .fr-lane>div:last-child{text-align:right}
    .fr-lane>div:last-child strong{font-size:clamp(18px,1.6vw,32px)}
    .fr-lane svg{height:clamp(62px,14vh,260px);width:100%;background:linear-gradient(var(--edge) 1px,transparent 1px) 0 0/100% 25%;color:var(--sub)}
    .fr-lane polyline{stroke:currentColor;stroke-width:2;fill:none;vector-effect:non-scaling-stroke}
    .fr-current :is(svg,strong),.fr-current>div:first-child p{color:var(--key)}
    @media(max-width:850px){.fr-surface .fr-lane{grid-template-columns:105px 1fr 115px}.fr-surface .fr-surface-head{gap:12px}}
    @media(max-width:520px){
      dialog.fr-surface{padding:12px}
      .fr-surface .fr-surface-row{padding:10px;gap:10px}
      .fr-surface .fr-lane{grid-template-columns:1fr 1fr}
      .fr-lane svg{grid-row:2;grid-column:1/-1;width:100%}
      .fr-surface .fr-media>.fr-copy{flex-basis:45%}
      .fr-surface .fr-actions{gap:6px}
      .fr-surface button{padding-inline:8px}
    }
  `);
  const dialog=el('dialog','fr-surface');
  dialog.setAttribute('aria-labelledby','fr-surface-title');
  const title=el('h2'),status=el('p'),summary=el('span'),head=el('div','fr-surface-head'),
    tools=el('div','fr-actions'),body=el('div','fr-surface-body'),intro=el('div');
  title.id='fr-surface-title';
  intro.append(title,status);head.append(intro,summary,tools);dialog.append(head,body);
  const icon=text=>/^←|^Return/.test(text)?'M20 12H4m7-7-7 7 7 7':
    /^Pause/.test(text)?'M8 5v14M16 5v14':/^Play|^Resume/.test(text)?'play':
    /^Close|^Cancel/.test(text)?'close':/^Remove|^Stop/.test(text)?'minus':
    /^Refresh|^Run/.test(text)?'refresh':/^Use|^Keep/.test(text)?'check':
    /^Smart/.test(text)?'settings':/^Follow/.test(text)?'plus':'download';
  function buttons(row,items){
    for(const item of items.filter(Boolean)){
      const b=el('button',item.primary?'fr-primary':'',item.label.replace(/^←\s*/,''));
      b.type='button';b.dataset.command=item.id;
      window.frWithIcon(b,icon(item.label));
      b.onclick=e=>{if(e.isTrusted)window.open(item.id,'_blank')};
      row.append(b);
    }
  }
  window.frPanelPad=key=>{
    if(!dialog.open)return null;
    if(key==='accept')return document.activeElement?.dataset.command;
    const list=[...dialog.querySelectorAll('button')],step=['up','left'].includes(key)?-1:1;
    list[(list.indexOf(document.activeElement)+step+list.length)%list.length]?.focus();
    return null;
  };
  dialog.oncancel=e=>{e.preventDefault();if(e.isTrusted&&tools.firstChild)window.open(dialog.dataset.exit,'_blank')};
  function close(){dialog.close();dialog.remove();body.replaceChildren();tools.replaceChildren()}
  window.addEventListener('furrow-profile-leaving',close);
  window.frPanelStatus=(text,fraction)=>{
    status.textContent=text;

    const progress=dialog.querySelector('.fr-transfer');
    if(progress && fraction>=0)progress.value=fraction*100;
  };
  function shelf(groups){
    const bar=el('div','fr-actions');
    body.append(bar);
    for(const {info,items} of groups){
      if(!info){buttons(bar,items);continue}
      if(info.heading){
        const show=el('div','fr-show');
        show.append(el('h3','',info.title),el('p','',info.description));body.append(show);continue;
      }
      const row=el('section','fr-surface-row'+(info.empty?' fr-empty':''));
      const copy=el('div'),commands=el('div','fr-actions');
      if(info.item){
        row.classList.add('fr-media');copy.className='fr-copy';
        const cover=el('span','fr-cover',Array.from(info.title.replace(/^\d+\. /,''))[0]||'F');
        cover.setAttribute('aria-hidden','true');
        const media=window.furrowCatalogue?.get(info.series||info.item);
        const path=media?.series_poster_url||(!media?.poster_is_episode_still&&media?.poster_url);
        let src=info.cover?'data:image/jpeg;base64,'+info.cover:null;
        if(!src&&path)try{
          const url=new URL(path,location.origin);
          if(url.origin===location.origin||url.origin==='https://image.tmdb.org')src=url.href;
        }catch{}
        if(src){
          const img=new Image();img.alt='';img.referrerPolicy='no-referrer';
          img.onload=()=>cover.replaceChildren(img);img.src=src;
        }
        row.append(cover);
      }
      if(info.empty)window.frWithIcon(copy,'download');
      copy.append(el('strong','',info.title),el('p','',info.description));
      if(info.fraction>0||info.ready===false){
        const meter=el('progress');meter.max=100;
        meter.setAttribute('aria-label',info.ready?'Watched':info.item?'Downloaded':'Storage used');
        if(!info.active || info.known)meter.value=info.fraction*100;
        if(info.active)meter.className='fr-transfer';
        copy.append(meter);
      }
      buttons(commands,items);row.append(copy,commands);body.append(row);
    }
    if(!bar.children.length)bar.remove();
  }
  function chart({names,states,speeds,ping,history}){
    const peak=Math.max(1,...history.flat(),...speeds.map(s=>Number(s)||0));
    names.forEach((name,i)=>{
      const row=el('section','fr-surface-row fr-lane'),left=el('div'),right=el('div');
      const best=states.every(s=>s==='Complete'||s==='Unavailable')&&Number(speeds[i])===Math.max(...speeds.map(s=>Number(s)||0));
      if(best||states[i]==='Testing')row.classList.add('fr-current');
      left.append(el('strong','',name),el('p','',best?'Fastest route':states[i]));
      right.append(el('strong','',speeds[i]+(speeds[i]==='—'?'':' Mbps')),el('p','',ping[i]?'Latency  '+ping[i]:''));
      const ns='http://www.w3.org/2000/svg',svg=document.createElementNS(ns,'svg');
      svg.setAttribute('viewBox','0 0 1000 100');svg.setAttribute('preserveAspectRatio','none');
      const line=document.createElementNS(ns,'polyline');
      line.setAttribute('points',history[i].map((v,k,a)=>[1000*k/Math.max(1,a.length-1),98-v*94/peak].join(',')).join(' '));
      svg.append(line);row.append(left,svg,right);body.append(row);
    });
    summary.textContent=states.filter(s=>s==='Complete'||s==='Unavailable').length+' / 3 routes';
  }
  window.frPanel=data=>{
    if(!data){close();return true}
    if(data.scope&&data.scope!==window.frOffline?.scope())return false;
    const focus=dialog.contains(document.activeElement)?document.activeElement.textContent:null;
    const omega=!!data.routes;
    dialog.classList.toggle('fr-routes',omega);
    title.textContent=omega?'Omega speed test':data.smart?'Smart Downloads':'Downloads';
    window.frWithIcon(title,omega?'speed':'download');
    summary.textContent=data.summary||'';
    dialog.dataset.exit=data.buttons[0].id;
    if(tools.dataset.labels!==JSON.stringify(data.buttons)||!tools.childElementCount){
      tools.replaceChildren();buttons(tools,data.buttons);tools.dataset.labels=JSON.stringify(data.buttons);
    }
    body.replaceChildren();
    if(omega)chart(data.routes);else shelf(data.groups);
    window.frPanelStatus(data.status);
    if(!style.isConnected)document.head.append(style);
    if(!dialog.isConnected){document.body.append(dialog);dialog.showModal()}
    if(focus&&!dialog.contains(document.activeElement))
      ([...dialog.querySelectorAll('button')].find(b=>b.textContent===focus)||tools.firstChild)?.focus({preventScroll:true});
    return true;
  };
})();
