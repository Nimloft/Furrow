(async()=>{
  const q=s=>document.querySelector(s),all=s=>[...document.querySelectorAll(s)];
  const theme=document.documentElement.dataset.frTheme;
  const assert=(ok,what)=>{if(!ok)throw Error(what)};
  const auth=profile=>fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Id':profile,'X-Silo-Device-Id':'fixture',Authorization:'fixture'}});
  const send=rows=>window.dispatchEvent(new CustomEvent('furrow-items',{detail:rows}));
  const click=name=>{
    const b=all('.fo-hub button').find(b=>b.textContent===name);
    assert(b&&!b.disabled,name+' unavailable');b.click();
  };
  function open(){
    q('.fr-menu').click();
    assert(all('.fo-menu').length===1&&q('.fo-menu').getClientRects().length,'drawer shortcut');
    q('.fo-menu').click();
    const d=q('.fo-hub'),r=d.getBoundingClientRect();
    assert(d.open&&!q('[data-fr-open]')&&r.left>=0&&r.right<=innerWidth+1&&r.bottom<=innerHeight+1,'dialog bounds');
    assert(getComputedStyle(d).backgroundColor===getComputedStyle(document.documentElement).getPropertyValue('--fr-bg').trim().replace(/^#.*/,v=>{
      const probe=document.createElement('div');probe.style.backgroundColor=v;return probe.style.backgroundColor;
    }),'palette');
  }
  async function scan(name){
    click(name);
    for(let i=0;i<80&&q('.fo-content').innerText.includes('Checking seasons');i++)await new Promise(r=>setTimeout(r,50));
    assert(!q('.fo-hub output').textContent,'scan '+q('.fo-hub output').textContent);
  }
  try{
    await auth('radar-'+theme);
    const film={content_id:'movie:radar',title:'Northern Lights',resolution:'1080p'};
    send([film,{content_id:'series:radar',type:'series',title:'Coastlines'}]);
    open();assert(q('.fo-hero').textContent.includes('Compare speeds'),'route tools');
    click('Stream Monitor');
    async function loaded(){
      for(let i=0;i<100&&q('.fo-monitor button')?.disabled;i++)await new Promise(r=>setTimeout(r,40));
      assert(q('.fo-monitor')&&!q('.fo-monitor button').disabled,'stream refresh');
    }
    await loaded();
    const monitor=()=>q('.fo-monitor').innerText,plan=q('.fo-monitor select');
    assert(!plan.value&&monitor().includes('Living room TV')&&monitor().includes('1 paused')&&monitor().includes('Northern Lights'),'household playback');
    plan.value='5';plan.onchange();
    assert(monitor().includes('3 slots left'),'five stream plan');
    plan.value='3';plan.onchange();
    assert(monitor().includes('Only 1 slot left'),'approaching limit');
    click('Refresh');await loaded();
    assert(monitor().includes('Plan limit reached'),'full plan');
    click('Refresh');await loaded();
    assert(monitor().includes('Access denied')&&!monitor().includes('Living room TV')&&!q('.fo-monitor progress'),'denied clears stale usage');
    click('Refresh');await loaded();
    assert(monitor().includes('No playback')&&q('.fo-monitor progress').value===0,'empty household');
    click('Overview');assert(!q('.fo-monitor'),'monitor cleanup');
    click('Start tracking');assert(!q('.fo-new'),'baseline');
    click('Requests');q('.fo-content input').value='The Crossing';q('.fo-content input[type=number]').value=2026;click('Track title');
    click('Shows');q('.fo-content select').value='series:radar';
    await scan('Follow show');assert(q('.fo-content').innerText.includes('S1 E2'),'gap');
    await scan('Check now');assert(q('.fo-content').innerText.includes('No numbered gaps'),'gap cleared');
    const arrivals=[{...film,formats:[{height:1080},{width:3840,height:1600}]},{content_id:'movie:other',title:'River Run'},
      {content_id:'movie:match',title:'The Crossing',year:2026}];
    send(arrivals);send(arrivals);
    click('Library Radar');
    assert(all('.fo-new').length===5,'expected five updates, got '+all('.fo-new').length);
    for(const [name,n] of [['Episodes',2],['Requested',1],['First seen',1],['4K upgrades',1]]){
      click(name);assert(all('.fo-new').length===n,name);
    }
    click('Mark shown as read');click('All');assert(all('.fo-new').length===4,'filtered read');
    click('Overview');assert(q('.fo-stats b').textContent==='4','badge');
    await auth('empty-'+theme);assert(!q('.fo-hub[open]'),'profile closes Hub');
    open();assert(!q('.fo-stats'),'other profile');click('Close');
    await auth('radar-'+theme);open();click('Library Radar');
    assert(all('.fo-new').length===4&&q('.fo-content').innerText.includes('Gap filled'),'persistent events');
    assert(q('.fo-content').scrollWidth<=q('.fo-content').clientWidth+1,'horizontal overflow');
    assert(q('.fo-new').getBoundingClientRect().bottom<=q('.fo-content').getBoundingClientRect().bottom+1,'first update below fold');
    window.radarResult=theme;
  }catch(e){window.radarResult=e.message+' '+e.stack}
})();
