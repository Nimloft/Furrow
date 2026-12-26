(()=>{
  if(window!==top || window.frControl)return;
  const css=document.createElement('style');
  css.textContent='[data-fr-focus]:focus{outline:3px solid var(--foreground,#fff)!important;outline-offset:3px!important;scroll-margin:90px}';
  // Keep Silo's skip link reachable by Tab without covering the sidebar logo.
  css.textContent+='a.sr-only[href="#main-content"]:focus{inset-inline-start:50%!important;transform:translateX(-50%);white-space:nowrap}';
  document.head.append(css);
  const clearControllerFocus=()=>document.querySelector('[data-fr-focus]')?.removeAttribute('data-fr-focus');
  document.addEventListener('pointerdown',clearControllerFocus,true);
  const visible=n=>n.getClientRects().length && !n.matches('a[href="#main-content"].sr-only,:disabled,[aria-disabled=true]') &&
    !n.closest('[inert],[aria-hidden=true]') && getComputedStyle(n).visibility==='visible';
  const editable=n=>n?.matches('textarea,input:not([type=checkbox],[type=radio],[type=range],[type=file],[type=submit],[type=button],[type=hidden])') && !n.readOnly;
  let field;
  function move(dir){
    const root=document.querySelector('dialog[open],[role=dialog]:not([aria-hidden=true]),[role=menu]')||document;
    const nodes=[...root.querySelectorAll('a[href],button,input,select,textarea,[tabindex]:not([tabindex="-1"]),[role=menuitem],[role=option]')].filter(visible);
    const active=document.activeElement;
    const step=dir==='left'||dir==='up'?-1:1,vertical=dir==='up'||dir==='down';
    const focused=nodes.includes(active);
    const box=active.getBoundingClientRect();
    let target,score=Infinity;
    for(const n of nodes){
      if(n===active || n.contains(active))continue;
      const r=n.getBoundingClientRect();
      if(!focused){
        if(r.bottom>0 && r.top<innerHeight && r.right>0 && r.left<innerWidth){target=n;break}
        continue;
      }
      const x=r.left+r.width/2-box.left-box.width/2,y=r.top+r.height/2-box.top-box.height/2;
      const ahead=step*(vertical?y:x),side=Math.abs(vertical?x:y);
      if(ahead<3)continue;
      const cost=ahead+side*2.6+side*side/(ahead+10);
      if(cost<score){target=n;score=cost}
    }
    if(!target){if(vertical)window.scrollBy(0,step*innerHeight*.65);return}
    clearControllerFocus();
    target.dataset.frFocus='';
    target.focus({preventScroll:true});
    target.scrollIntoView({block:'nearest',inline:'nearest'});
  }
  const hook=(name,fallback)=>window.frHooks?window.frHooks.find(name):document.querySelector(fallback);
  const next=()=>{const b=hook('nextEpisode','button[aria-label="Next episode" i]');return b&&!b.disabled?b:null};
  window.frControl=(action,key)=>{
    const v=document.querySelector('video');
    const active=document.activeElement;
    if(action==='playback-settings'){
      const link=document.querySelector('a[href$="/settings/playback"]');
      if(link&&new URL(link.href).origin===location.origin)link.click();
      else location.assign('/settings/playback');
      return;
    }
    if(action==='subtitle-search'&&v){
      // Leave the menu open for manual selection on unfamiliar Silo versions.
      const trigger=hook('subtitles','button[aria-label^="Subtitles" i]');
      if(!trigger||trigger.disabled)return;
      if(trigger.getAttribute('aria-expanded')!=='true')trigger.click();
      const start=location.href;
      let attempts=12;
      function findSearch(){
        if(location.href!==start||!v.isConnected)return;
        const search=[...document.querySelectorAll('[role=menu] [role=menuitem],[role=menu] button,[role=dialog] button,[data-slot=popover-content] button')]
          .find(b=>visible(b)&&/^(search (for )?subtitles|subtitle search|find subtitles)[.…]*$/i.test((b.ariaLabel||b.textContent).trim()));
        if(search)search.click();
        else if(--attempts>0)setTimeout(findSearch,50);
      }
      requestAnimationFrame(findSearch);return;
    }
    if(action==='surf'||action==='surf-back')return window.frSurf?.(action==='surf'?1:-1);
    if(action==='replay'&&v)return replay(v);
    if(action==='now')return announce(key);
    if(action==='state')return v && v.readyState && Number.isFinite(v.duration) && !v.ended?
      [v.currentTime,v.duration,+v.paused,+!!next()]:null;
    if(action==='type'){
      if(!field?.isConnected || !editable(field))return;
      field.focus();
      if(key==='Done'){
        if(field.form)field.form.requestSubmit();
        else field.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',code:'Enter',bubbles:true}));
        return;
      }
      const start=field.selectionStart??field.value.length,end=field.selectionEnd??start;
      let from=start;
      if(key==='Backspace' && start===end)from=Math.max(0,start-([...field.value.slice(0,start)].pop()?.length||0));
      const insert=key==='Backspace'?'':key;
      const text=field.value.slice(0,from)+insert+field.value.slice(end);
      if(field.maxLength>=0 && text.length>field.maxLength)return;
      const proto=field instanceof HTMLTextAreaElement?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;
      Object.getOwnPropertyDescriptor(proto,'value').set.call(field,text);
      if(field.selectionStart!=null)field.setSelectionRange(from+insert.length,from+insert.length);
      field.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:insert?'insertText':'deleteContentBackward',data:insert}));
      return;
    }
    if(action==='keyboard'||action==='accept'&&editable(active)){
      if(editable(active)){field=active;return 'keyboard'}
      return;
    }
    if(action==='accept'){
      if(active===document.body)return move('down');
      if(active.classList.contains('fr-downloads'))return 'downloads';
      if(active instanceof HTMLSelectElement){
        if(active.options.length){active.selectedIndex=(active.selectedIndex+1)%active.options.length;active.dispatchEvent(new Event('change',{bubbles:true}))}
      }else active.click();
      return;
    }
    if(action==='back'){
      const dialog=document.querySelector('dialog[open]');
      if(dialog)return dialog.close();
      if(editable(active))return active.blur();
      if(document.fullscreenElement)return void document.exitFullscreen();
      if(document.querySelector('[role=dialog],[role=menu]'))return void active.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}));
      if(location.pathname!=='/')history.back();
      return;
    }
    if(action==='search'){
      const input=[...document.querySelectorAll('input[type=search],input[placeholder*="search" i]')].find(visible);
      if(input){input.focus();field=input;return 'keyboard'}
      hook('search','a[href*="/search"]')?.click();
      return;
    }
    if(['up','down','left','right'].includes(action))return move(action);
    if(!v)return;
    switch(action){
      case 'pause':v.pause();break;
      case 'toggle':if(v.paused)v.play().catch(()=>{});else v.pause();break;
      case 'next':if(next()){next().click();break}
      case 'forward':case 'rewind':v.currentTime=Math.max(0,Math.min(v.duration||Infinity,v.currentTime+(action==='rewind'?-10:10)));break;
      case 'louder':case 'quieter':v.volume=Math.max(0,Math.min(1,v.volume+(action==='louder'?.05:-.05)));v.muted=false;break;
      case 'subs':hook('subtitles','button[aria-label^="Subtitles" i]')?.click();break;
    }
  };
  // Name the title in Windows media controls, unless Silo already does.
  let named=null;
  function announce(info){
    const media=navigator.mediaSession;
    if(!media||media.metadata&&media.metadata!==named)return;
    named=media.metadata=new MediaMetadata({title:info.title||'Furrow',artist:info.artist||'',
      artwork:info.art?[{src:'data:image/jpeg;base64,'+info.art,sizes:'80x120',type:'image/jpeg'}]:[]});
    for(const [name,action] of [['seekbackward','rewind'],['seekforward','forward']])
      try{media.setActionHandler(name,()=>window.frControl(action))}catch{/* Unsupported here. */}
  }
  let dialogue;
  function replay(v){
    if(!v.currentTime)return;
    if(dialogue&&dialogue.video!==v)dialogue.restore();
    if(!dialogue){
      const tracks=[...v.textTracks].filter(t=>['subtitles','captions'].includes(t.kind));
      const track=tracks.find(t=>t.mode==='showing')||tracks.find(t=>t.mode==='hidden')||tracks[0];
      const prior=track?.mode;
      if(track)track.mode='showing';
      const finish=()=>{if(!v.seeking&&v.currentTime>=dialogue.end)restore()};
      function restore(){
        if(track&&track.mode==='showing')track.mode=prior;
        v.removeEventListener('timeupdate',finish);
        v.removeEventListener('emptied',restore);
        v.removeEventListener('ended',restore);
        dialogue=null;
      }
      dialogue={video:v,end:v.currentTime,restore};
      v.addEventListener('timeupdate',finish);
      v.addEventListener('emptied',restore);
      v.addEventListener('ended',restore);
    }
    dialogue.end=Math.max(dialogue.end,v.currentTime);
    v.currentTime=Math.max(0,v.currentTime-15);
  }
})();
