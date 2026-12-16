document.addEventListener('click',e=>{
 const b=e.target.closest('button');
 if(e.target===$('veil')){dismiss();return;}
 if(!b||b.disabled)return;
 const d=b.dataset;
 if(d.queue)showTab(d.queue);
 else if(d.tab){customEngine=false;settings(d.tab);}
 else if(d.do)execute(d.do);
 else if(d.layout){save({layout:d.layout});render();}
 else if(d.shift)send('offset',{ms:shift+(+d.shift)});
 else if(d.peek!=null)previewResult(+d.peek);
 else if(d.color){save({accent:d.color});all('[data-color]').forEach(x=>x.classList.toggle('on',x===b));}
});
document.addEventListener('change',e=>{
 const node=e.target,k=node.dataset.field;
 if(node.id==='provider')startSearch();
 if(k)save({[k]:node.type==='checkbox'?node.checked:node.type==='range'?+node.value:node.value});
 if(k==='webQueue'){if(prefs.webQueue)execute('webHelp');else settings('queue');}
 if(node.id==='engineList'){
    testResult=null;
    customEngine=node.value==='remote'&&prefs.engine!=='remote';
    if(!customEngine)save({engine:node.value});
    settings('ai');
 }
});
document.addEventListener('input',e=>{
 const n=e.target;
 if(n.id==='query'&&!searchDirty){endSearch();clearResults();searchDirty=true;}
 if(n.type==='range'&&n.dataset.field){n.nextElementSibling.textContent=n.value+n.dataset.unit;n.style.setProperty('--pc',100*(n.value-n.min)/(n.max-n.min)+'%');}
});
document.addEventListener('keydown',e=>{
 if(e.isComposing||e.keyCode===229)return;
 if(popup==='library'){
  const n=e.target;
  if((e.key==='ArrowDown'||e.key==='ArrowUp')&&(n.id==='query'||n.dataset.peek!=null)){
   const a=all('[data-peek]'),i=a.indexOf(n)+(e.key==='ArrowDown'?1:-1);
   (i<0?$('query'):a[Math.min(i,a.length-1)])?.focus();e.preventDefault();return;
  }
  if(e.key==='Enter'&&n.dataset.peek!=null&&+n.dataset.peek===peekIndex&&$('peek').querySelector('[data-do="useResult"]')){
   execute('useResult');e.preventDefault();return;
  }
 }
 if(e.key==='Escape'){if(popup)dismiss();else if(mini)send('mini');else if(queueOpen&&!$('qSearch').hidden)closeFind();else if(queueOpen)toggleQueue(false);else {follow();rest();}e.preventDefault();return;}
 if(e.key==='Enter'&&e.target.id==='query'){execute('search');return;}
 if(popup||e.target.matches('input:not(#seek),textarea,select'))return;
 const k=e.key.toLowerCase();
 if(e.target===seek&&k.startsWith('arrow'))return;
 if(e.ctrlKey&&k===','&&!mini)settings();
 else if(e.ctrlKey&&k==='f'&&!mini)queueOpen?findTrack():library();
 else if(e.ctrlKey||e.altKey||e.metaKey)return;
 else if(k==='m')send('mini');
 else if(k==='q'&&!mini)toggleQueue();
 else if(queueOpen&&!mini&&['arrowup','arrowdown','pageup','pagedown'].includes(k)){
    qList.scrollBy({top:(k.endsWith('up')?-1:1)*(k.startsWith('page')?qList.clientHeight*.8:66),behavior:prefs.motion?'smooth':'instant'});
 }
 else if(k==='t')execute('pin');
 else if(k==='b'){if(sheet?.singleChinese){toast(L('本曲只显示简体中文'));return;}const modes=['both','original','zh'];save({layout:modes[(modes.indexOf(prefs.layout)+1)%3]});render();}
 else if(!song)return;
 else if(k===' '||k==='arrowright'||k==='arrowleft')send(k===' '?'play':k==='arrowright'?'next':'prev');
 else if(k==='['||k===']')send('offset',{ms:shift+(k==='['?-100:100)});
 else if(['arrowup','arrowdown','pageup','pagedown'].includes(k)){browse();view.scrollBy({top:(k.endsWith('up')?-1:1)*(k.startsWith('page')?view.clientHeight*.65:65),behavior:'smooth'});}
 else return;
 e.preventDefault();
});
document.addEventListener('mousedown',e=>{
 if(e.button!==0||e.target.closest('button,input,select,textarea'))return;
 if(e.target.closest('.drag')){if(e.detail===2&&!mini)send('expand');else send('move');}
});
for(const [i,style] of [
 'inset:7px auto 7px 0;width:5px;cursor:ew-resize','inset:7px 0 7px auto;width:5px;cursor:ew-resize',
 'inset:0 7px auto;height:5px;cursor:ns-resize','top:0;left:0;cursor:nwse-resize','top:0;right:0;cursor:nesw-resize',
 'inset:auto 7px 0;height:5px;cursor:ns-resize','bottom:0;left:0;cursor:nesw-resize','bottom:0;right:0;cursor:nwse-resize'
].entries()){
 const div=document.createElement('div');div.className='edge';div.dataset.hit=i+10;div.style.cssText=([3,4,6,7].includes(i)?'width:8px;height:8px;':'')+style;document.body.append(div);
 div.onpointerdown=e=>{
   if(e.button!==0)return;
   e.preventDefault();div.setPointerCapture(e.pointerId);
   const x=e.screenX,y=e.screenY,dpr=devicePixelRatio;
   send('move',{hit:i+10});
   const resize=ev=>send('resize',{dx:Math.round((ev.screenX-x)*dpr),dy:Math.round((ev.screenY-y)*dpr)});
   div.onpointermove=resize;
   div.onpointerup=ev=>{resize(ev);div.onpointermove=null;};
   div.onlostpointercapture=()=>{div.onpointermove=null;div.onpointerup=null;};
 };
}
send('ready');
