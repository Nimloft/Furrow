// Progressive remux can fail on WebView2's nonzero byte-range reads.
// Negotiate segmented HEVC with Silo. Never rewrite a media URL or track.
;(()=>{
  if(window!==top || !/^https?:$/.test(location.protocol))return;
  const request=window.fetch.bind(window);
  const versions=new Map(),attempts=new Set();
  let probe,epoch=0;
  // Automatic HDR: hold the start of an HDR title until the display has switched, then
  // load the page again so Silo measures the display afresh. No session exists yet.
  const hdrFiles=new Map(),bright=matchMedia('(dynamic-range: high)');
  const hdr=window.frHdr={wanted:false,release:()=>{}};
  let refusedHdr=false;
  function displaySwitch(){
    return new Promise(resolve=>{
      const done=value=>{clearTimeout(limit);bright.removeEventListener('change',check);hdr.wanted=false;resolve(value)};
      const check=()=>{if(bright.matches)done(true)},limit=setTimeout(()=>done(false),6000);
      bright.addEventListener('change',check);hdr.release=()=>done(false);hdr.wanted=true;
    });
  }
  addEventListener('furrow-profile-leaving',()=>{
    versions.clear();attempts.clear();hdrFiles.clear();epoch++;
  });
  const remember=(collection,key,value)=>{
    if(collection.size>=128)collection.delete(collection.keys().next().value);
    if(collection instanceof Map)collection.set(key,value);else collection.add(key);
  };
  // Silo refuses a 4K file above these limits and plays a 1080p version instead, so
  // claim what the decoder accepts. 4K discs reach about 128 Mbps, and some HDR is 60 fps.
  async function checkMse(){
    const contentType='video/mp4; codecs="hvc1.2.4.L153.B0"';
    if(!window.MediaSource?.isTypeSupported(contentType)||
       !MediaSource.isTypeSupported('audio/mp4; codecs="mp4a.40.2"'))return null;
    const plays=async(kbps,framerate)=>{
      const result=await navigator.mediaCapabilities.decodingInfo({type:'media-source',
        video:{contentType,width:3840,height:2160,bitrate:kbps*1000,framerate,
          colorGamut:'rec2020',transferFunction:'pq',hdrMetadataType:'smpteSt2086'}});
      return result.supported && (result.smooth||result.powerEfficient);
    };
    for(const kbps of [160000,80000])if(await plays(kbps,24))
      return {kbps,fps:await plays(kbps,60).catch(()=>false)?60:24};
    return null;
  }
  const check=()=>probe??=checkMse().catch(()=>null);
  async function prepare(init,start){
    if(!window.frPreferHdrHls || typeof init?.body!=='string' || window.frHooks?.party?.())return init;
    const b=JSON.parse(init.body),attempt=b.playback_attempt_id;
    if(b.protocol_version!==3 || !attempt || b.watch_party_preparation || b.operation==='failure_recovery' ||
       (start?!versions.get(String(b.file_id)):!attempts.has(attempt)))return init;
    const d=b.client_playback_context?.deliveries,h=d?.hls,p=d?.progressive;
    if(!h?.enabled||!h.supported_on_device||!h.video_codecs?.includes('hevc')||
       !h.audio_decode_codecs?.includes('aac')||!p?.hdr_details?.hdr10||
       !p.features?.includes('progressive_range_refusal_v1')||
       b.client_capabilities?.max_resolution!=='2160p'||b.failure)return init;
    const generation=epoch;
    const limit=await Promise.race([check(),new Promise(resolve=>setTimeout(()=>resolve(null),1200))]);
    if(!limit||epoch!==generation||init.signal?.aborted)return init;
    // Keep Silo's bitrate, quality, policy and track choices. Only declare the
    // exact HDR shape verified for MediaSource, never native Dolby Vision.
    h.hdr_details={...h.hdr_details,hdr10:true,hdr10_max_width:3840,hdr10_max_height:2160,
      hdr10_max_bitrate_kbps:limit.kbps,hdr10_max_frame_rate:limit.fps};
    // Silo applies the output's limits as well, and its player stops at 80 Mbps there.
    for(const out of [b.client_playback_context.output?.hdr_details,b.client_capabilities.hdr_details])if(out?.hdr10){
      if(out.hdr10_max_bitrate_kbps)out.hdr10_max_bitrate_kbps=Math.max(out.hdr10_max_bitrate_kbps,limit.kbps);
      if(out.hdr10_max_frame_rate)out.hdr10_max_frame_rate=Math.max(out.hdr10_max_frame_rate,limit.fps);
    }
    p.enabled=false;
    if(d.original_http)d.original_http.enabled=false;
    if(start)remember(attempts,attempt);
    return {...init,body:JSON.stringify(b)};
  }
  window.fetch=async function(input,init){
    const url=new URL(input instanceof Request?input.url:input,location.href);
    const method=(init?.method||input.method||'GET').toUpperCase();
    if(url.origin===location.origin && url.pathname.includes('/api/v2/')){
      if((window.frPreferHdrHls||window.frAutoHdr) && method==='GET' && /\/api\/v2\/watch\/[^/]+$/.test(url.pathname)){
        const generation=epoch,response=await request(input,init);
        if(response.ok)try{
          const data=await response.clone().json();
          if(epoch===generation && Array.isArray(data.versions)){
            for(const v of data.versions)if(v?.file_id!=null){
              remember(hdrFiles,String(v.file_id),!!v.hdr);
              remember(versions,String(v.file_id),!!v.hdr && /^(2160p|4k|uhd)$/i.test(v.resolution) && /^(hevc|h265|h\.265)$/i.test(v.codec_video));
            }
            // Have the answer ready: a late one would leave this title in 1080p.
            if(window.frPreferHdrHls&&[...versions.values()].includes(true))check();
          }
        }catch{/* Unknown metadata leaves Silo's normal negotiation intact. */}
        return response;
      }
      if(method==='POST' && !url.search && /\/api\/v2\/playback\/(?:start|[^/]+\/replan)$/.test(url.pathname)){
        if(window.frAutoHdr && !refusedHdr && !bright.matches && url.pathname.endsWith('/start') && !window.frHooks?.party?.()){
          let file;try{file=String(JSON.parse(init.body).file_id)}catch{/* Not a normal start. */}
          if(hdrFiles.get(file)){
            const generation=epoch;
            if(await displaySwitch()&&epoch===generation&&!init.signal?.aborted){location.reload();return new Promise(()=>{})}
            refusedHdr=true;
          }
        }
        try{init=await prepare(init,url.pathname.endsWith('/start'))}catch{/* pass through */}
      }
    }
    return request(input,init);
  };
})();
