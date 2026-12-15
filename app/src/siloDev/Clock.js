// Keep Silo's session and its own progress reporter. Only the active video
// borrows the native clock. No credentials or session IDs cross the bridge.
(() => {
  const path=location.pathname;
  let video, time=0, paused=true, ended=false, seek;
  const next=()=>document.querySelector('button[aria-label="Next episode" i]:not(:disabled)');
  const emit=name=>video.dispatchEvent(new Event(name));
  function detach() {
    if(!video)return;
    for(const key of ['paused','currentTime','ended'])delete video[key];
    video=null;
  }
  window.frClock={
    tick(now,stop,finished){
      if(path!==location.pathname)return;
      const v=document.querySelector('video');
      if(!v || (v.readyState<3 && !stop))return;
      if(video!==v){
        detach();
        v.pause();
        video=v;
        paused=true;
        Object.defineProperties(v,{
          paused:{configurable:true,get:()=>paused},
          ended:{configurable:true,get:()=>ended},
          currentTime:{configurable:true,get:()=>time,set:value=>{
            if(Number.isFinite(value)&&value>=0)seek=value;
          }}
        });
      }
      const jumped=time>0 && Math.abs(now-time)>2;
      time=now;
      if(paused!==stop){
        paused=stop;
        if(!paused){emit('play');emit('playing')}
        else emit('pause');
      }
      emit('timeupdate');
      if(jumped)emit('seeked');
      if(finished&&!ended){ended=true;emit('ended')}
      const result={next:!!next(),seek};
      seek=undefined;
      return result;
    },
    next(){
      if(location.pathname!==path)return false;
      const b=next();
      if(!b)return false;
      b.click();return true;
    },
    release(){
      const v=video;
      detach();
      if(v?.isConnected && location.pathname===path && v.readyState && !ended) v.currentTime=time;
      delete window.frClock;
    }
  };
})()
