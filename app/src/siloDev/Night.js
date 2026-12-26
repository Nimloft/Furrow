// Night sound: lifts speech, softens loud scenes and plays in stereo.
// Returns on, off, wait, unavailable or lost. A video from another host cannot be
// processed: the browser would silence it, so that sound is left alone.
;(()=>{
  if(window.frNight)return;
  let context;
  const known=new WeakMap();
  function readable(v){
    try{
      const c=document.createElement('canvas');c.width=c.height=1;
      const g=c.getContext('2d');g.drawImage(v,0,0,1,1);g.getImageData(0,0,1,1);return true;
    }catch{return false}
  }
  function wire(entry,on){
    if(entry.on===on)return;
    entry.source.disconnect();entry.on=on;
    if(!on){entry.source.connect(context.destination);return}
    if(!entry.first){
      const low=context.createBiquadFilter(),voice=context.createBiquadFilter(),main=context.createDynamicsCompressor(),limit=context.createDynamicsCompressor();
      low.type='lowshelf';low.frequency.value=120;low.gain.value=-6;
      voice.type='peaking';voice.frequency.value=2200;voice.Q.value=.8;voice.gain.value=4;
      const set=(n,threshold,knee,ratio,attack,release)=>{n.threshold.value=threshold;n.knee.value=knee;n.ratio.value=ratio;n.attack.value=attack;n.release.value=release};
      set(main,-34,20,5,.006,.28);set(limit,-4,0,20,.002,.12);
      low.connect(voice).connect(main).connect(limit).connect(context.destination);
      entry.first=low;
    }
    entry.source.connect(entry.first);
  }
  window.frNight=(v,on)=>{
    let entry=v&&known.get(v);
    if(!entry){
      if(!on)return 'off';
      if(!v||v.readyState<2||!v.videoWidth&&!v.dataset.frLocal)return 'wait';
      if(v.videoWidth&&!readable(v))return 'unavailable';
      try{
        context??=new AudioContext({latencyHint:'interactive'});
        // Keep every channel when the effect is off.
        context.destination.channelCount=Math.max(2,context.destination.maxChannelCount);
        entry={source:context.createMediaElementSource(v),on:null,src:v.currentSrc};
        known.set(v,entry);
      }catch{return 'unavailable'}
    }
    // A connected player can later load a file it is not allowed to read.
    if(entry.src!==v.currentSrc&&v.readyState>=2){
      entry.src=v.currentSrc;
      if(v.videoWidth&&!readable(v))return 'lost'
    }
    if(context.state==='suspended')context.resume().catch(()=>{});
    wire(entry,!!on);
    return on?'on':'off';
  };
})();
