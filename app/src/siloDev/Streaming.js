// Progressive remux can fail on WebView2's nonzero byte-range reads.
// Negotiate segmented HEVC with Silo. Never rewrite a media URL or track.
;(()=>{
  if(window!==top || !/^https?:$/.test(location.protocol))return;
  const request=window.fetch.bind(window);
  const versions=new Map(),attempts=new Set();
  let probe,epoch=0;
  addEventListener('furrow-profile-leaving',()=>{
    versions.clear();attempts.clear();epoch++;
  });
  const remember=(collection,key,value)=>{
    if(collection.size>=128)collection.delete(collection.keys().next().value);
    if(collection instanceof Map)collection.set(key,value);else collection.add(key);
  };
  async function checkMse(){
    const contentType='video/mp4; codecs="hvc1.2.4.L153.B0"';
    if(!window.MediaSource?.isTypeSupported(contentType)||
       !MediaSource.isTypeSupported('audio/mp4; codecs="mp4a.40.2"'))return false;
    const result=await navigator.mediaCapabilities.decodingInfo({type:'media-source',
      video:{contentType,width:3840,height:2160,bitrate:80000000,framerate:24,
        colorGamut:'rec2020',transferFunction:'pq',hdrMetadataType:'smpteSt2086'}});
    return result.supported && (result.smooth||result.powerEfficient);
  }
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
    probe??=checkMse().catch(()=>false);
    if(!await Promise.race([probe,new Promise(resolve=>setTimeout(()=>resolve(false),1200))])||
       epoch!==generation||init.signal?.aborted)return init;
    // Keep Silo's bitrate, quality, policy and track choices. Only declare the
    // exact HDR shape verified for MediaSource, never native Dolby Vision.
    h.hdr_details={...h.hdr_details,hdr10:true,hdr10_max_width:3840,hdr10_max_height:2160,
      hdr10_max_bitrate_kbps:80000,hdr10_max_frame_rate:24};
    p.enabled=false;
    if(d.original_http)d.original_http.enabled=false;
    if(start)remember(attempts,attempt);
    return {...init,body:JSON.stringify(b)};
  }
  window.fetch=async function(input,init){
    const url=new URL(input instanceof Request?input.url:input,location.href);
    const method=(init?.method||input.method||'GET').toUpperCase();
    if(url.origin===location.origin && url.pathname.includes('/api/v2/')){
      if(window.frPreferHdrHls && method==='GET' && /\/api\/v2\/watch\/[^/]+$/.test(url.pathname)){
        const generation=epoch,response=await request(input,init);
        if(response.ok)try{
          const data=await response.clone().json();
          if(epoch===generation && Array.isArray(data.versions)){
            for(const v of data.versions)if(v?.file_id!=null)
              remember(versions,String(v.file_id),!!v.hdr && /^(2160p|4k|uhd)$/i.test(v.resolution) && /^(hevc|h265|h\.265)$/i.test(v.codec_video));
          }
        }catch{/* Unknown metadata leaves Silo's normal negotiation intact. */}
        return response;
      }
      if(method==='POST' && !url.search && /\/api\/v2\/playback\/(?:start|[^/]+\/replan)$/.test(url.pathname)){
        try{init=await prepare(init,url.pathname.endsWith('/start'))}catch{/* pass through */}
      }
    }
    return request(input,init);
  };
})();
