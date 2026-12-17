// Keep the signed-in Silo request context inside the page. Only the fixed
// same-origin catalogue, playback, download and spoiler-setting API is used. Do not hand session headers to the host.
(()=>{
  if(window!==top)return;
  const request=window.fetch.bind(window);
  let session,scope='',base='',controller,reply,busy=false,reader,tail,job=0;
  function reset(){
    if(scope)window.dispatchEvent(new Event('furrow-profile-leaving'));
    controller?.abort();controller=null;
    session=null;scope='';job++;busy=false;reply=null;tail=null;reader=null;
  }
  window.fetch=function(input,init){
    const url=new URL(input instanceof Request?input.url:input,location.href);
    if(url.origin===location.origin && url.pathname.includes('/api/v2/')){
      if(/\/(logout|signout)\/?$/.test(url.pathname))reset();
      else if((init?.method||input.method||'GET').toUpperCase()==='GET'){
        const headers=new Headers(init?.headers||input.headers);
        const profile=headers.get('X-Profile-Id'),device=headers.get('X-Silo-Device-Id');
        if(profile && device && headers.has('Authorization')){
          const prefix=url.pathname.split('/api/v2/')[0]+'/api/v2/';
          const identity=JSON.stringify([location.origin,prefix,profile,device]);
          if(identity!==scope)reset();
          scope=identity;base=prefix;session=headers;
        }
      }
    }
    return request(input,init);
  };
  const SPOILER_KEYS=['catalog.hide_unwatched_episode_images','catalog.hide_unwatched_episode_overviews'];
  const safe=id=>typeof id==='string' && /^[A-Za-z0-9_:.-]{1,200}$/.test(id) && id!=='.' && id!=='..';
  function check(ok,reason){if(!ok)throw Error(reason)}
  async function run(op,args,signal){
    const owner=scope;
    check(session && owner===args.scope,'Select a signed-in Silo profile first.');
    async function api(path,body,method,extra){
      check(scope===owner,'Profile changed.');
      const headers=new Headers(session);
      for(const k of ['Range','If-Range','If-None-Match','If-Modified-Since','Content-Type'])headers.delete(k);
      if(body)headers.set('Content-Type','application/json');
      for(const [key,value] of Object.entries(extra||{}))headers.set(key,value);
      const response=await request(new URL(base+path,location.origin),{
        headers,method:method||(body?'POST':'GET'),body:body?JSON.stringify(body):undefined,
        signal,mode:'same-origin',redirect:'error',cache:'no-store'
      });
      if(op==='streams'&&!response.ok){
        if(response.status===401||response.status===403)
          throw Error('Access denied. Select the primary household profile and complete any PIN check in Silo.');
        if(response.status===404)throw Error('This server does not offer household playback information.');
        throw Error('Silo could not load streams (HTTP '+response.status+').');
      }
      check(response.ok,'Silo returned '+response.status+'. Check download permissions or refresh your session.');
      return response;
    }
    const data=async(...a)=>(await api(...a)).json();
    if(op==='streams'){
      const list=await data('profiles/household/sessions');
      check(scope===owner,'Profile changed.');
      check(Array.isArray(list?.items)&&list.items.every(x=>x&&typeof x.is_paused==='boolean'),
        'Silo returned an unsupported stream list.');
      // Keep playback details in memory. Ignore identifiers, network addresses and control fields.
      return {partial:!!list.page?.has_more,items:list.items.map(x=>({
        profile:x.profile_name,device:x.device_name||x.client_label||x.client_label_full,app:x.client_name,
        title:x.media_title,series:x.series_title,season:x.season_number,episode:x.episode_number,
        paused:x.is_paused,quality:x.source_video_resolution,position:x.position_seconds,duration:x.file_duration
      }))};
    }
    if(op==='spoilers'){
      // Silo's own per-profile switches blur stills and hide descriptions in every
      // Silo app. Turn on only what is off, and later turn off only what Furrow turned on.
      const profile=session.get('X-Profile-Id'),keys=SPOILER_KEYS.filter(k=>args.keys.includes(k));
      const query=k=>'settings/values/'+encodeURIComponent(k)+'?scope=profile&profile_id='+encodeURIComponent(profile);
      let current;
      try{
        const list=await data('settings/values/effective?'+SPOILER_KEYS.map(k=>'keys='+encodeURIComponent(k)).join('&')+'&profile_id='+encodeURIComponent(profile));
        current=Object.fromEntries((list.items||[]).filter(x=>SPOILER_KEYS.includes(x.key)).map(x=>[x.key,x.value===true]));
      }catch{return {supported:false,changed:[]}}
      if(!SPOILER_KEYS.every(k=>k in current))return {supported:false,changed:[]};
      const changed=[];
      for(const k of keys)if(current[k]!==args.on){await api(query(k),{value:args.on},'PUT');changed.push(k)}
      return {supported:true,changed};
    }
    if(op==='studio'){
      check(safe(args.item),'Invalid title.');
      const key=encodeURIComponent(args.item);
      if(!args.series){
        const detail=await data('watch/'+key),result={};
        for(const k of ['content_id','title','year','genres','series_id','series_title','season_number','episode_number','intro','credits','cast','actors','directors','locations','filming_locations','trivia','soundtrack','scenes','collection_name'])
          if(detail[k]!=null)result[k]=detail[k];
        return result;
      }
      async function pages(path){
        let cursor='',rows=[];
        for(let page=0;page<100;page++){
          const list=await data(path+(cursor?'?cursor='+encodeURIComponent(cursor):''));
          rows.push(...list.items);
          if(!list.page?.has_more)return rows;
          cursor=list.page.next_cursor;
          check(cursor,'Incomplete season.');
        }
        throw Error('Too many episodes.');
      }
      const root='catalog/series/'+key+'/seasons',rows=[];
      for(const season of await pages(root)){
        if(!Number.isInteger(season.season_number))continue;
        for(const x of await pages(root+'/'+season.season_number+'/episodes')){
          if(safe(x.content_id))rows.push({content_id:x.content_id,title:x.title,series_id:args.item,
            season_number:season.season_number,episode_number:x.episode_number,user_state:x.user_data||x.user_state,
            duration_seconds:x.duration_seconds,runtime:x.runtime,intro:x.intro,credits:x.credits,
            resolution:x.resolution,video_height:x.video_height||x.height,is_4k:x.is_4k});
        }
      }
      return rows;
    }
    if(op==='sync'){
      const result=await data('sync/progress',{items:[args.progress]});
      check(result.items?.[0]?.status==='success','Progress pending');return {};
    }
    async function registry(){
      const items=[];let cursor;
      for(let page=0;page<100;page++){
        const list=await data('downloads?limit=100'+(cursor?'&cursor='+encodeURIComponent(cursor):''));
        items.push(...list.items.filter(x=>x.device_id===session.get('X-Silo-Device-Id')));
        if(!list.page?.has_more)return items;
        cursor=list.page.next_cursor;check(cursor,'Incomplete download registry.');
      }
      throw Error('Download registry too large.');
    }
    // WebView serialises large JS numbers with a decimal suffix. Keep byte counts exact for Int64.
    function clean(row){
      check(safe(row.id)&&row.device_id===session.get('X-Silo-Device-Id')&&row.revision>0,'Unexpected download receipt.');
      return {id:row.id,item:row.episode_id||row.content_id,status:row.status,size:String(row.file_size||0),
        revision:row.revision,file:String(row.media_file_id),quality:row.quality};
    }
    if(op==='list')return {rows:(await registry()).map(clean)};
    if(op==='following'){
      check(safe(args.series)&&Number.isInteger(args.season)&&args.season>=0,'Invalid season.');
      const list=await data('catalog/series/'+encodeURIComponent(args.series)+'/seasons/'+args.season+'/episodes');
      check(scope===owner,'Profile changed.');
      return list.items.filter(row=>safe(row.content_id)&&row.files?.length).map(row=>({
        content_id:row.content_id,episode_number:row.episode_number,season_number:args.season,
        runtime:row.runtime,user_data:row.user_data
      }));
    }
    if(op==='smart'){
      check(safe(args.item),'Open a specific episode for Smart Downloads.');
      const detail=await data('watch/'+encodeURIComponent(args.item));
      check(safe(detail.series_id)&&Number.isInteger(detail.season_number)&&Number.isInteger(detail.episode_number),
        'Select an episode to follow a show.');
      const root='catalog/series/'+encodeURIComponent(detail.series_id)+'/seasons';
      const seasons=await data(root);
      check(!seasons.page?.has_more&&seasons.items.some(s=>s.season_number===detail.season_number),'Incomplete seasons.');
      const episodes=[],watched=[],sizes=[];
      for(const season of seasons.items.slice().sort((a,b)=>a.season_number-b.season_number)){
        const number=season.season_number;
        if(!Number.isInteger(number)||number<detail.season_number)continue;
        const list=await data(root+'/'+number+'/episodes');
        check(!list.page?.has_more,'Incomplete episodes.');
        for(const row of list.items.slice().sort((a,b)=>a.episode_number-b.episode_number)){
          if(!safe(row.content_id)||number===detail.season_number&&row.episode_number<detail.episode_number)continue;
          if(row.user_data?.played===true){watched.push(row.content_id);continue}
          if(episodes.length>=3||!row.files?.length||episodes.includes(row.content_id))continue;
          episodes.push(row.content_id);sizes.push(String(row.files[0].file_size||0));
        }
        if(episodes.length===3)break;
      }
      return {series:detail.series_id,title:detail.series_title||detail.series_id,episodes,watched,sizes};
    }
    if(op==='add'||op==='season'){
      check(safe(args.item),'Open a movie or episode.');
      const cap=await data('capabilities/downloads');
      check(cap.enabled && cap.download_allowed,'Downloads are disabled for this profile.');
      const detail=await data('watch/'+encodeURIComponent(args.item));
      if(op==='season'){
        check(cap.season_download && safe(detail.series_id) && Number.isInteger(detail.season_number),'Season downloads are unavailable for this episode.');
        const list=await data('catalog/series/'+encodeURIComponent(detail.series_id)+'/seasons/'+detail.season_number+'/episodes');
        const episodes=[...new Set(list.items.map(row=>row.content_id))];
        check(!list.page?.has_more && episodes.includes(args.item) && episodes.every(safe),'Could not confirm the whole season.');
        return {episodes};
      }
      const file=String(detail.versions?.[0]?.file_id||'');
      check(/^[1-9]\d*$/.test(file),'Open a playable movie or a specific episode.');
      let row=(await registry()).find(x=>String(x.media_file_id)===file);
      const createdHere=!row;
      if(!row){
        const payload={content_id:detail.series_id||detail.content_id,media_file_id:file,quality:'original',expected_revision:0};

        if(detail.series_id)payload.episode_id=detail.content_id;
        const created=await data('downloads?limit=100',payload);
        check(created.items?.length===1 && !created.skipped?.length,'Silo did not queue this title.');
        row=created.items[0];
      }
      check(String(row.media_file_id)===file,'Silo returned a different version.');
      const title=detail.series_title?detail.series_title+' · S'+detail.season_number+' E'+detail.episode_number+' · '+detail.title:detail.title;
      return {...clean(row),createdHere,title,seconds:detail.user_data?.position_seconds||0};
    }
    check(safe(args.id),'Invalid download.');
    const path='downloads/'+encodeURIComponent(args.id);
    if(op==='remove'){await api(path,null,'DELETE');return {}}
    if(op==='complete'){
      await api(path,{revision:args.revision,status:'completed',updated_at:new Date().toISOString()},'PATCH');return {};
    }
    if(op==='begin'){
      const row=(await registry()).find(x=>x.id===args.id);
      check(row && String(row.media_file_id)===args.file,'Download no longer available.');
      check(['ready','completed','downloading','queued','preparing'].includes(row.status),'This download is '+row.status+'.');
      if(['queued','preparing'].includes(row.status))return {waiting:true};
      if(row.status==='ready')await api(path,{revision:row.revision,status:'downloading',updated_at:new Date().toISOString()},'PATCH');
      const extra=args.start && args.validator?{Range:'bytes='+args.start+'-','If-Range':args.validator}:{};
      const r=await api(path+'/file',null,'GET',extra);
      const resume=r.status===206;
      if(resume){
        const match=/^bytes (\d+)-(\d+)\/(\d+)$/.exec(r.headers.get('Content-Range')||'');
        check(match && +match[1]===args.start && +match[2]+1===+match[3],'Incomplete file range.');
      }
      check((resume && r.headers.get('Content-Range')?.startsWith('bytes '+args.start+'-'))||r.status===200,'Unexpected file range.');
      check(!/html|json|mpegurl/i.test(r.headers.get('Content-Type')||''),'Silo did not return a media file.');
      tail=null;reader=r.body.getReader();
      const tag=r.headers.get('ETag');
      const size=Number(r.headers.get('Content-Length'))||0;
      return {resume,revision:row.revision,size:String(size?size+(resume?args.start:0):row.file_size||0),
        validator:tag&&!tag.startsWith('W/')?tag:r.headers.get('Last-Modified')||''};
    }
    throw Error('Unknown download action.');
  }
  // At most one block is queued. The page reads the next block while the host
  // decodes and writes the previous one. No paths or arbitrary URLs are supplied by the page.
  // 4 MiB keeps round trips low and the base64 reply well under WebView2's script result limits.
  const BLOCK=4*1024*1024;
  async function pull(ticket){
    busy=true;
    try{
      const parts=[];let bytes=0,done=false;
      while(bytes<BLOCK){
        const block=tail?{value:tail}:await reader.read();
        if(ticket!==job)return;
        if(block.done){done=true;break}
        const piece=block.value.subarray(0,BLOCK-bytes);
        tail=piece.length<block.value.length?block.value.subarray(piece.length):null;
        parts.push(piece);bytes+=piece.length;
      }
      const encoded=await new Promise((resolve,reject)=>{
        const f=new FileReader();f.onload=()=>resolve(f.result.split(',')[1]);f.onerror=reject;
        f.readAsDataURL(new Blob(parts));
      });
      if(ticket===job){reply={block:encoded,done};if(done){tail=null;reader=null;}}
    }catch{if(ticket===job)reply={error:'Transfer interrupted. Resume to retry.'}}
    finally{if(ticket===job)busy=false}
  }
  window.frOffline={
    scope:()=>scope,
    streams:signal=>run('streams',{scope},signal),
    studio:(item,series=false)=>run('studio',{item,series,scope},AbortSignal.timeout(30000)),
    following:(series,season)=>run('following',{series,season,scope},AbortSignal.timeout(8000)),
    spoilers:(on,keys=SPOILER_KEYS)=>run('spoilers',{on,keys,scope},AbortSignal.timeout(8000)),
    spoilerKeys:SPOILER_KEYS,
    cancel(){controller?.abort();tail=null;reader=null;job++;busy=false;reply=null},
    start(op,args){
      this.cancel();controller=new AbortController();
      const ticket=job;busy=true;
      run(op,args,controller.signal).then(result=>{if(ticket===job)reply=result})
        .catch(e=>{if(ticket===job)reply={error:e.message||'Download failed'}})
        .finally(()=>{if(ticket===job)busy=false});
      return ticket;
    },
    read(ticket){
      if(ticket!==job)return {error:'Session changed. Resume when signed in.'};
      if(busy)return false;
      const value=reply;reply=null;
      if(reader && !value?.done && !value?.error)pull(ticket);
      return value||false;
    }
  };
})();
