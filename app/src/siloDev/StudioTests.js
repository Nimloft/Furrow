(async()=>{
  const q=s=>document.querySelector(s),wait=ms=>new Promise(r=>setTimeout(r,ms));
  const assert=(value,name)=>{if(!value)throw Error(name)};
  const click=name=>{
    const b=[...document.querySelectorAll('.fs-studio button')].find(n=>n.textContent===name);
    assert(b,'Missing '+name+' '+q('.fs-studio output')?.textContent);b.click();
  };
  const input=name=>q('.fs-body [aria-label="'+name+'"]');
  const auth=profile=>fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Id':profile,'X-Silo-Device-Id':'fixture',Authorization:'fixture'}});
  const original=location.href,old=new Map(furrowCatalogue);
  try{
    await auth('studio');
    const key='furrow.studio.1.'+frOffline.scope(),db=()=>JSON.parse(localStorage.getItem(key));
    furrowCatalogue.clear();
    for(const [id,title] of [['movie:sample','Gem'],['movie:2','Classic'],['series:sample','Adventure']])
      furrowCatalogue.set(id,{content_id:id,title,type:id.split(':')[0],runtime:82,genres:['Comedy'],year:1996,rating:9,collection_name:'Saga'});
    q('.fr-studio-open').click();
    assert(q('.fs-studio').open&&q('.fs-body').innerText.includes('Gem'),'mixes');
    assert(q('.fs-studio nav').children.length===11,'all pages');
    click('Watch Together Picks');
    input('Classic').click();input('Genre').value='Comedy';click('Next viewer');
    input('Classic').click();input('Max minutes').value=90;click('Find a match');
    assert(q('.fs-body').innerText.includes('Gem')&&!q('.fs-body').innerText.includes('Classic'),'vote');
    click('Franchise Navigator');input('Missing title').value='Missing film';click('Add title');
    input('Order').selectedIndex=1;input('Order').onchange();
    assert(db().paths[0].rows.length===4&&q('.fs-body').innerText.includes('Missing film'),'franchise');
    const story=document.querySelectorAll('.fs-body [aria-label="Story"]')[1];
    story.value=1;story.onchange();
    assert(input('Story').closest('.fs-line').textContent.includes('Classic'),'chronological ordering');
    input('Order').selectedIndex=2;input('Order').onchange();
    const rank=document.querySelectorAll('.fs-body [aria-label="Recommended"]')[2];
    rank.value=1;rank.onchange();
    assert(input('Recommended').closest('.fs-line').textContent.includes('Adventure'),'recommended order');
    click('Furrow Shuffle');click('Load episodes');
    for(let i=0;i<50&&!q('.fs-body details');i++)await wait(50);
    click('Toggle season');q('[data-episode]').click();input('Playlist name').value='My list';click('Save playlist');
    assert(db().lists[0].ids.length===3,'episode exclusions');
    click('Cinema Automation');assert(q('.fs-body button'),'routine');
    click('Smart Intermission');input('Minutes').value=1;click('Save timer');click('Close');
    history.pushState({},null,'/watch/episode:1');
    const now=Date.now()-80000,tick=(t,p=false,end=false,wall=t)=>frStudio.tick(t,60,p,end,'Caption',now+wall*1000);
    tick(0);await wait(300);
    for(let i=1;i<=8;i++)tick(i);
    assert(frStudio.credits().includes('Hero'),'cast');
    assert(tick(8,true).status.includes('Finish')&&tick(8,true,false,69).resume,'intermission');
    assert(frStudio.mark(8,''),'bookmark');
    tick(60,true,true,70);
    frStudio.open('Previously On');assert(q('.fs-body').innerText.includes('Caption'),'recap');
    click('My Moments');input('Optional note').value='Goal';input('Optional note').onchange();
    assert(db().moments[0].note==='Goal','notes');
    click('Furrow Insights');input('Report').selectedIndex=1;input('Report').onchange();
    assert(db().logs[0].seconds===8&&db().logs[0].done&&q('.fs-body').innerText.includes('00:00:08'),'wrapped');
    click('Close');frStudio.release();
    const fixture=db();
    fixture.episodes.slice(0,3).forEach(x=>x.user_state={played:true});
    fixture.logs[0].genres=['Comedy'];
    localStorage.setItem(key,JSON.stringify(fixture));
    Object.assign(furrowCatalogue.get('movie:sample'),{position_seconds:14,directors:['Director'],popularity:5});
    Object.assign(furrowCatalogue.get('movie:2'),{directors:['Director'],user_state:{played:true,watched_count:2}});
    Object.assign(furrowCatalogue.get('series:sample'),{season_count:1,popularity:90,added_at:new Date().toISOString()});
    await auth('other');await auth('studio');
    frStudio.open('Furrow Mixes');
    const mixes=input('Mix');
    assert(mixes.length===12,'all mixes '+[...mixes.options].map(n=>n.value));
    for(let i=0;i<mixes.length;i++){
      mixes.selectedIndex=i;mixes.onchange();assert(q('.fs-body .fs-line button'),mixes.value);
    }
    click('Close');
    fixture.episodes.forEach(x=>x.user_state={played:false});
    localStorage.setItem(key,JSON.stringify(fixture));
    await auth('other');frStudio.open('My Moments');assert(!input('Optional note'),'profile privacy');click('Close');
    await auth('studio');frStudio.open('My Moments');assert(input('Optional note').value==='Goal','persistence');
    click('Close');window.studioResult=true;
  }catch(e){window.studioResult=e.message+' '+e.stack}
  finally{
    history.replaceState({},null,original);
    furrowCatalogue.clear();old.forEach((x,id)=>furrowCatalogue.set(id,x));
    await auth('one');
  }
})();
