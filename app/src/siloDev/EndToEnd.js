// Executed against the loopback WebView2 page with Noir active.
(() => {
  const get = selector => document.querySelector(selector);
  const require = (ok, message) => { if (!ok) throw Error(message); };
  const click = selector => {
    const node = typeof selector === 'string' ? get(selector) : selector;
    require(node && node.getClientRects().length && !node.disabled, 'Unavailable: '+selector);
    node.click();
  };
  const dialog = get('.fr-editor');
  const main = get('main');
  const nav = n => click('.fr-nav>button:nth-of-type('+n+')');
  function fits(name){
    require(dialog.scrollWidth<=dialog.clientWidth+1,'Horizontal overflow in '+name);
  }
  const plan = name => { click('.fr-plan-open');fits('Plan');click('.fr-plan-'+name);fits(name); };
  const close = () => {
    click('.fr-editor .fr-line button');
    require(!dialog.open, 'Dialog did not close');
  };
  let destination;
  function record(event) {
    const link = event.target.closest('a[href]');
    if (link) { event.preventDefault(); if (link.matches('.sidebar-logo')) event.stopPropagation(); destination = link.pathname; }
  }
  window.addEventListener('click', record, true);
  try {
    click('aside a[href="/library/1"]');
    require(destination==='/library/1','Library');
    click('aside a[href="/search"]');
    require(destination==='/search','Native search');
    click('aside a[href="/library/2"]');
    require(destination==='/library/2','TV library');
    plan('pick');
    const choose=(name,value)=>{
      const menu=get('select[aria-label="'+name+'"]');
      menu.value=value;
      menu.dispatchEvent(new Event('change',{bubbles:true}));
      require(menu.value===value,name);
    };
    choose('Mood','On edge');
    require(get('.fr-filters button').disabled,'No movies state');
    choose('Mood','Light-hearted');
    choose('Genre','Comedy');
    choose('Duration','60');
    require(!get('.fr-result'),'Duration limit');
    choose('Duration','90');
    require(get('.fr-result'),'Comedy match');
    click('.fr-filters input');
    require(dialog.querySelectorAll('.fr-result').length>1,'Unwatched filter');
    close();
    plan('finish');
    for(const n of [30,60,90,120]){
      click([...dialog.querySelectorAll('button')].find(b=>b.textContent==='+'+n+'m'));
      const mins=parseInt(get('.fr-count').textContent,10);
      require(mins>=n-2 && mins<=n,'Finish by '+n);
    }
    destination=null;
    click('.fr-programme');
    require(!dialog.open && destination,'Start programme');
    plan('channels');
    require(get('.fr-programme progress'),'Channel guide');
    close();
    return true;
  } catch (error) { return error.message+' '+error.stack; }
  finally { document.removeEventListener('click',record,true); }
})()
