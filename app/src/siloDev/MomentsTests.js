(async()=>{
  const q=s=>document.querySelector(s),wait=ms=>new Promise(r=>setTimeout(r,ms));
  const assert=(value,name)=>{if(!value)throw Error(name)};
  const click=name=>{
    const b=[...document.querySelectorAll('.fr-context button')].find(n=>n.textContent===name);
    const dialog=q('.fr-context');
    assert(dialog.scrollWidth<=dialog.clientWidth+1,'Horizontal overflow in '+dialog.ariaLabel);
    assert(b,'Missing '+name+' '+q('.fr-context output')?.textContent);b.click();
  };
  const input=name=>q('.fs-body [aria-label="'+name+'"]');
  const auth=profile=>fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Id':profile,'X-Silo-Device-Id':'fixture',Authorization:'fixture'}});
  const original=location.href,old=new Map(furrowCatalogue);
  try{
    await auth('studio');
    const key='furrow.studio.1.'+frOffline.scope(),db=()=>JSON.parse(localStorage.getItem(key));
    frMoments.open('Smart Intermission');input('Minutes').value=1;click('Save timer');click('Close');
    // The fixture has no details for this ID, so the catalogue entry stands.
    furrowCatalogue.set('clip:9',{series_id:'series:two',series_title:'Second show',season_number:1,episode_number:1,title:'Pilot'});
    history.pushState({},null,'/watch/clip:9');
    const early=Date.now()-300000;
    for(let i=0;i<=7;i++)frMoments.tick(i,60,false,false,'Earlier',early+i*1000);
    frMoments.release();
    history.pushState({},null,'/watch/episode:1');
    const now=Date.now()-80000,tick=(t,p=false,end=false,wall=t)=>frMoments.tick(t,60,p,end,'Caption',now+wall*1000);
    tick(0);await wait(300);
    for(let i=1;i<=8;i++)tick(i);
    assert(tick(8,true).status.includes('Finish')&&tick(8,true,false,69).resume,'intermission');
    assert(frMoments.mark(8,''),'bookmark');
    tick(60,true,true,70);
    frMoments.open('Previously On');assert(q('.fs-body').innerText.includes('Caption'),'recap');
    assert(db().recaps.length===2&&db().recaps[0].id==='episode:1'&&q('.fs-body').innerText.includes('Second show'),'recap per show');
    click('Close');frMoments.open('My Moments');input('Optional note').value='Goal';input('Optional note').onchange();
    assert(db().moments[0].note==='Goal','notes');
    const backup={furrow:'moments',version:1,moments:[...db().moments,{id:'movie:9',title:'Old film',time:90,note:'x'.repeat(500),image:'javascript:alert(1)',extra:1},
      {id:'../bad',time:1},{id:'movie:9',time:-4},null]};
    assert(frMoments.restore(JSON.stringify(backup))===1,'import skips duplicates and invalid moments');
    const added=db().moments.at(-1);
    assert(db().moments.length===2&&added.id==='movie:9'&&added.note.length===120&&added.image===''&&!('extra' in added),'imported fields');
    let refused=false;try{frMoments.restore('{"moments":[]}')}catch{refused=true}
    assert(refused&&db().moments.length===2,'foreign file refused');
    const saved=frMoments.backup(),count=db().moments.length;
    assert(frMoments.merge(saved)===null&&db().moments.length===count,'restoring the same backup adds nothing');
    const more=JSON.parse(saved);more.moments.push({id:'movie:9',title:'Old film',time:300,note:'',image:''});
    assert(frMoments.merge(JSON.stringify(more)).count===1&&db().moments.length===count+1,'backup restores a missing moment');
    const films=await frOffline.library();
    assert(films.map(x=>x.content_id).join()==='movie:shelf-1,movie:shelf-2','library pages');
    click('Close');frMoments.release();
    await auth('other');frMoments.open('My Moments');assert(!input('Optional note'),'profile privacy');click('Close');
    await auth('studio');frMoments.open('My Moments');assert(input('Optional note').value==='Goal','persistence');
    click('Close');window.momentsResult=true;
  }catch(e){window.momentsResult=e.message+' '+e.stack}
  finally{
    history.replaceState({},null,original);
    await auth('one');
    furrowCatalogue.clear();old.forEach((x,id)=>furrowCatalogue.set(id,x));
  }
})();
