// Keep the signed-in Silo request context inside the page. Only the fixed
// same-origin catalogue, playback and download API is used. Do not hand session headers to the host.
(()=>{
  if(window!==top)return;
  const request=window.fetch.bind(window);
  let session,scope='',base='',controller,reply,busy=false,reader,tail,job=0;
  // Side requests run beside a transfer. start() and cancel() never touch them.
  const asked=new Map();
  let lastAsk=0;
  function reset(){
    if(scope)window.dispatchEvent(new Event('furrow-profile-leaving'));
    controller?.abort();controller=null;
    session=null;scope='';job++;busy=false;reply=null;tail=null;reader=null;asked.clear();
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
  // Older catalogues omit files. An explicitly empty list is a placeholder.
  const available=row=>row.is_missing!==true&&row.is_upcoming!==true&&row.is_available!==false&&
    row.playable!==false&&(!Array.isArray(row.files)||row.files.length>0);
  const safe=id=>typeof id==='string' && /^[A-Za-z0-9_:.-]{1,200}$/.test(id) && id!=='.' && id!=='..';
  function check(ok,reason){if(!ok)throw Error(reason)}
  // Silo lists its preferred file first. Label the others by what sets them apart.
  function versions(detail){
    const seen=new Map(),size=n=>n>=1073741824?(n/1073741824).toFixed(1)+' GiB':n>0?Math.round(n/1048576)+' MiB':'';
    return (detail.versions||[]).filter(v=>/^[1-9]\d*$/.test(String(v.file_id))).map(v=>{
      let label=[v.edition_raw,v.resolution,v.hdr===true?'HDR':'',v.codec_video?.toUpperCase(),v.container?.toUpperCase(),size(Number(v.file_size)||0)]
        .filter(x=>typeof x==='string'&&x).join(' · ').slice(0,110)||'Original';
      const n=(seen.get(label)||0)+1;seen.set(label,n);
      if(n>1)label+=' ('+n+')';
      return {file:String(v.file_id),label,size:String(v.file_size||0)};
    });
  }
  // Choose a file by quality when nobody picked one. Fall back to the next lower
  // resolution, then to the next higher one, then to Silo's own order.
  function prefer(list,quality){
    const rows=(list||[]).filter(Boolean),lines=v=>/4k|uhd/i.test(v.resolution||'')?2160:parseInt(v.resolution,10)||0;
    if(quality==='small')return rows.filter(v=>+v.file_size>0).sort((a,b)=>a.file_size-b.file_size)[0]||rows[0];
    const want=parseInt(quality,10)||0;
    if(!want)return rows[0];
    const sizes=rows.map(lines).filter(n=>n>0),lower=sizes.filter(n=>n<=want);
    if(!sizes.length)return rows[0];
    const best=lower.length?Math.max(...lower):Math.min(...sizes);
    return rows.find(v=>lines(v)===best);
  }
  // Text subtitles become [start,end,text] cues the offline player can show.
  function cues(text,format){
    const time=s=>{const m=/(?:(\d+):)?(\d{1,2}):(\d{1,2})[.,](\d{1,3})/.exec(s);return m?(+m[1]||0)*3600+ +m[2]*60+ +m[3]+ +('0.'+m[4]):NaN};
    const plain=s=>s.replace(/\{[^}]*\}/g,'').replace(/<(?!\/?[ibu]>)[^>]*>/gi,'').trim(),out=[];
    text=text.replace(/^\uFEFF/,'').replace(/\r\n?/g,'\n');
    if(format==='ass'){
      let order=null;
      for(const line of text.split('\n')){
        if(/^Format:/i.test(line)&&/\bText\b/i.test(line))order=line.slice(7).split(',').map(x=>x.trim().toLowerCase());
        if(!order||!/^Dialogue:/i.test(line))continue;
        const cells=line.slice(9).split(','),row=[...cells.slice(0,order.length-1),cells.slice(order.length-1).join(',')];
        if(/\{[^}]*\\p[1-9]/.test(row.at(-1)))continue; // A drawing, not dialogue.
        const body=plain(row.at(-1).replace(/\\N/gi,'\n').replace(/\\h/g,' ')),from=time(row[order.indexOf('start')]),to=time(row[order.indexOf('end')]);
        if(body&&to>from)out.push([from,to,body]);
      }
    }else for(const block of text.split(/\n{2,}/)){
      const lines=block.split('\n'),at=lines.findIndex(x=>x.includes('-->'));
      if(at<0)continue;
      const [a,b]=lines[at].split('-->'),body=plain(lines.slice(at+1).join('\n')),from=time(a),to=time(b);
      if(body&&to>from)out.push([from,to,body]);
    }
    return out.sort((a,b)=>a[0]-b[0]).slice(0,20000);
  }
  // Persist only a small re-encoded thumbnail, never a signed artwork URL.
  async function thumbnail(detail){
    const item=window.furrowCatalogue?.get(detail.series_id||detail.content_id);
    const path=detail.series_poster_url||item?.poster_url||(!detail.series_id&&detail.poster_url);
    if(!path)return null;
    const image=new Image();
    let timeout;
    try{
      const url=new URL(path,location.origin);
      if(url.origin!==location.origin){
        if(url.origin!=='https://image.tmdb.org')return null;
        image.crossOrigin='anonymous';
      }else if(!/\/api\/v\d+\/(images|artwork)\//.test(url.pathname))return null;
      image.referrerPolicy='no-referrer';
      image.src=url.href;
      await Promise.race([image.decode(),new Promise((_,fail)=>timeout=setTimeout(fail,1500))]);
      const canvas=document.createElement('canvas');
      canvas.width=80;canvas.height=120;
      canvas.getContext('2d').drawImage(image,0,0,80,120);
      return canvas.toDataURL('image/jpeg',.76).split(',')[1];
    }catch{return null}
    finally{clearTimeout(timeout);image.removeAttribute('src')}
  }
  async function run(op,args,signal){
    const owner=scope;
    check(session && owner===args.scope,'Select a signed-in Silo profile first.');
    async function api(path,body,method,extra,gone){
      check(scope===owner,'Profile changed.');
      const headers=new Headers(session);
      for(const k of ['Range','If-Range','If-None-Match','If-Modified-Since','Content-Type'])headers.delete(k);
      if(body)headers.set('Content-Type','application/json');
      for(const [key,value] of Object.entries(extra||{}))headers.set(key,value);
      const response=await request(new URL(base+path,location.origin),{
        headers,method:method||(body?'POST':'GET'),body:body?JSON.stringify(body):undefined,
        signal,mode:'same-origin',redirect:'error',cache:'no-store'
      });
      check(response.ok||gone&&response.status===404,'Silo returned '+response.status+'. Check download permissions or refresh your session.');
      return response;
    }
    const data=async(...a)=>(await api(...a)).json();
    if(op==='preview'){
      check(safe(args.item)&&/^(movie|series)[-:]/i.test(args.item),'Invalid preview.');
      const detail=await data('catalog/items/'+encodeURIComponent(args.item)+'?backdrop_width=7680&logo_width=1920'),result={};
      check(scope===owner,'Profile changed.');
      for(const k of ['year','runtime','overview','content_rating','logo_url','backdrop_url'])
        if(detail[k]!=null)result[k]=detail[k];
      return result;
    }
    if(op==='playbackTitle'){
      check(safe(args.item),'Invalid title.');
      const x=await data('watch/'+encodeURIComponent(args.item));
      return {content_id:x.content_id,title:x.title,series_id:x.series_id,series_title:x.series_title,
        season_number:x.season_number,episode_number:x.episode_number};
    }
    if(op==='now'){
      check(safe(args.item),'Invalid title.');
      const x=await data('watch/'+encodeURIComponent(args.item));
      return {title:x.title,series_title:x.series_title,season_number:x.season_number,episode_number:x.episode_number,cover:await thumbnail(x)};
    }
    if(op==='newest'){
      check(safe(args.item),'Open an episode to follow a show.');
      const detail=await data('watch/'+encodeURIComponent(args.item));
      check(safe(detail.series_id),'Open an episode to follow a show.');
      const root='catalog/series/'+encodeURIComponent(detail.series_id)+'/seasons',seasons=await data(root),episodes=[],labels=[];
      // New episodes arrive in the latest seasons. Season 0 holds specials.
      const numbers=seasons.items.map(s=>s.season_number).filter(n=>Number.isInteger(n)&&n>0).sort((a,b)=>b-a).slice(0,2);
      for(const number of numbers){
        const list=await data(root+'/'+number+'/episodes');
        for(const row of list.items){
          if(!available(row)||!safe(row.content_id)||!row.files?.length||episodes.includes(row.content_id))continue;
          episodes.push(row.content_id);
          labels.push(((detail.series_title||'Series')+' · S'+number+' E'+row.episode_number+(row.title?' · '+row.title:'')).slice(0,200));
        }
      }
      return {series:detail.series_id,title:detail.series_title||detail.series_id,episodes,labels};
    }
    if(op==='versions'){
      check(safe(args.item),'Open a movie or episode.');
      return {versions:versions(await data('watch/'+encodeURIComponent(args.item)))};
    }
    if(op==='speed'){
      // Which server and profile this address has. The speed test runs only on request.
      const result={profile:JSON.parse(owner)[2],serverId:'',ms:0,kbps:0,target:0};
      try{result.serverId=String((await data('system/identity')).server_id||'')}catch(e){if(signal.aborted||scope!==owner)throw e}
      if(!args.test)return result;
      // Silo's own speed test on the path its media takes. Nothing is reported back.
      let cap;
      for(let n=0;n<3;n++){
        const at=performance.now();cap=await data('playback/capabilities');
        const ms=Math.max(1,Math.round(performance.now()-at));
        result.ms=n?Math.min(result.ms,ms):ms;
      }
      result.target=Math.max(0,Math.round(Number(cap.bandwidth_probe_target_kbps)||0));
      if(!cap.features?.includes('connection_speed_v1')||!cap.bandwidth_probe_url)return result;
      const url=new URL(cap.bandwidth_probe_url,location.origin);
      if(url.origin!==location.origin||!url.pathname.startsWith(base))return result;
      url.searchParams.set('size','20000000');
      // Silo may send the test to the host its media comes from, which accepts only these
      // headers. The browser drops Authorization on the way, and the profile token stays here.
      const headers=new Headers();
      for(const [name,value] of session)
        if(/^(?:authorization|x-profile-id|x-silo-(?:device-(?:name|platform|id)|client(?:-(?:family|version|build|channel))?))$/i.test(name))headers.set(name,value);
      headers.set('Accept','application/octet-stream');
      // A failed test says nothing about playback, so it is a note and not an error.
      const stop=new AbortController(),quit=()=>stop.abort();
      signal.addEventListener('abort',quit);
      let limit=setTimeout(quit,8000),from=0,bytes=0,spent=0;
      try{
        const probe=await request(url,{headers,signal:stop.signal,mode:'cors',redirect:'follow',cache:'no-store'});
        if(!probe.ok){
          const wait=parseInt(probe.headers.get('Retry-After'),10);quit();
          result.note=probe.status===429?'Speed test limit reached. Try again '+(wait>0?'in '+wait+' s':'later'):'Speed test failed (HTTP '+probe.status+')';
          return result;
        }
        const body=probe.body.getReader();
        while(true){
          const block=await body.read(),now=performance.now();
          if(block.done)break;
          if(!from){from=now;clearTimeout(limit);limit=setTimeout(quit,3500);continue} // Start the clock once data flows.
          bytes+=block.value.length;spent=now-from;
          if(spent>=3000||(spent>=500&&result.target&&bytes*8/spent>=result.target))break;
        }
      }catch(e){if(signal.aborted)throw e}
      finally{clearTimeout(limit);signal.removeEventListener('abort',quit);quit()}
      check(scope===owner,'Profile changed.');
      if(bytes>=65536&&spent>0)result.kbps=Math.min(1000000,Math.round(bytes*8/spent));
      else result.note=from?'The speed test did not finish':'The speed test did not connect';
      return result;
    }
    if(op==='library'){
      // Browse films by title. Large libraries are sampled in evenly spaced
      // blocks that move once a day, so a schedule built from them is stable.
      const LIMIT=100,PAGES=10,found=new Map();
      const keep=list=>{
        check(Array.isArray(list.items),'Unexpected catalogue response.');
        for(const x of list.items)if(x.type==='movie'&&safe(x.content_id))found.set(x.content_id,{
          content_id:x.content_id,type:x.type,title:x.title,year:x.year,runtime:x.runtime,genres:x.genres,
          poster_url:x.poster_url,user_state:x.user_state,position_seconds:x.position_seconds
        });
      };
      const query='catalog?source=query&type=movie&sort=title&limit='+LIMIT;
      let list=await data(query),sampled=false;
      keep(list);
      if(list.total>LIMIT*PAGES)try{
        const gap=Math.floor(list.total/PAGES),shift=Math.floor(Date.now()/86400000)*37%Math.max(1,gap-LIMIT);
        for(let i=0;i<PAGES;i++)keep(await data('catalog/query',
          {source:'query',type:'movie',sort:'title',order:'asc',limit:LIMIT,seek:i*gap+shift}));
        sampled=true;
      }catch(e){if(signal?.aborted||scope!==owner)throw e} // Older servers page from the start instead.
      for(let page=1;!sampled&&page<PAGES&&list.page?.has_more&&list.page.next_cursor;page++){
        list=await data(query+'&cursor='+encodeURIComponent(list.page.next_cursor));keep(list);
      }
      check(scope===owner,'Profile changed.');
      return [...found.values()];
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
      return list.items.filter(row=>available(row)&&safe(row.content_id)&&row.files?.length).map(row=>({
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
          if(!available(row)||!safe(row.content_id)||number===detail.season_number&&row.episode_number<detail.episode_number)continue;
          if(row.user_data?.played===true){watched.push(row.content_id);continue}
          if(episodes.length>=3||!row.files?.length||episodes.includes(row.content_id))continue;
          episodes.push(row.content_id);sizes.push(String(prefer(row.files,args.quality).file_size||0));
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
        const episodes=[...new Set(list.items.filter(available).map(row=>row.content_id))];
        check(!list.page?.has_more && episodes.includes(args.item) && episodes.every(safe),'Could not confirm the whole season.');
        const labels=episodes.map(id=>{
          const row=list.items.find(x=>x.content_id===id);
          return (detail.series_title||'Series')+' · S'+detail.season_number+' E'+row.episode_number+(row.title?' · '+row.title:'');
        });
        return {episodes,labels};
      }
      const choices=versions(detail),file=String(args.file||prefer(detail.versions,args.quality)?.file_id||'');
      check(/^[1-9]\d*$/.test(file),'Open a playable movie or a specific episode.');
      check(choices.some(v=>v.file===file),'That version is no longer available. Choose another.');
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
      const cover=await thumbnail(detail);
      check(scope===owner,'Profile changed.');
      return {...clean(row),createdHere,title,cover,hdr:!!detail.versions.find(v=>String(v.file_id)===file)?.hdr,version:choices.length>1?choices.find(v=>v.file===file).label:null,seconds:detail.user_data?.position_seconds||0,
        series:detail.series_id,season:detail.season_number,episode:detail.episode_number};
    }
    check(safe(args.id),'Invalid download.');
    const path='downloads/'+encodeURIComponent(args.id);
    // It may have been removed from Silo already, on another device or in the browser.
    if(op==='remove'){await api(path,null,'DELETE',null,true);return {}}
    if(op==='extras'){
      const result={markers:[],subtitles:[]};
      const detail=await data('watch/'+encodeURIComponent(args.item));
      const version=detail.versions?.find(v=>String(v.file_id)===args.file);
      result.hdr=!!version?.hdr;
      const rows=version?.marker_segments||detail.marker_segments||['intro','recap','credits','preview'].map(kind=>({kind,...(version?.[kind]||detail[kind])}));
      // Credits without an end run to the end of the video.
      for(const m of rows)if(m?.kind==='credits'&&m.start_seconds>=0&&m.end_seconds==null)result.markers.push({kind:m.kind,start:+m.start_seconds,end:1e7});
        else if(['intro','recap','credits','preview'].includes(m?.kind)&&m.start_seconds>=0&&m.end_seconds>m.start_seconds)
        result.markers.push({kind:m.kind,start:+m.start_seconds,end:+m.end_seconds});
      const manifest=await request(new URL(base+path+'/manifest',location.origin),{headers:session,signal,mode:'same-origin',redirect:'error',cache:'no-store'});
      if([404,405,501].includes(manifest.status))return result; // Older servers.
      check(manifest.ok,'Silo returned '+manifest.status+'.');
      const formats={srt:'srt',subrip:'srt',vtt:'vtt',webvtt:'vtt',ass:'ass',ssa:'ass'},home=(navigator.language||'en').slice(0,2).toLowerCase();
      const named=code=>{try{return new Intl.DisplayNames([navigator.language||'en'],{type:'language'}).of(code)}catch{return code}};
      const used=new Map();
      for(const s of (await manifest.json()).subtitles||[]){
        const format=formats[String(s.format||'').toLowerCase().replace(/^\./,'')],url=String(s.fetch_url||'').trim();
        if(!format||!/^\/api\/v2\/downloads\/[^/?#\\]+\/subtitles\/[^#\\]+$/.test(url)||url.includes('..')||url.includes('://'))continue;
        const language=String(s.language||'').slice(0,12);
        let label=[language?named(language):'Subtitles',s.forced?'forced':'',s.hearing_impaired?'SDH':''].filter(Boolean).join(' · ');
        const n=(used.get(label)||0)+1;used.set(label,n);if(n>1)label+=' '+n;
        result.subtitles.push({language,label:label.slice(0,80),forced:!!s.forced,format,url});
      }
      // Reading tracks out of a large file is work for the server. Keep the likely ones.
      const rank=s=>s.language.toLowerCase().startsWith(home)?0:/^en/i.test(s.language)?1:2;
      result.subtitles=result.subtitles.map((s,n)=>[rank(s),n,s]).sort((a,b)=>a[0]-b[0]||a[1]-b[1]).slice(0,12).map(x=>x[2]);
      return result;
    }
    if(op==='subtitle'){
      check(/^\/api\/v2\/downloads\/[^/?#\\]+\/subtitles\/[^#\\]+$/.test(args.url)&&!args.url.includes('..'),'Invalid subtitle.');
      const r=await api(args.url.slice('/api/v2/'.length)),text=await r.text();
      check(text.length<8e6,'This subtitle file is too large.');
      const list=JSON.stringify(cues(text,args.format));
      check(list.length>2&&list.length<1.5e6,'This subtitle file has no readable text.');
      return {cues:list};
    }
    if(op==='fetch'){
      // Another address of the same server serves a download that the usual address
      // registered. Name that registration's device. The status stays with its owner.
      check(/^[\w:.-]{1,200}$/.test(args.device||''),'Invalid device.');
      return openFile({id:args.id,revision:0,file_size:0},{'X-Silo-Device-Id':args.device});
    }
    if(op==='complete'){
      await api(path,{revision:args.revision,status:'completed',updated_at:new Date().toISOString()},'PATCH');return {};
    }
    if(op==='begin'){
      const row=(await registry()).find(x=>x.id===args.id);
      check(row && String(row.media_file_id)===args.file,'Download no longer available.');
      check(['ready','completed','downloading','queued','preparing'].includes(row.status),'This download is '+row.status+'.');
      if(['queued','preparing'].includes(row.status))return {waiting:true};
      if(row.status==='ready')await api(path,{revision:row.revision,status:'downloading',updated_at:new Date().toISOString()},'PATCH');
      if(args.elsewhere)return {revision:row.revision,size:String(row.file_size||0),device:session.get('X-Silo-Device-Id')};
      return openFile(row,{});
    }
    throw Error('Unknown download action.');
    async function openFile(row,as){
      const extra=args.start && args.validator?{Range:'bytes='+args.start+'-','If-Range':args.validator}:{};
      const r=await api(path+'/file',null,'GET',{...extra,...as});
      const resume=r.status===206;
      if(resume){
        const match=/^bytes (\d+)-(\d+)\/(\d+)$/.exec(r.headers.get('Content-Range')||'');
        check(match && +match[1]===args.start && +match[2]+1===+match[3],'Incomplete file range.');
      }
      check((resume && r.headers.get('Content-Range')?.startsWith('bytes '+args.start+'-'))||r.status===200,'Unexpected file range.');
      check(!/html|json|mpegurl/i.test(r.headers.get('Content-Type')||''),'Silo did not return a media file.');
      blockSize=args.limit>0?Math.min(BLOCK,Math.max(65536,args.limit*256)):BLOCK;
      tail=null;reader=r.body.getReader();
      const tag=r.headers.get('ETag');
      const size=Number(r.headers.get('Content-Length'))||0;
      return {resume,revision:row.revision,size:String(size?size+(resume?args.start:0):row.file_size||0),
        validator:tag&&!tag.startsWith('W/')?tag:r.headers.get('Last-Modified')||''};
    }
  }
  // At most one block is queued. The page reads the next block while the host
  // decodes and writes the previous one. No paths or arbitrary URLs are supplied by the page.
  // 4 MiB keeps round trips low and the base64 reply well under WebView2's script result limits.
  const BLOCK=4*1024*1024;
  let blockSize=BLOCK;
  async function pull(ticket){
    busy=true;
    try{
      const parts=[];let bytes=0,done=false;
      while(bytes<blockSize){
        const block=tail?{value:tail}:await reader.read();
        if(ticket!==job)return;
        if(block.done){done=true;break}
        const piece=block.value.subarray(0,blockSize-bytes);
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
    preview:(item,signal)=>run('preview',{item,scope},signal),
    playbackTitle:item=>run('playbackTitle',{item,scope},AbortSignal.timeout(30000)),
    library:()=>run('library',{scope},AbortSignal.timeout(60000)),
    following:(series,season)=>run('following',{series,season,scope},AbortSignal.timeout(8000)),
    cancel(){controller?.abort();tail=null;reader=null;job++;busy=false;reply=null},
    start(op,args){
      this.cancel();controller=new AbortController();
      const ticket=job;busy=true;
      run(op,args,controller.signal).then(result=>{if(ticket===job)reply=result})
        .catch(e=>{if(ticket===job)reply={error:e.message||'Download failed'}})
        .finally(()=>{if(ticket===job)busy=false});
      return ticket;
    },
    // Look up titles, versions and seasons or sync progress without ending the current transfer.
    ask(op,args){
      const ticket=++lastAsk;
      asked.set(ticket,false);
      const done=value=>{if(asked.has(ticket))asked.set(ticket,value)};
      (['playbackTitle','season','versions','sync','speed','extras','subtitle','now','newest'].includes(op)?run(op,args,AbortSignal.timeout(op==='subtitle'?170000:45000)):Promise.reject(Error('Unknown request.')))
        .then(done,e=>done({error:e.message||'Request failed'}));
      return ticket;
    },
    answer(ticket){
      if(!asked.has(ticket))return {error:'Session changed. Try again when signed in.'};
      const value=asked.get(ticket);
      if(value)asked.delete(ticket);
      return value;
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
