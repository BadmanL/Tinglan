let queueTab='queue',queueData={likes:[],recent:[]},queueOpen=false;
const qList=$('qList'),qInput=$('qQuery'),qPanel=$('queuePane');
const sameTrack=(a,b)=>a&&b&&(a.video&&b.video?a.video===b.video:a.key===b.key);
const activeItem=()=>queueData.list?.items[queueData.list.index];
const entries=()=>queueTab==='queue'?queueData.list?.items||[]:queueData[queueTab]||[];
const liked=item=>queueData.likes.some(t=>sameTrack(t,item));
let accountInfo={paired:false},userLists=[];
function accountChanged(data){
 accountInfo=data;
 if(!data.paired)userLists=[];else if(data.entries)userLists=data.entries;
 if(queueOpen&&queueTab==='cloud')drawQueue();
 if(popup==='prefs'&&tab==='queue')settings('queue');
}
function drawUserLists(){
 const {paired,pairing,gettingLists,code,error}=accountInfo;
 const filter=qInput.value.trim().toLowerCase();
 const results=userLists.filter(t=>t.title.toLowerCase().includes(filter));
 $('qSummary').textContent=paired?results.length+L(' 个'):'';
 $('qFind').disabled=!paired;
 $('qFoot').textContent=paired?L('来自 YouTube Music Desktop'):L('当前队列和本地喜欢无需配对');
 if(!paired||!results.length||error){
   const title=pairing?(code?L('核对配对码  ')+code:error?L('等待开启配对授权'):L('正在连接桌面版…')):!paired?L('连接你的 YouTube Music 歌单'):gettingLists?L('正在读取歌单…'):error?L('加载未完成'):filter?L('没有匹配的歌单'):L('暂时没有歌单');
   const note=L(error)||(pairing?L('请在桌面版核对应用 Tinglan 和配对码，再决定是否允许连接。'):!paired?L('在 YTMDesktop 设置的 Integrations 中启用 Companion Server 和 Enable companion authorization。配对可读取账号歌单并控制播放。'):gettingLists?'':filter?L('换个关键词试试。'):L('请确认桌面版已登录。'));
   const button=pairing?act('cancelPair',L('取消配对')):!paired?act('pair',L('配对桌面版'),true):gettingLists||filter?'':act('refreshLists',L('重新获取'));
   qList.innerHTML='<div class="qBlank">'+icon('queue')+'<strong>'+esc(title)+'</strong><span>'+esc(note)+'</span>'+button+'</div>';
   return;
 }
 qList.innerHTML=results.map(t=>'<div class="qRow" role="listitem"><button class="qSong userList" data-playlist="'+esc(t.id)+'" title="'+L('播放 ')+esc(t.title)+'"><span class="thumb">'+icon('queue')+'<i>'+icon('play')+'</i></span><span class="qMeta"><strong>'+esc(t.title)+'</strong></span>'+icon('play')+'</button></div>').join('');
 $('qFoot').innerHTML=L('来自 YouTube Music Desktop')+'<span class="grow"></span><button data-do="refreshLists" title="'+L('刷新歌单，30 秒内复用上次结果')+'">'+icon('retry')+L('刷新')+'</button>';
}
const markHeart=(b,on)=>{
 b.classList.toggle('loved',on);b.setAttribute('aria-pressed',String(on));
 b.title=on?L('从本地喜欢移除'):L('加入本地喜欢');b.setAttribute('aria-label',b.title);
};
function applyQueue(data){
 const changed=activeItem()?.id!==data.list?.items[data.list.index]?.id||queueData.connected!==data.connected||data.list?.index!==queueData.list?.index;
 queueData=data;
 const item=activeItem(),next=data.list?.items[data.list.index+1];
 $('love').disabled=!item;markHeart($('love'),liked(item));
 const title=L('播放列表')+(data.connected?' · '+data.list.items.length+L(' 首'):'')+' (Q)';
 $('queueToggle').title=title;$('queueToggle').setAttribute('aria-label',title);
 const preview=$('upNext');
 preview.hidden=!prefs.queuePreview||!next||!data.connected;
 preview.textContent=next?L('下一首 · ')+next.title:'';
 preview.title=next?preview.textContent+' — '+next.artist+L(' · 查看播放列表'):'';
 if(queueOpen)drawQueue(changed&&queueTab==='queue'&&!qInput.value);
}
function toggleQueue(show=!queueOpen){
 queueOpen=show;
 document.body.classList.toggle('withQueue',show);qPanel.hidden=!show;
 $('queueToggle').classList.toggle('on',show);$('queueToggle').setAttribute('aria-expanded',String(show));$('idleQueue').classList.toggle('on',show);
 if(show){
    send('busy');scrollId++;clearTimeout(clockTimer);
    if(!queueData.list&&queueTab==='queue')queueTab=queueData.likes.length?'likes':'recent';
    showTab(queueTab);
 }else{
    qList.replaceChildren();if(song){tick();follow();}rest();
 }
}
function findTrack(){
 if($('qFind').disabled)return;
 if(!$('qSearch').hidden){qInput.focus();qInput.select();return;}
 $('qSearch').hidden=false;$('qFind').classList.add('on');qInput.focus();
}
function closeFind(redraw=true){
 $('qSearch').hidden=true;$('qFind').classList.remove('on');qInput.value='';
 if(redraw)drawQueue(true);
}
function showTab(name){
 queueTab=name;closeFind(false);drawQueue(true);
 if(name==='cloud'&&accountInfo.paired&&!accountInfo.gettingLists)send('playlists');
}
function queueTime(seconds){
 let minutes=Math.round(seconds/60);
 return (minutes>=60?Math.floor(minutes/60)+L(' 小时 '):'')+(minutes%60?minutes%60+L(' 分钟'):minutes?'':L('不足 1 分钟'));
}
function findRows(items,q){
 const normalize=s=>s.normalize('NFKC').toLowerCase();
 const words=normalize(q).trim().split(/\s+/).filter(Boolean);
 return items.map((item,index)=>({item,index})).filter(({item})=>{
   const title=normalize(item.title+' '+item.artist);
   return words.every(w=>title.includes(w));
 });
}
function drawQueue(locate=false){
 if(!queueOpen)return;
 const items=entries(),isQueue=queueTab==='queue',pos=queueData.list?.index,liveItem=activeItem();
 const query=qInput.value.trim(),visible=findRows(items,query),at=visible.length;
 const previous=qList.scrollTop;
 $('qSummary').textContent=(query?at+' / '+items.length:items.length)+L(' 首');
 $('locate').disabled=!liveItem;
 all('[data-queue]').forEach(n=>{
   const chosen=n.dataset.queue===queueTab;
   n.classList.toggle('selected',chosen);n.setAttribute('aria-pressed',String(chosen));
 });
 $('qFind').disabled=false;
 if(queueTab==='cloud'){drawUserLists();if(locate)qList.scrollTop=0;return;}
 let currentRow=null;
 const part=document.createDocumentFragment();
 if(!at){
    const blank=document.createElement('div');blank.className='qBlank';
    const [symbol,title,note]=query?['search',L('没有找到这首歌'),L('试试更短的歌名或歌手名。')]:
    queueTab==='likes'?['heart',L('还没有喜欢的歌曲'),L('点歌曲旁的爱心，就能在这里找到它。')]:
    queueTab==='recent'?['clock',prefs.history?L('等待第一首歌'):L('最近播放已关闭'),prefs.history?L('听澜打开时播放的歌曲会出现在这里。'):L('可在播放列表设置中开启。')]:
    ['queue',L('还没有正在播放的歌曲'),L('在 YouTube Music 或 Spotify 中播放一首歌。')];
    blank.innerHTML=icon(symbol)+'<strong>'+title+'</strong><span>'+note+'</span>';
    part.append(blank);
 }
 const likedKeys=new Set(queueData.likes.map(x=>x.key)),likedIds=new Set(queueData.likes.map(x=>x.id));
 const simpleKeys=new Set(queueData.likes.filter(x=>!x.video).map(x=>x.key));
 for(const {item:t,index:i} of visible){
   const active=isQueue?pos===i:sameTrack(liveItem,t);
   const row=document.createElement('div');row.className='qRow'+(active?' live':'');
   row.setAttribute('role','listitem');
   if(active){currentRow=row;row.setAttribute('aria-current','true');}
   const play=document.createElement('button');play.className='qSong';
   play.dataset.action='choose';play.dataset.index=i;play.dataset.id=t.id;
   const playable=!!t.video||isQueue&&(!!queueData.browser||accountInfo.paired);
   const tip=active?L('播放 / 暂停'):t.spotify?L('在 Spotify 中搜索'):playable?L('在 YouTube Music 播放'):L('在 YouTube Music 搜索');
   play.title=tip+' · '+(t.raw||t.title)+' — '+t.artist;
   const img=prefs.queueArt&&t.art?'<img loading="lazy" decoding="async" alt="" referrerpolicy="no-referrer" src="'+esc(t.art)+'">':'';
   const position=active?'<b class="bars"><i></i><i></i><i></i><i></i></b>':String(i+1).padStart(2,'0');
   play.innerHTML='<span class="qNo">'+position+'</span><span class="thumb">'+icon('music')+img+'<i>'+icon('play')+'</i></span>'+
     '<span class="qMeta"><strong>'+esc(t.title)+'</strong><small>'+esc(t.artist||L('未知艺人'))+(t.radio&&isQueue?L(' · 推荐'):'')+'</small></span>'+
     '<time>'+(!active&&!playable?icon('search'):t.seconds?clock(t.seconds):'—')+'</time>';
   const heart=document.createElement('button');heart.className='tool heart';heart.innerHTML=icon('heart');
   markHeart(heart,t.video?likedIds.has(t.video)||simpleKeys.has(t.key):likedKeys.has(t.key));
   heart.dataset.action='heart';heart.dataset.index=i;heart.dataset.id=t.id;
   row.append(play,heart);part.append(row);
 }
 qList.replaceChildren(part);
 let footer='';
 if(query)footer=at?L('搜索结果 · ')+at+L(' 首'):'';
 else if(isQueue&&queueData.connected){
    const duration=items.slice(pos+1).reduce((a,t)=>a+t.seconds,0);
    footer=L('正在听第 ')+(pos+1)+(language==='en'?'':L(' 首'))+(pos+1<items.length?L('　·　接下来 ')+(items.length-pos-1)+(language==='en'?'':L(' 首'))+(duration?L('，约 ')+queueTime(duration):''):L('　·　已到队尾'));
 }else if(isQueue&&song)footer=song.spotify?L('Spotify · 当前歌曲、最近播放和本地喜欢'):song.desktop?L('仅显示当前歌曲 · 请在 YTMDesktop 启用 Companion Server'):L('仅显示当前歌曲 · 可在列表设置中启用网页版助手');
 else if(queueTab==='recent')footer=prefs.history?L('仅此设备 · 最近播放的 80 首歌曲'):'';
 else footer=L('保存在本机，不会改动音乐平台的收藏');
 $('qFoot').textContent=footer;
 const h=currentRow?currentRow.offsetHeight+3:1;
 qList.scrollTop=locate?(isQueue&&currentRow?currentRow.offsetTop-h*Math.floor(qList.clientHeight/(h*3)):0):previous;
}
qList.addEventListener('error',e=>{if(e.target.tagName==='IMG')e.target.remove();},true);
qList.addEventListener('click',e=>{
 const playlist=e.target.closest('button[data-playlist]');
 if(playlist){send('playPlaylist',{id:playlist.dataset.playlist});return;}
 const b=e.target.closest('button[data-action]');if(!b)return;
 const {index,id,action}=b.dataset;
 send(action,{tab:queueTab,index:+index,id});
});
qInput.addEventListener('input',()=>{drawQueue();qList.scrollTop=0;});
qInput.addEventListener('keydown',e=>{
 if(e.key==='Enter'&&!e.isComposing){qList.querySelector('.qSong')?.click();e.preventDefault();}
});
