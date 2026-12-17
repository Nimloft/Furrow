// Read-only Home concepts. Build inside the current WebView so artwork never
// needs to be exported. Only the numbers of the chosen concepts are stored.
(()=>{
  if(window!==top||window.frThemeLab)return;
  const designs=[
    ['Cassette','#ffee75','#221b31','#ff6b8d','Impact, sans-serif'],
    ['Tidepool','#062f35','#edfffa','#90f5d6','Georgia, serif'],
    ['Gazette','#f8f1dc','#271f19','#b13625','Georgia, serif'],
    ['Junction','#1c2038','#f4f3ff','#bda8ff','Segoe UI, sans-serif'],
    ['Drive-In','#150f25','#fff2fc','#ff74ba','Impact, sans-serif'],
    ['Linen','#f6f6f1','#1c302b','#166951','Segoe UI, sans-serif'],
    ['Sidecar','#191a1c','#faf7f0','#e2ff5a','Consolas, monospace'],
    ['Panorama','#171e2b','#ffffff','#b6dbff','Georgia, serif'],
    ['Rally','#ff5421','#171513','#fff9e9','Impact, sans-serif'],
    ['Pinboard','#f8d8cc','#402039','#96315c','Georgia, serif']
  ];
  const label=i=>String(i+1).padStart(2,'0')+' '+designs[i][0];
  const key='furrow.shortlist.2';
  const create=(tag,cls,content)=>{
    const e=document.createElement(tag);e.className=cls;
    if(content!=null)e.textContent=content;
    return e;
  };
  const action=(title,run,cls='')=>{
    const e=create('button',cls,title);e.type='button';e.onclick=run;return e;
  };
  const css=`
    *{box-sizing:border-box}
    :host{all:initial;display:block;background:#101114;color:#faf9f4;font:16px "Segoe UI",sans-serif;color-scheme:dark}
    button{font:inherit;cursor:pointer;border:1px solid #ffffff30;background:#23262d;color:inherit;border-radius:10px;padding:.5em .9em;font-weight:600;white-space:nowrap}
    button:hover,button:focus-visible{outline:2px solid #f5d277;outline-offset:2px}
    button:disabled{opacity:.45;cursor:default}
    button.chosen{background:#ffe06c;color:#19171c}
    header,footer{display:flex;align-items:center;flex-wrap:wrap;gap:10px;padding:12px 2vw}
    header{position:sticky;top:0;background:#101114;z-index:10;border-bottom:1px solid #303339}
    header b{font-size:20px;margin-right:auto}
    header span{color:#ffe06c}
    footer{justify-content:center}
    footer strong{font-size:19px}
    .hint{font-size:14px;color:#bec1ca;text-align:center;padding:0 10px 14px}
    .grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));padding:1.5vw;gap:2vw}
    .single{width:min(97%,calc((100dvh - 168px)*16/9));margin:14px auto 0}
    .screen{position:relative;isolation:isolate;overflow:hidden;aspect-ratio:16/9;container-type:inline-size;background:var(--paper);color:var(--ink);font-family:"Segoe UI",sans-serif;box-shadow:0 0 0 1px #ffffff1c;border-radius:10px}
    .screen>*{position:absolute}
    .grid .screen{cursor:zoom-in}
    .grid .screen>*{pointer-events:none}
    .screen img{width:100%;height:100%;object-fit:cover;object-position:center 35%;display:block}
    .screen .image,.screen .card{overflow:hidden}
    .screen .image:after{position:absolute;content:"";inset:0;background:var(--shade,transparent)}
    .screen .type{line-height:1.03;letter-spacing:-.035em;font-family:var(--face);overflow:hidden;overflow-wrap:anywhere;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:3;text-wrap:balance}
    .screen .tag{font-weight:750;letter-spacing:.11em;text-transform:uppercase;line-height:1.25}
    .screen .line{font-weight:550}
    .screen .line,.screen .tag{white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
    .screen .btn{display:flex;align-items:center;justify-content:center;font-size:1.08cqw;font-weight:700;padding:0;border:none}
    .screen .open{cursor:pointer;z-index:3}
    .screen .card{margin:0;display:flex;flex-direction:column}
    .card img{min-height:0;flex:1}
    .card figcaption{padding:.62cqw .72cqw;font-size:1.05cqw;font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
    .card i{display:block;height:.27cqw;background:var(--accent)}
    .screen .drawer{z-index:5;overflow:auto;padding:2.1cqw;box-shadow:0 0 0 120cqw #0008,0 1cqw 5cqw #0006;border:1px solid currentColor;scrollbar-width:thin}
    .drawer button{font-size:1cqw;padding:.65cqw 1cqw;background:transparent;border-color:currentColor;border-radius:.6cqw}
    .drawer h2{font:600 2.4cqw var(--face);margin:1.25cqw 0}
    .drawer section{display:grid;gap:.65cqw;grid-template-columns:repeat(var(--cols),minmax(0,1fr))}
    .drawer section span{min-width:0;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-size:1.15cqw;border-bottom:1px solid color-mix(in srgb,currentColor 25%,transparent);padding:.55cqw 0}
    .drawer small{display:block;font-size:.97cqw;opacity:.8;margin-top:1.4cqw}
    @media(max-width:900px){.grid{grid-template-columns:1fr}header,footer{font-size:13px;gap:6px}header b{font-size:16px}.single{width:98%}}
  `;
  function source(c){
    const m=c.info;
    const fallback=c.img.currentSrc||c.img.src;
    let backdrop=fallback;
    const path=m.series_backdrop_url||m.backdrop_url;
    if(path)try{
      const url=new URL(path,location.origin);
      if(!url.username&&!url.password&&(url.protocol==='https:'||url.origin===location.origin))backdrop=url.href;
    }catch{}
    const mins=Math.ceil((m.duration_seconds||m.runtime*60||0)/60);
    const elapsed=(m.position_seconds||0)/60;
    return {title:m.series_title||m.title||c.img.alt||'Untitled',backdrop,fallback,
      meta:[m.year,mins>0?mins+' min':'',...(m.genres||[]).slice(0,2)].filter(Boolean).join('   ·   '),
      progress:mins?Math.min(1,elapsed/mins):0,remaining:mins>elapsed?Math.ceil(mins-elapsed)+' min left':'Resume',
      episode:m.episode_number?'S'+m.season_number+'   E'+m.episode_number:''};
  }
  function screen(n,film,queue,posters,links){
    const [name,paper,ink,accent,face]=designs[n],stage=create('div','screen');
    stage.setAttribute('aria-label',name+' mockup');
    stage.style.cssText='--paper:'+paper+';--ink:'+ink+';--accent:'+accent+';--face:'+face;
    const unit=value=>value+'cqw';
    function place(e,x,y,w,h,style={}){
      Object.assign(e.style,{left:unit(x),top:unit(y),width:unit(w),height:h?unit(h):'auto'},style);
      stage.append(e);return e;
    }
    const box=(x,y,w,h,color,r=0)=>place(create('div',''),x,y,w,h,{background:color,borderRadius:unit(r)});
    function text(value,x,y,w,size=1.2,cls='line',color=ink,align='left'){
      return place(create('div',cls,value),x,y,w,0,{fontSize:unit(size),color,textAlign:align});
    }
    function title(x,y,w,size,lines=2,color=ink,align='left',upper=false){
      const value=upper?film.title.toUpperCase():film.title;
      const fit=Math.max(1.45,Math.min(size,w*lines*1.52/Math.max(1,value.length),w*1.55/Math.max(...value.split(/\s+/).map(s=>s.length))));
      const t=text(value,x,y,w,fit,'type',color,align);
      t.style.webkitLineClamp=lines;return t;
    }
    function photo(c,portrait=false){
      const img=create('img','');img.alt='';img.decoding='async';
      img.onerror=()=>{img.onerror=null;if(img.src!==c.fallback)img.src=c.fallback};
      img.src=portrait?c.fallback:c.backdrop;return img;
    }
    function art(c,x,y,w,h,r=0,shade='',portrait=false){
      const e=place(create('div','image'),x,y,w,h,{borderRadius:typeof r==='number'?unit(r):r});
      e.style.setProperty('--shade',shade||'transparent');e.append(photo(c,portrait));return e;
    }
    function pill(v,x,y,w,h=3.6,fill=accent,color=paper,r=2){
      return place(create('div','btn',v),x,y,w,h,{background:fill,color,borderRadius:unit(r)});
    }
    function menu(x,y,w=8,fill=ink,color=paper,r=1){
      const open=action('☰   Menu',()=>toggleMenu(),'btn open');
      open.ariaLabel='Preview '+name+' menu';
      return place(open,x,y,w,3.4,{background:fill,color,borderRadius:unit(r)});
    }
    const logo=(x,y,color=ink)=>{
      box(x,y,2.45,2.45,color).style.mask='var(--fr-headland) center / contain no-repeat';
      text('Furrow',x+2.8,y,14,2.05,'line',color);
    };
    const tag=(v,x,y,w=30,color=ink)=>text(v,x,y,w,1,'tag',color);
    const meta=(x,y,w=40,color=ink)=>text(film.meta,x,y,w,1.13,'line',color);
    const strip=(x,y,w,h,count,items=queue,r=1,palette=null,color=ink,portrait=false)=>{
      const gap=1.2,span=(w+gap)/count;
      items.slice(0,count).forEach((c,i)=>{
        const bg=palette?palette[i%palette.length]:'transparent';
        const card=place(create('figure','card'),x+span*i,y,span-gap,h,{background:bg,color,borderRadius:unit(r)});
        card.append(photo(c,portrait));
        if(c.progress){const p=create('i','');p.style.width=c.progress*100+'%';card.append(p)}
        card.append(create('figcaption','',c.title));
      });
    };
    const resume=queue[0],white='#fff',dark='#171721';
    function toggleMenu(){
      const old=stage.querySelector('.drawer');if(old){old.remove();return}
      const positions=[
        [2,2,34,52,2,0],[8,7,84,42,4,5],[3,8,94,37,4,0],[2,2,48,52,2,2],
        [57,3,40,50,2,3],[1,1,29,54,1,1],[0,0,42,56.25,2,0],[6,19,88,35,5,2],
        [58,0,42,56.25,2,0],[7,4,53,48,3,1]
      ];
      const [x,y,w,h,cols,r]=positions[n];
      const panel=place(create('div','drawer'),x,y,w,h,{background:[0,3,6,8].includes(n)?accent:paper,color:[3,6].includes(n)?dark:ink,borderRadius:unit(r)});
      panel.style.setProperty('--cols',cols);
      const close=action('×   Close',toggleMenu);
      const group=create('section','');
      for(const item of links)group.append(create('span','',item));
      panel.append(close,create('h2','','Furrow'),group,create('small','','Menu preview   ·   Browse only'));
      close.focus({preventScroll:true});
    }
    switch(n){
      case 0:{
        logo(3,1.6);menu(18,1.3);tag('Search     /     Cinema     /     Downloads',60,2.4,39);
        box(3,6,94,.24,ink);
        box(4,9,55,28,ink);art(film,3,8,55,28).style.border='.24cqw solid '+ink;
        pill('★  TONIGHT’S PICK',61,8,17,3.3,accent,ink,0).style.transform='rotate(-3deg)';
        title(61,13,36,5.4,3,ink,'left',true);meta(61,29.7,36);
        pill('▶   PLAY',61,32.3,15,4,ink,paper,0);pill('DETAILS   ↗',77,32.3,15,4,accent,ink,0);
        tag('Continue watching   /   Side B',3,39,52);
        strip(3,41.4,94,13,5,queue,0,[ink],paper);
        break;
      }
      case 1:{
        menu(3,2,9,accent,paper,3);logo(44,2.35);text('Search     •     My library',74,2.8,22,1.2,'line',ink,'right');
        art(film,34,8,63,33,'17cqw 2cqw 17cqw 2cqw');
        tag('Your spotlight',3,11,26,accent);title(3,15,30,5.2,3);meta(3,31,30);
        pill('▶   Play',3,34,11,4);pill('Details',15,34,10,4,'#ffffff21',ink);
        text('Keep watching',3,43,20,2,'type',accent);
        queue.slice(0,4).forEach((c,i)=>{
          const x=3+i*24;
          art(c,x,46.5,7.5,7.5,4);
          text(c.title,x+8.4,48.1,13.8,1.2);text(c.episode||c.remaining,x+8.4,50.5,13.7,1,'line',accent);
        });break;
      }
      case 2:{
        menu(3,2,9,ink,paper,0);text('The Furrow Review',20,1,60,4.3,'type',ink,'center');
        tag('Film   /   Series',82,3,16,accent);box(3,7,94,.3,ink);box(3,7.65,94,.08,ink);
        tag('01    •    Featured film',3,10,32,accent);
        title(3,13.5,31,4.8,3);meta(3,29,30);pill('▶   Play feature',3,32,16,3.6,accent,paper,0);
        text('Details  ↗',21,32.8,12,1.3);
        art(film,36,9.5,61,26.5);box(3,38,94,.1,ink);
        text('The watchlist',3,39.5,22,2.6,'type');
        posters.slice(0,4).forEach((c,i)=>{
          const x=3+i*24;art(c,x,43.5,7,10.7,0,'',true);
          tag('0'+(i+1),x+8,44,9,accent);text(c.title,x+8,46.3,14,1.65,'type');
          text(c.meta,x+8,52.3,14,1);
        });break;
      }
      case 3:{
        box(2,2,17,52.2,'#303554',2);logo(4,4);menu(3.6,10,13.8,accent,dark,1);
        ['Search','Tonight’s pick','Channels','Cinema','Downloads'].forEach((item,i)=>text(item,4,16+i*4.9,14,1.3));
        pill('Customise',3.5,48,14,4,'#ffffff16',white,1);
        art(film,20.6,2,52,32,2,'linear-gradient(transparent 30%,#0a0722f2)');
        title(23,18,47,3.9,2,white);pill('▶   Play',23,28,10,3.7,'#a6f5d7',dark,1);meta(34.5,29,35,white);
        box(74,2,24,15,'#ffb691',2);tag('Finish by',76,4,20,dark);text('Tonight  ↗',76,10,21,2.7,'type',dark);
        box(74,18.4,24,15.6,'#f3de72',2);tag('Jump back in',76,20.5,20,dark);
        art(resume,76,23,8,8,1.2);text(resume.title,85,23.4,11,1.4,'type',dark);text(resume.remaining,85,29,12,1,'line',dark);
        strip(20.6,35.5,77.4,18.7,3,queue,1.8,['#d1c5ff','#a6f5d7','#ffb691'],dark);
        break;
      }
      case 4:{
        box(0,0,100,56.25,'radial-gradient(ellipse at 50% 40%,#7a2857,transparent 74%)');
        logo(3,1.7,accent);menu(88,1.5,9,accent,paper,3);
        text('NOW SHOWING',27,1.4,46,2.8,'type',white,'center').style.textShadow='0 0 1cqw #ff4091';
        const frame=art(film,12,6,76,33,1.2,'linear-gradient(transparent 43%,#0c081aef)');
        frame.style.cssText+=';box-shadow:0 0 0 .22cqw #ffc1ee,0 0 2cqw #ff5296';
        title(16,25.5,68,4.25,2,white,'center',true);
        pill('▶   PLAY',40,35,10,3,accent,paper);pill('TRAILER',51,35,10,3,'#7be9ed',paper);
        for(const x of [3,91])for(let i=0;i<6;i++)box(x,8+5*i,6,.22,accent).style.transform='rotate('+(x===3?25:-25)+'deg)';
        strip(8,41,84,13,5,queue,.6,['#39233f'],white);break;
      }
      case 5:{
        logo(4,2);menu(86,1.8,10,ink,paper,3);
        text('Home         Search         Library         Downloads',24,2.7,52,1.2,'line',ink,'center');
        art(film,4,8,44,29,1.4);
        tag('Selected for you',52,10,36,accent);title(52,14,44,4.4,3);meta(52,28.8,44);
        pill('▶   Play now',52,32,13,4);pill('More info',66,32,12,4,'#dbe6dc',ink);
        text('Up next',4,40,19,2.35,'type');text('Continue where you left off',4,43.7,19,1.03);
        queue.slice(0,3).forEach((c,i)=>{
          const x=25+i*24;
          art(c,x,40,22.5,11,1);text(c.title,x,52,21,1.28);box(x,51,22.5*c.progress,.3,accent);
        });break;
      }
      case 6:{
        art(film,0,0,56,56.25,0,'linear-gradient(transparent 35%,#000e)');
        menu(3,2.5,9,accent,dark,.3);logo(16,2.8,white);
        tag('01    /    In focus',3,31,36,accent);title(3,34,49,4.35,2,white);
        meta(3,44.5,48,white);pill('▶   Play',3,48,13,4,accent,dark,.3);pill('Details',17,48,12,4,'#ffffff2a',white,.3);
        text('Your queue',59,3,37,2.65,'type');tag('Continue watching',59,7.1,36,accent);
        queue.slice(0,5).forEach((c,i)=>{
          const y=10+i*9;
          box(59,y,38,.08,'#ffffff38');text(String(i+1).padStart(2,'0'),59,y+3,4,1.25,'line',accent);
          art(c,63,y+1,12,6.8,.4);text(c.title,76.3,y+1.8,20,1.38);text(c.episode||c.remaining,76.3,y+4.5,20,1.1,'line','#afafaf');
        });break;
      }
      case 7:{
        art(film,0,0,100,56.25,0,'linear-gradient(90deg,#080d19dd,transparent 72%),linear-gradient(0deg,#080d19dd,transparent 56%)');
        logo(4,3);tag('Film spotlight',4,16,31,accent);
        title(4,19,53,5.9,3);meta(4,37,46);pill('▶   Play',4,40,11,3.7,white,dark);pill('Details',16,40,10,3.7,'#ffffff32',white);
        box(3,46.3,94,7.6,'#0f192acc',4).style.backdropFilter='blur(18px)';
        menu(5,48.4,10,accent,dark,2);
        text('Search      Cinema      Channels      Downloads',17,49.2,35,1.18);
        queue.slice(0,4).forEach((c,i)=>art(c,54+i*10.4,47.5,9.4,5.3,1));
        break;
      }
      case 8:{
        box(0,0,100,6.5,ink);logo(3,1.7,accent);menu(88,1.5,9,accent,ink,0);
        tag('Movies     /     Series     /     Search',39,2.6,42,accent);
        const shot=art(film,33,6.5,67,31);shot.style.clipPath='polygon(14% 0,100% 0,100% 100%,0 100%)';
        tag('01   /   Spotlight',3,9,32);title(3,12,33,5,3,ink,'left',true).style.transform='skew(-6deg)';
        meta(3,28,30);pill('▶   START',3,31,15,4,ink,accent,0).style.transform='skew(-10deg)';
        box(0,37.5,100,19,ink);
        text('NEXT',3,42,13,4.6,'type',paper);text('UP  →',3,47,13,4.4,'type',accent);
        strip(17,39,81,16,4,queue,0,null,white);break;
      }
      case 9:{
        logo(4,2);menu(85,1.8,11,ink,paper,2);
        text('The weekend collection',28,2,44,2.4,'type',ink,'center').style.fontStyle='italic';
        const print=(c,x,y,w,h,angle,portrait)=>{
          const card=box(x,y,w,h,white);card.style.transform='rotate('+angle+'deg)';card.style.boxShadow='0 1cqw 1.7cqw #50203b36';
          const img=photo(c,portrait);img.style.cssText='width:94%;height:80%;margin:3% auto 0';card.append(img);
          const cap=create('div','line',c.title);cap.style.cssText='text-align:center;font:italic 1.24cqw Georgia;padding:.7cqw';card.append(cap);
        };
        print(film,5,10,45,29,-4,false);print(posters[0]||film,43,16,15,23,7,true);
        tag('Tonight’s pick',61,12,32,accent);title(61,15,35,4.25,3);meta(61,29,35);
        pill('▶   Play film',61,32,15,4);text('Details  ↗',78,33,16,1.25);
        queue.slice(0,5).forEach((c,i)=>print(c,4+18.6*i,42,17.6,12.5,i%2?3:-3,false));
        break;
      }
    }
    return stage;
  }

  window.frThemeLab=(visible,current,destinations)=>{
    if(document.querySelector('dialog.fr-lab'))return;
    const unique=items=>[...new Map(items.map(c=>[c.id,c])).values()];
    const features=unique([current,...visible.filter(c=>c.fresh),...visible].filter(Boolean)).map(source);
    const queue=unique([...visible.filter(c=>c.continuing),...visible]).slice(0,6).map(source);
    const posters=unique(visible.filter(c=>!c.continuing).concat(visible)).slice(0,5).map(source);
    if(!features.length||!queue.length)return;
    const links=[...new Set(['Home','Search',...destinations.map(s=>s.replace(/Ctrl\s*K$/i,'').trim()),'Downloads','Channels','Customise'])];
    const dialog=create('dialog','fr-lab');dialog.ariaLabel='Furrow theme previews';
    const host=create('div','');dialog.append(host);
    const root=host.attachShadow({mode:'open'});
    const header=create('header',''),body=create('div',''),status=create('span','');
    status.setAttribute('aria-live','polite');
    let picks=[],index=0,film=0,grid=false,compare=false;
    try{picks=[...new Set(JSON.parse(localStorage.getItem(key)))].filter(i=>Number.isInteger(i)&&designs[i]).slice(0,3)}catch{}
    const choices=()=>picks.map(label).join(', ');
    const copy=action('Copy three',async()=>{
      const message='Keep Press Play and build '+choices()+'.';
      try{await navigator.clipboard.writeText(message);copy.textContent='Copied'}
      catch{
        const out=create('input','');out.value=message;out.readOnly=true;out.style.width='100%';
        header.append(out);out.select();out.onblur=()=>out.remove();
      }
    });
    const all=action('All 10',()=>{compare=false;grid=!grid;render()});
    const selected=action('Compare',()=>{compare=!compare;grid=compare;render()});
    const art=action('Change film',()=>{film=(film+1)%features.length;render()});
    const exit=action('Close',()=>dialog.close());
    header.append(create('b','','Furrow   /   Theme previews'),status,all,selected,art,copy,exit);
    root.append(create('style','',css),header,body);
    const step=d=>{index=(index+d+designs.length)%designs.length;grid=compare=false;render()};
    function render(){
      const scroll=dialog.scrollTop;
      status.textContent=picks.length+' / 3 picked';
      all.textContent=grid&&!compare?'Single view':'All 10';
      selected.disabled=!picks.length;selected.textContent=compare?'Back':'Compare picks';
      copy.textContent='Copy three';copy.disabled=picks.length!==3;
      body.replaceChildren();
      const list=create('div',grid?'grid':'single');body.append(list);
      const ids=compare?picks:grid?designs.map((_,i)=>i):[index];
      for(const i of ids){
        const article=create('article','');
        const picture=screen(i,features[film],queue,posters,links);
        const foot=create('footer',''),picked=picks.includes(i);
        const select=action(picked?'✓ Picked':'+ Pick',()=>{
          if(picked)picks=picks.filter(n=>n!==i);else if(picks.length<3)picks.push(i);
          try{localStorage.setItem(key,JSON.stringify(picks))}catch{}
          if(!picks.length)compare=grid=false;
          render();
          root.querySelector('[data-pick="'+i+'"]')?.focus({preventScroll:true});
        },picked?'chosen':'');
        select.dataset.pick=i;select.setAttribute('aria-pressed',picked);select.disabled=!picked&&picks.length>=3;
        if(grid){
          picture.inert=true;
          const enlarge=()=>{index=i;grid=compare=false;render();dialog.scrollTop=0};
          article.onclick=e=>{if(!e.target.closest('footer'))enlarge()};
          foot.append(action(label(i)+'   ↗',enlarge),select);
        }else foot.append(action('←  Previous',()=>step(-1)),create('strong','',label(i)),select,action('Next  →',()=>step(1)));
        article.append(picture,foot);list.append(article);
      }
      body.append(create('div','hint','Press Play stays. Choose three more.   •   '+(grid?'Open a layout to try its Menu.':'Use ← → to switch. Menu previews navigation. Other controls are illustrative.')));
      dialog.scrollTop=grid?scroll:0;
    }
    dialog.addEventListener('keydown',e=>{
      if(e.key==='Escape'&&root.querySelector('.drawer')){
        e.preventDefault();root.querySelector('.drawer').remove();root.querySelector('.open')?.focus();return;
      }
      if(e.key==='ArrowRight'||e.key==='ArrowLeft'){e.preventDefault();step(e.key==='ArrowRight'?1:-1)}
      e.stopPropagation();
    });
    dialog.onclose=()=>dialog.remove();
    document.body.append(dialog);render();dialog.showModal();
  };
})();
