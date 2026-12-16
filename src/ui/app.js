'use strict';
const $=id=>document.getElementById(id), all=(q,root=document)=>Array.from(root.querySelectorAll(q));
const html=document.documentElement, view=$('viewport'), list=$('lines'), seek=$('seek');
const glyphs={
 globe:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0ZM3 12h18M12 3c5 4 5 14 0 18M12 3c-5 4-5 14 0 18',
 queue:'M3 5h17M3 10h10M3 15h7M17 18V10l4 1.6M17 18a3 2.5 0 1 1-6 0 3 2.5 0 1 1 6 0Z',
 heart:'M12 20.5 4 13C-2 7 6.4-.2 12 6.1 17.6-.2 26 7 20 13Z',
 down:'M6 9l6 6 6-6',mini:'M4 4h16q2 0 2 2v12q0 2-2 2H4q-2 0-2-2V6q0-2 2-2ZM12 11h7v6h-7z',
 pin:'M15 3l6 6m-1-1-6 7-1 5-9-9 5-1 7-6M8 16l-5 5',
 gear:'M9.5 3l.6-1h3.8l1 2.7 2 .9 2.6-1 2 3.3-1.9 2.2.2 2-.2 1.8 1.9 2.2-2 3.3-2.6-1-2 .9-1 2.7h-3.8l-1-2.7-2-.9-2.6 1-2-3.3 1.9-2.2-.2-2 .2-1.8-1.9-2.2 2-3.3 2.6 1 2-.9.4-1.7ZM15.5 12a3.5 3.5 0 1 1-7 0 3.5 3.5 0 1 1 7 0',
 min:'M4 12h16',max:'M5 5h14v14H5z',close:'M5 5l14 14M5 19 19 5',restore:'M4 4h6M4 4v6M4 4l7 7M20 20h-6m6 0v-6m0 6-7-7',
 prev:'M5 4Q4 4 4 5v14q0 1 1 1h1.3q1 0 1-1v-6.3L18 19.5q2 1.2 2-1V5.4q0-2-2-1L7.3 11.3V5q0-1-1-1Z',
 next:'M19 4q1 0 1 1v14q0 1-1 1h-1.3q-1 0-1-1v-6.3L6 19.5q-2 1.2-2-1V5.4q0-2 2-1l10.7 6.9V5q0-1 1-1Z',
 play:'M6 4.8Q6 2 8.5 3.5l12 7q2.6 1.5 0 3l-12 7Q6 22 6 19.2Z',pause:'M5 5q0-1.5 1.5-1.5h2Q10 3.5 10 5v14q0 1.5-1.5 1.5h-2Q5 20.5 5 19ZM14 5q0-1.5 1.5-1.5h2Q19 3.5 19 5v14q0 1.5-1.5 1.5h-2Q14 20.5 14 19Z',
 search:'M18 10.5a7.5 7.5 0 1 1-15 0 7.5 7.5 0 1 1 15 0Zm-2.2 5.3L21 21',
 clock:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0M12 7v5l3 2',text:'M3 19 9 5l6 14m-10-5h8m3-2q5-2 5 1v6m0-4q-6-1-5 3 1 2 5 0',
 ai:'M10 3q1.5 7.5 8 9-6.5 1.5-8 9-1.5-7.5-8-9 6.5-1.5 8-9ZM19 2v6m-3-3h6m-3 11v4m-2-2h4',
 follow:'M3 12h3m12 0h3m-9-9v3m0 12v3M20 12a8 8 0 1 1-16 0 8 8 0 0 1 16 0M14 12a2 2 0 1 1-4 0 2 2 0 0 1 4 0',
 lines:'M3 5h18M3 12h10M3 19h8m4-1 2 2 5-6',sound:'M3 9v6m4-9v12m5-15v18m5-15v12m4-9v6',settings:'M4 7h8m4 0h4M4 17h3m4 0h9M16 7a2 2 0 1 1-4 0 2 2 0 0 1 4 0M11 17a2 2 0 1 1-4 0 2 2 0 0 1 4 0',
 keyboard:'M4 5h16q2 0 2 2v10q0 2-2 2H4q-2 0-2-2V7q0-2 2-2M6 9h.2M10 9h.2M14 9h.2M18 9h.2M6 12h.2M10 12h.2M14 12h.2M18 12h.2M8 15h8',
 file:'M4 5h6l2 3h8q2 0 2 2v8q0 2-2 2H4q-2 0-2-2V7q0-2 2-2Z',music:'M9 17V5l11-2v12M9 17a3.5 3 0 1 1-7 0 3.5 3 0 1 1 7 0m11-2a3.5 3 0 1 1-7 0 3.5 3 0 1 1 7 0',
 retry:'M20 11a8 8 0 1 0-2 7M20 4v7h-7'
};
function icon(name){const fill=['play','pause','next','prev'].includes(name);return '<svg viewBox="0 0 24 24" aria-hidden="true" fill="'+(fill?'currentColor':'none')+'" stroke="'+(fill?'none':'currentColor')+'" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="'+glyphs[name]+'"/></svg>';}
function icons(root=document){all('[data-icon]',root).forEach(n=>{n.innerHTML=icon(n.dataset.icon);if(n.title)n.setAttribute('aria-label',n.title);});}
icons();
const send=(action,body={})=>window.chrome.webview.postMessage({action,...body});
const esc=s=>String(s??'').replace(/[<>&"']/g,x=>({'<':'&lt;','>':'&gt;','&':'&amp;','"':'&quot;',"'":'&#39;'}[x]));
let msgTO;
function toast(msg){$('toast').textContent=L(msg);$('toast').classList.add('show');clearTimeout(msgTO);msgTO=setTimeout(()=>$('toast').classList.remove('show'),3100);}
function clock(t){t=Math.max(0,Math.floor(t)||0);return Math.floor(t/60)+':'+String(t%60).padStart(2,'0');}
const signed=n=>(n>0?'+':'')+(n/1000).toFixed(1)+' s';
let clipOffset=null;
let prefs={},song=null,rows=[],sheet=null,focus=-3,translation={},sources=[],mini=false,manual=false,live=false,hasKey=false,installed=true;
let tm={duration:0,position:0,rate:1,playing:false},anchor=0,shift=0,dragSeek=false,hold=0,scrollId=0,err=false,engineLabel='',popup='',listenNote='',testResult=null;
function save(delta,key){prefs={...prefs,...delta};send('prefs',key===undefined?{value:prefs}:{value:prefs,key});}
function elapsed(){let pos=tm.position+(tm.playing?(performance.now()-anchor)/1000*tm.rate:0);return Math.max(0,Math.min(tm.duration||86400,pos));}
function clipPending(){return song?.preview&&!live&&clipOffset===null&&rows.length>0&&rows[0].time>=0}
function offset(){return shift+(prefs.offset||0)+(clipOffset||0);}
function activeAt(lines,seconds){
 let lo=0,hi=lines.length;
 while(lo<hi){const mid=(lo+hi)>>1;if(lines[mid].time<=seconds)lo=mid+1;else hi=mid;}
 return lo-1;
}
function tick(){
 if(!song)return;
 let pos=elapsed();
 if(!dragSeek){
   seek.value=tm.duration?pos/tm.duration*1000:0;
   seek.style.setProperty('--pc',seek.value/10+'%');
   $('elapsed').textContent=clock(pos);
 }
 if(rows.length){
    let idx=clipPending()?-2:rows[0].time<0?-1:activeAt(rows,pos+offset()/1000);
    if(mini&&prefs.miniPreview&&rows[0].time>=0)miniClock(pos+offset()/1000,idx);
    if(idx!==focus){focus=idx;paint();updateMini();if(!browsing())center(true);if(auditing)auditView();}
 }
}
setInterval(tick,55);
function paint(){
 for(let [i,n] of Array.from(list.children).entries()){
   const d=Math.abs(i-focus);
   n.className='line'+((tm.canSeek||song?.preview)&&rows[i].time>=0?' clickable':'')+(focus<0?(rows[i].time<0?' l1':i<2?' l1':' l2'):d===0?' current':d<=2?' l'+d:'');
 }
}
function pair(i){
 const r=rows[i];if(!r)return ['', ''];
 const zh=translation[i]||r.zh||'';
 return [prefs.layout==='zh'&&zh?zh:r.text,prefs.layout==='both'&&zh!==r.text?zh:''];
}
function fillRow(n,i){
 const [a,b]=pair(i);n.textContent=a;
 if(b){const s=document.createElement('span');s.textContent=b;n.append(s);}
 if(prefs.layout!=='original'&&(translation[i]||rows[i].zh)){
   const via=L(rows[i].provider)||(!rows[i].zh&&needsAi?L('AI 补译'):manual?L('手动译文'):L('已有译文'));
   n.title=[rows[i].time>=0?clock(rows[i].time):'',via,tm.canSeek&&rows[i].time>=0?song?.preview?L('点击此行对齐试听'):L('点击跳转'):''].filter(Boolean).join(' · ');
 }
}
function render(){
 list.replaceChildren();let part=document.createDocumentFragment();
 rows.forEach((row,i)=>{
  const n=document.createElement('button');n.tabIndex=-1;
  n.dataset.i=i;
  if(row.time>=0)n.title=clock(row.time)+(song?.preview?' · '+L('点击此行对齐试听'):tm.canSeek?L(' · 点击跳转'):'');
  fillRow(n,i);
  part.append(n);
 });
 list.append(part);focus=-3;tick();updateMini();if(!browsing())center(false);
}
function center(motion){
 if(!rows.length||clipPending()||mini||!prefs.follow||rows[0].time<0)return;
 const el=list.children[Math.max(0,focus)];if(!el)return;
 const target=el.offsetTop+el.offsetHeight/2-view.clientHeight*.46;
 const from=view.scrollTop,diff=target-from;
 const id=++scrollId;
 if(!motion||!prefs.motion||Math.abs(diff)>view.clientHeight*1.6){view.scrollTop=target;return;}
 const start=performance.now();
 function step(t){
  if(scrollId!==id)return;
  const frac=Math.min(1,Math.max(0,(t-start)/355));
  view.scrollTop=from+diff*(1-Math.pow(1-frac,3));
  if(frac<1)requestAnimationFrame(step);
 }
 requestAnimationFrame(step);
}
function browsing(){return hold>performance.now()||!prefs.follow;}
let restoreTO;
function browse(){
 if(!rows.length)return;
 scrollId++;clearTimeout(restoreTO);
 if(clipPending()||!prefs.follow||rows[0].time<0)return;
 hold=performance.now()+prefs.returnAfter*1000;
 $('back').hidden=false;restoreTO=setTimeout(follow,prefs.returnAfter*1000);
}
function follow(){hold=0;clearTimeout(restoreTO);$('back').hidden=true;center(true);}
view.addEventListener('wheel',browse,{passive:true});
view.addEventListener('touchstart',browse,{passive:true});
list.addEventListener('click',e=>{
 const l=e.target.closest('.line');if(!l||(!tm.canSeek&&!song?.preview))return;
 const time=rows[Number(l.dataset.i)]?.time;
 if(time>=0&&song?.preview&&!live){
   clipOffset=Math.round((time-elapsed())*1000)-shift-(prefs.offset||0);
   status();tick();follow();toast(L('已按当前歌词对齐试听'));return;
 }
 if(time>=0){send('seek',{time:Math.max(0,time-offset()/1000)});follow();}
});
seek.oninput=()=>{dragSeek=true;seek.style.setProperty('--pc',seek.value/10+'%');$('elapsed').textContent=clock(seek.value/1000*tm.duration);};
seek.onchange=()=>{const time=seek.value/1000*tm.duration;send('seek',{time});tm.position=time;anchor=performance.now();dragSeek=false;follow();tick();};
seek.onblur=()=>dragSeek=false;
seek.onpointercancel=()=>dragSeek=false;
let credit='',readyCount=0,needsAi=false;
function translateLabel(engine,done=0,total=0){
 let provider=sourceName(credit).replace('网易云音乐','网易云');
 if(!provider&&readyCount)provider=manual?L('手动译文'):L('已有译文');
 const ai=engine==='local'?L('本地 AI'):engine==='remote'?L('在线 AI'):L('AI 已关闭');
 if(total>done)return (provider?provider+L(' · 补译 '):L('AI 翻译 '))+done+'/'+total;
 if(provider)return provider+(needsAi?' + AI':provider.endsWith(L('译文'))?'':L('译文'));
 return needsAi||engine==='off'?ai:L('中文原词');
}
function status(){
 let description=sheet?(L(sheet.from)+(sheet.instrumental?L(' · 纯音乐'):sheet.estimated?rows[0]?.time<0?L(' · 无时间轴'):L(' · 估算时间'):' · '+(live?L('实时'):L('逐行同步')))):live?L('AI 听写中'):L('歌词来源');
 $('clipNote').hidden=!clipPending();
 if(song?.preview&&!live&&sheet)description=clipPending()?L('Spotify 试听片段'):L('试听 · 已对齐');
 $('match').innerHTML=icon(live?'sound':'lines')+'<span>'+esc(description)+'</span>';
 $('match').title=(L(sheet?.info)||description)+L(' · 搜索或导入歌词');
 $('engine').innerHTML='<i>'+icon('ai')+'</i><span>'+esc(engineLabel||({local:L('本地 AI'),remote:L('在线 AI'),off:L('AI 已关闭')}[prefs.engine]))+'</span>';
 $('engine').classList.toggle('err',err);
 $('engine').title=(credit?sourceName(credit)+L(' · 已匹配 ')+readyCount+L(' 行中文译文\n'):'')+(err?L('点击重试 AI 补译'):needsAi?L('仅用 AI 补译缺行 · 翻译设置'):L('翻译设置'));
 $('shift').textContent=shift||prefs.offset?signed(shift+(prefs.offset||0)):'';
 $('sync').classList.toggle('on',!!offset());
 if($('songOffset'))$('songOffset').textContent=signed(shift);
}
function miniPhase(start,end,position){
 if(!(end>start))return 0;
 return Math.min(1,Math.max(0,(position-start)/(end-start)));
}
function miniClock(pos,idx){
 const next=rows[idx+1]?.time;
 if(next==null||next<0)return;
 const phase=miniPhase(rows[idx]?.time||0,next,pos);
 $('miniRing').style.strokeDashoffset=String(1-phase);
 $('miniNext').classList.toggle('soon',next-pos<=1.2);
}
function miniLines(lines,index,layout,translated,preview,mode='follow'){
 const current=index<0&&lines[0]?.time<0?0:index;
 function lineAt(i){
   const row=lines[i];if(!row)return ['',''];
   const zh=translated[i]||row.zh||'';
   return [layout==='zh'&&zh?zh:row.text,layout==='both'&&zh&&zh!==row.text?zh:''];
 }
 const [main,sub]=lineAt(current);
 const next=preview?Math.max(0,current+1):-1;
 const [first,second]=lineAt(next);
 const upcoming=mode==='zh'?translated[next]||lines[next]?.zh||first:mode==='original'?lines[next]?.text||'':first;
 return {main,sub,upcoming,nextZh:mode==='follow'?second:''};
}
function fitMini(){
 if(!mini||$('miniNext').hidden)return;
 const box=$('miniNext').closest('.miniText');
 box.classList.remove('noTitle','oneLine','noNextZh');
 const available=window.innerHeight-(window.innerWidth>480?28:20);
 for(const cls of ['noTitle','noNextZh','oneLine']){
   if(box.scrollHeight<=available)break;
   box.classList.add(cls);
 }
}
window.addEventListener('resize',()=>{if(mini)requestAnimationFrame(fitMini)});
function updateMini(){
 if(!mini)return;
 $('miniTitle').textContent=song?song.title+'  ·  '+song.artist:L('听澜');
 if(clipPending()){
   $('miniLine').textContent=L('Spotify 试听片段');$('miniZh').hidden=false;
   $('miniZh').textContent=L('还原后点选正在唱的歌词');$('miniNext').hidden=true;return;
 }
 const {main,sub,upcoming,nextZh}=miniLines(rows,focus,prefs.layout,translation,prefs.miniPreview!==false,prefs.miniPreviewLayout);
 $('miniLine').textContent=main||(rows.length?'♪  '+L('前奏'):$('empty').querySelector('h2')?.textContent||L('等待播放'));
 $('miniZh').textContent=sub;$('miniZh').hidden=!sub;
 $('miniNextLine').textContent=upcoming;
 $('miniNext').hidden=!upcoming;
 $('miniNextZh').textContent=nextZh;$('miniNextZh').hidden=!nextZh;
 $('miniNext').setAttribute('aria-label',L('下一句 · ')+[upcoming,nextZh].filter(Boolean).join(' · '));
 $('miniRing').style.visibility=rows[0]?.time>=0?'visible':'hidden';
 $('miniNext').classList.remove('soon');
 $('miniNext').closest('.miniText').classList.remove('noTitle','noNextZh','oneLine');
 if(upcoming){miniClock(elapsed()+offset()/1000,focus);fitMini();}
}
function blank(symbol,title,note,buttons=''){
 credit='';readyCount=0;needsAi=false;
 rows=[];list.replaceChildren();sheet=null;translation={};focus=-3;engineLabel='';err=false;
 $('empty').hidden=false;$('empty').innerHTML='<i>'+icon(symbol)+'</i><h2>'+esc(title)+'</h2><p>'+esc(note)+'</p><div class="actions">'+buttons+'</div>';
 view.scrollTop=0;follow();status();updateMini();
}
function cover(src){
 for(const id of ['cover','blur','miniCover']){
   const image=$(id);
   if(src){image.hidden=false;image.src=src;}else{image.hidden=true;image.removeAttribute('src');}
 }
}
let auditing=false,auditTimer,pro=false,speechPro=false,speechDownload=false,installing=false,modelPercent=0,songAt=0;
function auditView(){
 if(!auditing||!song)return;
 send('audit',{at:elapsed(),lyricsAt:elapsed()+offset()/1000,clip:song.preview,mini,since:performance.now()-songAt,focus,start:rows[focus]?.time,end:rows[focus+1]?.time,count:rows.length,zh:rows.filter((x,i)=>x.zh||translation[i]).length,via:engineLabel,queue:queueData.list?.items?.length||0,idx:queueData.list?.index,playing:tm.playing});
}
let lastBlank=null;
function settingsApplied(d){
 const languageChanged=setLanguage(d.language||'zh');
 pro=!!d.pro;speechPro=!!d.speechPro;speechDownload=!!d.speechDownload;installing=!!d.installing;modelPercent=d.modelPercent||0;
 auditing=d.qa;
 if(auditing&&!auditTimer)auditTimer=setInterval(auditView,900);
 const previous=prefs;const was=mini;
 prefs=d.prefs;mini=d.mini;hasKey=d.hasKey;installed=d.installed;
 html.className=[prefs.theme,mini?'mini':'',d.expanded?'maximized':'',!prefs.motion?'reduced':''].join(' ');
 for(const [k,v] of Object.entries({font:prefs.font+'px',sub:prefs.subFont+'px',gap:prefs.gap+'px',align:prefs.align,accent:prefs.accent}))html.style.setProperty('--'+k,v);
 $('pin').classList.toggle('on',prefs.pin);
 $('expand').innerHTML=icon(d.expanded?'restore':'max');
 all('[data-layout]').forEach(n=>n.classList.toggle('on',n.dataset.layout===prefs.layout));
 if((!prefs.follow||rows[0]?.time<0)&&rows.length){$('back').hidden=true;clearTimeout(restoreTO);}
 if(rows.length){
  if(previous.layout!==prefs.layout||list.dataset.mode!==prefs.layout)render();
  list.dataset.mode=prefs.layout;
  if(!prefs.follow&&previous.follow)view.scrollTop=list.children[Math.max(focus,0)]?.offsetTop-view.clientHeight/2;
  if(!mini&&!browsing())requestAnimationFrame(()=>center(false));
 }
 if(mini!==was){dismiss();$('toast').classList.remove('show');}
 if(languageChanged){
   if(song){
     $('appName').textContent=L(song.app);
     $('source').title=L('播放来源 · ')+L(song.app);
   }
   if(rows.length){
     engineLabel=err?L('翻译未完成，点击重试'):translateLabel(prefs.engine);
     render();
   }else if(lastBlank)receive(...lastBlank);
   if(queueData)applyQueue(queueData);
   if(popup==='prefs')settings(tab);
 }
 status();updateMini();
}
function receive(type,d){
 if(['idle','loading','none','listening'].includes(type))lastBlank=[type,d];
 else if(['prepared','sheet','song'].includes(type))lastBlank=type==='sheet'&&d.item.instrumental?[type,d]:null;
 switch(type){
  case 'queue':applyQueue(d);break;
  case 'account':accountChanged(d);break;
  case 'openedList':if(queueOpen)showTab('queue');toast(L('已发送歌单到桌面版'));break;
  case 'config':settingsApplied(d);break;
  case 'sources':sources=d;break;
  case 'toast':toast(d);break;
  case 'idle':
    clipOffset=null;song=null;tm.playing=false;$('source').title=L('选择播放来源');document.body.classList.add('idle');cover(null);$('appName').textContent=prefs.source?.startsWith('spotify')?'Spotify':'YouTube Music';
    $('source').classList.toggle('spotify',prefs.source?.startsWith('spotify'));
    blank('music',L('等你播放一首歌'),L('打开 YouTube Music 或 Spotify，播放后歌词会自动出现。'),
     '<button class="primary" data-do="open">'+L('打开桌面版')+'</button><button class="secondary" data-do="insideWeb">'+L('内置网页')+'</button><button class="secondary" data-do="browser">'+L('外部浏览器')+'</button><button class="secondary" data-do="spotify">Spotify</button>');break;
  case 'song':
    clipOffset=null;songAt=performance.now();
    rows=[];focus=-3;translation={};list.replaceChildren();tm={duration:0,position:0,playing:false,rate:1};
    dismissTrack();song=d.song;$('source').classList.toggle('spotify',!!song.spotify);shift=d.shift;dragSeek=false;manual=false;live=false;hold=0;scrollId++;cover(null);document.body.classList.remove('idle');
    $('title').textContent=song.title;$('title').title=song.raw;
    $('artist').textContent=song.artist||song.channel;$('artist').title=song.channel;
    $('appName').textContent=L(song.app);
    $('source').title=L('播放来源 · ')+L(song.app);updateMini();break;
  case 'cover':cover(d);break;
  case 'time':{
   const redraw=tm.canSeek!==d.canSeek,changed=tm.playing!==d.playing;
   tm=d;anchor=performance.now();$('duration').textContent=clock(d.duration);
   $('queuePane').classList.toggle('playing',tm.playing);
   seek.disabled=!d.canSeek||!d.duration;
   for(const [k,allowed] of [['prev',d.canSkipBack],['next',d.canSkipNext],['play',d.canPlay]]){
    for(const n of all('[data-do="'+k+'"]')){n.disabled=!allowed;if(k==='play'&&(changed||n.dataset.icon!==(d.playing?'pause':'play'))){n.dataset.icon=d.playing?'pause':'play';n.innerHTML=icon(n.dataset.icon);}}
   }
   if(redraw&&rows.length)paint();
   if(changed&&live&&!rows.length&&$('empty').querySelector('h2'))$('empty').querySelector('h2').textContent=tm.playing?L('正在听写'):L('等待继续播放');
   tick();break;
  }
  case 'loading':live=false;blank('sound',L('正在匹配歌词'),L('正在查找与当前版本匹配的时间轴。'),'<button class="secondary" data-do="library">'+L('手动选择歌词')+'</button>');break;
  case 'none':live=false;blank('search',L(d.message),L('可以用歌名重新搜索，或导入本地 LRC、TXT 歌词。'),'<button class="primary" data-do="library">'+L('搜索或导入')+'</button>'+(d.listen?'<button class="secondary" data-do="listenAsk">'+L('本机听写')+'</button>':''));break;
  case 'listening':live=true;listenNote=d;
    if(!rows.length)blank('sound',tm.playing?L('正在听写'):L('等待继续播放'),L(d)+L('。仅处理播放器声音，不录制麦克风。'),'<button class="secondary" data-do="stopListen">'+L('停止听写')+'</button><button class="secondary" data-do="library">'+L('选择歌词')+'</button>');break;
  case 'sheet':
    live=d.live;manual=d.manual;
    if(d.item.instrumental){blank('music',L('纯音乐'),L('歌词库将这个版本标记为纯音乐。'),'<button class="secondary" data-do="library">'+L('查找其他版本')+'</button>');sheet=d.item;status();break;}
    sheet=d.item;rows=sheet.lines;translation={};$('empty').hidden=true;list.dataset.mode=prefs.layout;render();
    if(rows.length&&(!prefs.follow||rows[0].time<0))view.scrollTop=list.children[0].offsetTop-30;
    status();break;
  case 'previewReady':if(d===queueData.list?.items[queueData.list.index+1]?.id)$('upNext').title+=L(' · 双语歌词已就绪');break;
  case 'prepared':
    live=false;manual=d.manual;sheet=d.item;rows=sheet.lines;translation=d.patch;err=false;
    credit=sheet.credit||'';readyCount=d.ready;needsAi=d.needAi;
    engineLabel=translateLabel(d.engine)+(d.checking?L(' · 核对中'):'');
    $('empty').hidden=true;list.dataset.mode=prefs.layout;render();
    if(rows.length&&(!prefs.follow||rows[0].time<0))view.scrollTop=list.children[0].offsetTop-30;
    status();break;
  case 'checked':engineLabel=translateLabel(prefs.engine);status();break;
  case 'platformCheck':engineLabel=L('查找平台译文…');status();break;
  case 'clearTranslation':
    credit=d.credit||'';readyCount=d.ready;needsAi=d.needAi;
    translation=d.patch||{};err=false;engineLabel=translateLabel(d.engine);render();status();break;
  case 'patch':
    for(const [i,value] of Object.entries(d.patch)){translation[i]=value;const n=list.children[i];if(n)fillRow(n,+i);}
    engineLabel=translateLabel(d.engine,d.done,d.total);
    status();updateMini();if(!browsing())center(false);break;
  case 'aiError':err=true;engineLabel=credit?sourceName(credit)+L(' · 补译未完成'):L(d);status();break;
  case 'shift':shift=d;status();tick();break;
  case 'results':results(d);break;
  case 'picked':dismiss();toast(L('已为这首歌保存歌词'));break;
  case 'tested':testResult={...d,text:d.ok?d.text.replace(/ 秒$/,L(' 秒')):L(d.text)};showTest();break;
  case 'download':modelPercent=d;if($('progress4B'))$('progress4B').textContent=L('下载中 · ')+d+'%';break;
  case 'modelChanged':if(popup==='prefs'&&(tab==='catalog'||tab==='ai'&&!customEngine))settings(tab);break;
 }
}
window.addEventListener('resize',()=>{if(!browsing())center(false);});
window.addEventListener('error',e=>toast(L('页面异常 · ')+e.message));
window.chrome.webview.addEventListener('message',e=>receive(e.data.type,e.data.data));
