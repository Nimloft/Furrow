// Executed against the loopback WebView2 page after the theme round trip.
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
  const plan = name => { click('.fr-plan-open'); click('.fr-plan-'+name); };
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
    for (const group of [['frCards','clean','artwork','theme'],['frDensity','large','compact','regular']]) {
      for (const value of group.slice(1)) {
        click('.fr-editor .fr-'+value);
        require(main.dataset[group[0]] === value && get('.fr-editor .fr-'+value).ariaPressed === 'true', value);
      }
    }
    const order = () => [...document.querySelectorAll('section.fr-row')].map(row=>row.style.order).join(',');
    click('.fr-sort button:last-child');
    require(order()==='1,0','Move down');
    click([...dialog.querySelectorAll('.fr-sort')].pop().querySelector('button'));
    require(order()==='0,1','Move up');
    click('.fr-editor .fr-large');
    click('.fr-editor>button:last-child');
    require(main.dataset.frDensity==='regular' && order()==='1000,1000','Reset layout');
    close();
    window.scrollTo(0,document.documentElement.scrollHeight);
    const scrolled=window.scrollY;
    click('.fr-wordmark');
    require(!destination && location.pathname==='/' && (!scrolled || window.scrollY<scrolled), 'Home scroll without reload');
    if(!get('[data-fr-open]'))click('.fr-wordmark');
    require(get('[data-fr-open]')&&get('.fr-wordmark').ariaExpanded==='true','Logo opens navigation at top');
    click('aside a[href="/library/1"]');
    require(destination==='/library/1' && !get('[data-fr-open]'), 'Library');
    click('.fr-menu');
    document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}));
    require(!get('[data-fr-open]') && get('.fr-menu').getAttribute('aria-expanded')==='false','Escape dismisses drawer');
    click('.fr-menu');
    get('#profile').onclick=()=>{
      const popup=document.createElement('div');
      popup.setAttribute('role','menu');
      popup.innerHTML='<button role=menuitem>Settings</button>';
      popup.firstChild.onclick=()=>{destination='settings';popup.remove()};
      document.body.append(popup);
    };
    click('#profile');
    require(get('[data-fr-open]'),'Profile popup closed early');
    click('[role=menuitem]');
    require(destination==='settings','Profile settings');
    click('.fr-backdrop');
    nav(1);
    click('.fr-resume');
    // Press Play swaps the tile for Tonight's pick when Continue Watching leads with the same title.
    if(main.dataset.frTone==='Press Play')require(get('.fr-resume span').textContent.startsWith('TONIGHT')&&/^\/item\//.test(destination),'Tonight tile instead of duplicate resume');
    else require(destination==='/watch/sample','Jump back in');
    click('.fr-actions button');
    require(destination==='/item/demo','Spotlight details');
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
