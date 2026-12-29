// Run the actual negotiation script against a fake Silo player and capability probe.
(async()=>{
  const results=[];
  async function run(supported,most=160000,fastest=60){
    let party=false,reset,seen;
    const window={frPreferHdrHls:true,frHooks:{party:()=>party},
      MediaSource:{isTypeSupported:()=>true},
      fetch:async(_,init)=>{
        seen=init;
        return new Response(JSON.stringify({versions:[
          {file_id:123,resolution:'2160p',codec_video:'hevc',hdr:true},
          {file_id:124,resolution:'1080p',codec_video:'h264',hdr:false},
          {file_id:125,resolution:'2160p',codec_video:'hevc',hdr:false}]}));
      }};
    const top=window,MediaSource=window.MediaSource;
    const navigator={mediaCapabilities:{decodingInfo:async config=>({
      supported:supported && config.type==='media-source' && config.video.width===3840 &&
        config.video.transferFunction==='pq' && config.video.bitrate<=most*1000 && config.video.framerate<=fastest,smooth:true})}};
    const addEventListener=(event,listener)=>{if(event==='furrow-profile-leaving')reset=listener};
    /* STREAMING_SCRIPT */
    const base=location.origin+'/silo/api/v2/';
    const start=base+'playback/start',replan=base+'playback/id/replan';
    const b={protocol_version:3,playback_attempt_id:'one',file_id:'123',quality_preference:'auto',
      position_seconds:150,bandwidth_cap_kbps:90000,client_capabilities:{max_resolution:'2160p',hdr_details:{hdr10:true,hdr10_max_bitrate_kbps:80000,hdr10_max_frame_rate:24}},
      client_playback_context:{output:{hdr_details:{hdr10:true,hdr10_max_bitrate_kbps:80000,hdr10_max_frame_rate:24}},deliveries:{original_http:{enabled:true},
        progressive:{features:['progressive_range_refusal_v1'],enabled:true,hdr_details:{hdr10:true}},
        hls:{enabled:true,supported_on_device:true,audio_decode_codecs:['aac'],video_codecs:['hevc'],hdr_details:{hdr10:false}}}}};
    async function check(name,change={},expected=false,url=start){
      const init={method:'POST',body:JSON.stringify({...b,...change}),headers:{'X-Fixture':'keep'},signal:new AbortController().signal};
      await window.fetch(url,init);
      const data=JSON.parse(seen.body),d=data.client_playback_context.deliveries;
      if(expected){
        const limits=[d.hls.hdr_details,data.client_playback_context.output.hdr_details,data.client_capabilities.hdr_details];
        if(!d.hls.hdr_details.hdr10 || limits.some(x=>x.hdr10_max_frame_rate!==fastest||x.hdr10_max_bitrate_kbps!==most) ||
           d.original_http.enabled || d.progressive.enabled || data.quality_preference!=='auto' ||
           data.position_seconds!==150 || data.bandwidth_cap_kbps!==90000 ||
           seen.signal!==init.signal || seen.headers!==init.headers)throw Error(name);
      }else if(seen!==init)throw Error(name);
      results.push(name);
    }
    await check('unknown version untouched');
    await window.fetch(base+'watch/movie-test');
    if(!supported){await check('no HDR MediaSource support');return}
    await check('2160p HEVC HDR preserves playback settings',{},true);
    if(most<160000)return;
    await check('track changes retain HLS',{operation:'track_change',file_id:undefined},true,replan);
    await check('unrelated replan',{playback_attempt_id:'two'},false,replan);
    await check('failure recovery stays available',{operation:'failure_recovery'},false,replan);
    await check('1080p unchanged',{file_id:'124'});
    await check('SDR unchanged',{file_id:'125'});
    await check('older Silo unchanged',{protocol_version:2});
    await check('foreign server unchanged',{},false,'https://other.invalid/api/v2/playback/start');
    await check('watch party preparation',{watch_party_preparation:{}});
    party=true;await check('party untouched');party=false;
    window.frPreferHdrHls=false;await check('setting disabled');window.frPreferHdrHls=true;
    reset();await check('profile switch clears cached versions');
  }
  await run(false);await run(true);await run(true,80000,24);
  globalThis.streamingTest=results;
})().catch(error=>globalThis.streamingTest=String(error))
