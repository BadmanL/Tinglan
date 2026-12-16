let tab='settings',customEngine=false;
function modal(type,title,compact,body){
 send('busy');if(type!=='sync')clearTimeout(clockTimer);if(popup==='library')endSearch();
 popup=type;$('veil').hidden=false;$('dialog').classList.toggle('compact',compact);$('modalTitle').textContent=title;
 $('dialogBody').innerHTML=body;
}
function dismiss(){if(popup==='library')endSearch();popup='';$('veil').hidden=true;$('dialogBody').replaceChildren();customEngine=false;tick();rest();}
function rest(){if(!popup&&!queueOpen&&!hold)send('rest',{anchor:clipOffset,key:song?.key});}
function dismissTrack(){if(popup&&popup!=='prefs')dismiss();}
function row(label,content,note=''){return '<div class="row"><div><b>'+label+'</b>'+(note?'<small>'+esc(note)+'</small>':'')+'</div>'+content+'</div>';}
function toggle(k,title,note){return row(title,'<input type="checkbox" aria-label="'+title+'" data-field="'+k+'" '+(prefs[k]?'checked':'')+'>',note);}
function options(items,value){return items.map(item=>{const [key,label]=Array.isArray(item)?item:[item,item];return '<option value="'+esc(key)+'" '+(key===value?'selected':'')+'>'+esc(label)+'</option>';}).join('');}
function select(k,title,items,note=''){return row(title,'<select aria-label="'+title+'" data-field="'+k+'">'+options(items,prefs[k])+'</select>',note);}
function slider(k,title,min,max,step,unit='',note=''){return row(title,'<div class="actions"><input type="range" aria-label="'+title+'" data-field="'+k+'" data-unit="'+unit+'" min="'+min+'" max="'+max+'" step="'+step+'" value="'+prefs[k]+'" style="--pc:'+100*(prefs[k]-min)/(max-min)+'%"><output>'+prefs[k]+unit+'</output></div>',note);}
const act=(doWhat,label,primary=false)=>'<button data-do="'+doWhat+'" class="'+(primary?'primary':'secondary')+'">'+label+'</button>';
const note=t=>'<div class="note">'+esc(t)+'</div>';
function settings(which='settings'){
 tab=which;
 let content='';
 if(tab==='settings'){
  const src=[['auto',L('自动选择')],['desktop','YouTube Music Desktop'],['spotify',L('Spotify 桌面版')],['spotify-web',L('Spotify 网页版（浏览器）')],['browser',L('只用浏览器')],['tinglan.web',L('只用内置网页')]];
  for(const s of sources)if(!src.some(x=>x[0]===s.id))src.push([s.id,L(s.name)+(s.playing?L(' · 播放中'):L(' · 已暂停'))]);
  if(!src.some(x=>x[0]===prefs.source))src.push([prefs.source,L('上次指定的应用')]);
  content=select('uiLanguage',L('界面语言'),[['system',L('跟随系统')],['zh','中文'],['en','English']],L('只切换界面文字，歌词翻译仍为中文。'))+
    select('source',L('播放来源'),src,L('自动优先正在播放的会话，同状态下优先桌面版。'))+
    row(L('当前连接'),act('refresh',L('重新检测')),song?L(song.app)+' · '+(tm.playing?L('正在播放'):L('已暂停')):L('等待系统媒体会话'))+
    row(L('YouTube Music 网页版'),act('insideWeb',L('打开播放页')),L('通过听澜播放网页音乐，无需安装扩展。可最小化网页窗口，继续在这里看词和切歌。'))+
    row('Spotify',act('spotify',L('打开网页版')),L('桌面版可自动识别。网页版跟随浏览器的媒体会话，请暂停其他标签页的音频。'))+
    toggle('pin',L('窗口置顶'),L('迷你歌词始终置顶'))+toggle('miniPreview',L('迷你歌词预览下一句'),L('圆环提示下一句的进入时间，空间充足时显示双语。'))+
    select('miniPreviewLayout',L('下一句内容'),[['follow',L('跟随歌词显示')],['original',L('只看原文')],['zh',L('优先显示译文')]])+slider('miniOpacity',L('迷你窗口不透明度'),45,100,1,'%')+
    toggle('tray',L('关闭时收进托盘'),L('双击托盘图标可恢复窗口'))+toggle('startup',L('登录 Windows 时启动'))+
    note(L('浏览器只向 Windows 报告媒体会话，其他网站的媒体也可能被选中。多播放器同时打开时，可以手动指定来源。'));
 }
 if(tab==='text'){
  const colors=['#ff8178','#ffc575','#c6eb9b','#85e4d7','#92c5ff','#c6acff','#ffaacc'];
  content=select('theme',L('主题'),[['album',L('封面氛围')],['dark',L('深色')],['light',L('浅色')]])+
   row(L('强调色'),'<div class="pal">'+colors.map(c=>'<button data-color="'+c+'" title="'+c+'" class="'+(prefs.accent===c?'on':'')+'" style="--c:'+c+'"></button>').join('')+'</div>')+
   select('layout',L('歌词显示'),[['both',L('原文 + 中文')],['original',L('仅原文')],['zh',L('仅中文')]])+
   select('align',L('对齐方式'),[['left',L('靠左')],['center',L('居中')],['right',L('靠右')]])+
   slider('font',L('原文字号'),18,48,1,' px')+slider('subFont',L('译文字号'),12,32,1,' px')+slider('gap',L('段间距'),10,52,2,' px')+
   toggle('motion',L('平滑滚动'))+toggle('follow',L('跟随播放进度'))+slider('returnAfter',L('浏览后自动返回'),2,20,1,L(' 秒'))+
   slider('offset',L('全局时间偏移'),-5000,5000,100,' ms',L('正值提前显示，负值延后。'));
 }
 if(tab==='ai'){
  const eng=customEngine?'remote':prefs.engine;
  content=select('translationOrder',L('翻译优先级'),[['netease',L('网易云 → QQ 音乐 → AI')],['qq',L('QQ 音乐 → 网易云 → AI')],['ai',L('仅 AI')] ],prefs.lookup?L('按顺序查找中文译文。选择「仅 AI」可跳过平台检索。'):L('已关闭自动检索，平台译文暂不可用。'))+
  toggle('skipAiWithPlatform',L('有平台译文时不补译'),L('只要匹配到一行平台译文，整首歌就保留未译处。完全没有译文时仍可用 AI。'))+
  select('script',L('目标语言'),[['简体中文',L('简体中文')],['繁體中文',L('繁體中文')]])+
  row(L('AI 补译引擎'),'<select id="engineList" aria-label="'+L('AI 补译引擎')+'">'+options([['local',L('本地 AI · Qwen3')],['remote',L('兼容 OpenAI 的接口')],['off',L('关闭 AI 补译')]],eng)+'</select>')+
  (eng==='local'?note(installed?L('轻量版 Qwen3 0.6B 在本机运行，无需密钥。长句可能有误，优先翻译当前行，空闲约 15 秒后释放模型。'):L('缺少模型，请确认程序旁保留了音源引擎目录。'))+
    (pro?toggle('quality',L('使用原版 Qwen3 4B'),L('关闭后使用轻量版。两种模型都在本机运行。')):
      installing&&speechDownload?'':installing?row(L('原版 Qwen3 4B'),'<div class="actions"><span id="progress4B">'+L('下载中 · ')+modelPercent+'%</span>'+act('cancelModel',L('取消'))+'</div>'):
      row(L('可选 · 原版 Qwen3 4B'),act('installModel',L('下载 4B · 2.50 GB')),L('从 Hugging Face 下载并校验，安装后可切换。')))+
    toggle('cpu',L('只用 CPU'),L('默认使用显卡，启动失败时改用 CPU。')):'');
  if(eng==='remote'){
    content+=note(L('保存并启用后，歌词文本会发送到你填写的地址，可能按服务商规则收费。本机听写内容只在本机翻译。'))+
    '<label class="field"><b>'+L('接口地址')+'</b><input type="text" id="url" value="'+esc(prefs.endpoint)+'"></label>'+
    '<label class="field"><b>'+L('模型名称')+'</b><input type="text" id="model" value="'+esc(prefs.model)+'"></label>'+
    '<label class="field"><b>'+L('API 密钥')+'</b><input type="password" id="apiKey" autocomplete="off" placeholder="'+(hasKey?L('已在 Windows 加密保存，不改可留空'):L('本机服务可留空'))+'"></label><div class="actions">'+act('useRemote',L('保存并启用'),true)+(hasKey?act('dropKey',L('移除密钥')):'')+'</div>';
  }
  if(eng!=='off'){
    content+=select('style',L('AI 译文风格'),[['自然',L('自然')],['直译',L('直译')],['诗意',L('诗意')]])+
     toggle('smartSkip',L('跳过已有的中文'),L('繁体中文歌自动显示简体单语。此选项控制其他歌曲中的中文行。'))+
     '<div class="actions" style="margin-top:14px">'+act('test',L('测试 AI'),true)+act('retranslate',L('重新补译本曲'))+'</div><div class="note" id="testResult"></div>';
  }
 }
 if(tab==='catalog'){
  content=toggle('lookup',L('自动检索歌词与译文'),L('按设置向 LRCLIB、网易云音乐、QQ 音乐提交歌名与歌手，按时长核对版本。'))+
   toggle('second',L('原文备用源'),L('原文未找到时再查网易云音乐。平台译文的优先级在翻译设置中单独选择。'))+
   toggle('albumArt',L('匹配高清专辑封面'),L('自动检索和备用源都开启时，会尝试用歌名和歌手查找网易云专辑封面。'))+
   toggle('estimate',L('为纯文本估算时间'),L('按曲长分配时间，并标注为估算。'))+
   toggle('listen',L('桌面版缺词时自动听写'),L('Whisper 仅听取播放器进程声音，不使用麦克风，不保存录音。演唱和伴奏可能导致误识别。'))+
   toggle('browserListen',L('浏览器缺词时自动听写'),L('会听到该浏览器其他标签页播放的声音。默认关闭，可在搜索面板手动启动。'))+
   (speechPro?toggle('speechQuality',L('使用 Whisper Small'),L('适合复杂伴奏，识别更慢。关闭后恢复随附模型。')):
    installing&&!speechDownload?'':installing?row('Whisper Small','<div class="actions"><span id="progress4B">'+L('下载中 · ')+modelPercent+'%</span>'+act('cancelModel',L('取消'))+'</div>'):
    row(L('可选 · 原版听写模型'),act('installSpeech',L('下载 · 190 MB')),L('Whisper Small 仅在点击后从 Hugging Face 下载并校验。')))+
   select('speechLanguage',L('听写语言'),[['auto',L('自动识别')],['en',L('英语')],['zh','中文'],['ja',L('日语')],['ko',L('韩语')],['it',L('意大利语')],['fr',L('法语')],['es',L('西班牙语')],['de',L('德语')],['pt',L('葡萄牙语')],['ru',L('俄语')]])+
   toggle('keepCache',L('本地缓存歌词与译文'),L('自动匹配 45 天内复用，平台译文 30 天。手动选择与导入单独保存。'))+
   row(L('缓存管理'),act('clear',L('清除缓存')),L('保留手动歌词和时间校准。'));
 }
 if(tab==='queue'){
  content=row(L('当前队列'),act('showList',L('查看列表')),queueData.connected?(L(queueData.browser)||L('桌面版'))+L(' 已连接 · ')+queueData.list.items.length+L(' 首'):L('暂无完整队列'))+
    row(L('账号歌单'),accountInfo.paired?act('askForget',L('移除配对')):act('showUserLists',L('查看歌单')),accountInfo.paired?L('已连接 YTMDesktop，现在可按队列位置切歌。'):L('可选配对，用于读取账号歌单和按序号切歌。'))+
    toggle('queuePreview',L('显示下一首'),L('在播放进度下方预览队列中的下一首歌。'))+
    toggle('prepareNext',L('预载下一首双语歌词'),L('播放时提前检索下一首的歌名和歌手，可用本地 AI 补译。需开启自动检索和缓存，不会调用付费接口。'))+
    toggle('queueArt',L('显示列表封面'),L('展开列表时从 YouTube 的图片服务加载缩略图。'))+
    toggle('webQueue',L('网页版队列助手'),L('可选的 Chrome / Edge 扩展。开启后生成文件并监听本机回环地址，用于接收网页队列和发送选曲请求。'))+
    row(L('网页版接入'),act('webHelp',L('使用说明')),prefs.webQueue?L('已开启本机连接，还需在浏览器中加载助手。'):L('桌面版无需安装此助手。'))+
    toggle('history',L('记录最近播放'),L('仅在本机保存听澜打开时播放的最近 80 首，关闭时暂停记录并隐藏历史。'))+
    row(L('本地记录'),act('askClearRecent',L('清空最近播放')),L('不会移除喜欢的歌曲。'))+
    note(L('桌面版队列来自 YTMDesktop 的 Companion Server。仅有系统媒体会话时，仍可使用最近播放和本地喜欢。爱心只更改本机收藏。'));
 }
 if(tab==='keys'){
  content=[[L('播放 / 暂停'),'Space'],[L('上一首 / 下一首'),'←','→'],[L('播放列表 / 歌词'),'Q'],[L('提前 / 延后 0.1 秒'),']','['],[L('切换双语、原文和中文'),'B'],[L('迷你歌词'),'M'],[L('窗口置顶'),'T'],[L('搜索歌词或当前列表'),'Ctrl','F'],[L('设置'),'Ctrl',','],[L('返回当前行 / 关闭面板'),'Esc']].map(([title,...keys])=>row(title,'<div class="kbd">'+keys.map(k=>'<kbd>'+k+'</kbd>').join('')+'</div>')).join('')+note(L('窗口处于前台时生效。播放控制和点击歌词跳转需要播放器允许。'));
 }
 const links=[['settings','settings',L('通用')],['text','text',L('歌词显示')],['ai','ai',L('翻译与 AI')],['queue','queue',L('播放列表')],['catalog','lines',L('来源与缓存')],['keys','keyboard',L('快捷键')]];
 modal('prefs',L('设置'),false,'<nav>'+links.map(([k,g,title])=>'<button class="'+(tab===k?'on':'')+'" data-tab="'+k+'">'+icon(g)+title+'</button>').join('')+'<div class="grow"></div><small>'+L('听澜　1.5')+'</small></nav><section class="content">'+content+'</section>');
 if(tab==='ai')showTest();
}
function showTest(){
 if(!$('testResult'))return;
 $('testResult').textContent=testResult?.text||'';
 $('testResult').style.color=testResult?.ok?'var(--soft)':'var(--dot)';
 const b=document.querySelector('[data-do="test"]');
 if(b)b.disabled=!!testResult?.busy;
 if(testResult)$('testResult').scrollIntoView({block:'nearest'});
}
let queryId=0,peekIndex=-1,searchDirty=false;
function endSearch(){
 ++queryId;peekIndex=-1;searchDirty=false;
 send('closeSearch');
}
function library(){
 if(!song)return;
 modal('library',L('选择歌词'),true,'<div class="content library"><div class="finder"><input id="query" type="search" maxlength="160" placeholder="'+L('歌名或歌手')+'" aria-label="'+L('歌名或歌手')+'"><select id="provider" aria-label="'+L('歌词来源')+'">'+
 options([['all',L('全部来源')],['net',L('网易云音乐')],['qq',L('QQ 音乐')],['lrc','LRCLIB']],'all')+'</select>'+act('search',L('搜索'),true)+'</div>'+
 '<div class="keywords"><button data-do="currentSong">'+L('当前歌曲')+'</button><button data-do="titleOnly">'+L('只搜歌名')+'</button><small id="resultCount" role="status"></small></div>'+
 '<div id="results"></div><div id="peek" hidden></div><div class="hint">'+esc(sheet?.info?L('当前匹配 · ')+sheet.info:L('选择一个版本后，会为这首歌记住选择。'))+'</div>'+
 '<div class="actions">'+act('file',L('导入 LRC / TXT'))+act('edit',L('粘贴歌词'))+act('reload',manual?L('恢复自动匹配'):L('重新匹配'))+
 (live?act('stopListen',L('停止听写')):act('listenAsk',L('本机听写')))+'</div></div>');
 $('query').value=(song.title+' '+song.artist).trim().slice(0,160);
 $('query').focus();$('query').select();
 if(prefs.lookup)startSearch();
}
function clearResults(){
 $('results').replaceChildren();$('peek').hidden=true;$('peek').replaceChildren();
 $('resultCount').textContent='';peekIndex=-1;
}
function startSearch(){
 const q=$('query').value.trim();
 clearResults();searchDirty=false;
 if(!q){endSearch();$('query').focus();return;}
 $('resultCount').textContent=L('搜索中…');
 send('search',{id:++queryId,q,source:$('provider').value});
}
function results({id,items,remaining,failed}){
 if(!$('results')||id!==queryId)return;
 const box=$('results'),selected=document.activeElement?.dataset.peek;
 $('resultCount').textContent=[items.length?L('搜索结果 · ')+items.length:'',remaining?L('搜索中…'):failed&&items.length?L('部分来源暂不可用'):''].filter(Boolean).join('　');
 const oldTop=box.scrollTop;
 box.innerHTML=items.map(r=>{
   const info=[r.artist,r.album].filter(Boolean).join(' · ');
   const timing=r.instrumental?L('纯音乐'):r.from==='LRCLIB'?(r.timed?L('逐行'):L('纯文本')):'';
   const diff=r.delta!=null&&Math.abs(r.delta)>3?(r.delta>0?'+':'')+r.delta+' s':'';
   return '<button class="result'+(r.index===peekIndex?' chosen':'')+'" data-peek="'+r.index+'" title="'+esc(info)+'"><div><b>'+esc(r.name)+'</b><small>'+esc(info)+'</small></div><span class="origin">'+esc(L(r.from))+'<em>'+esc(r.matched?L('版本相符'):timing)+'</em></span><time>'+(r.duration?clock(r.duration):'—')+'<small>'+diff+'</small></time></button>';
 }).join('')||(!remaining?note(failed?L('检索失败，请切换来源或稍后重试'):L('未找到结果，试试只输入歌名或切换来源。')):'');
 box.scrollTop=oldTop;
 if(selected!=null)box.querySelector('[data-peek="'+selected+'"]')?.focus({preventScroll:true});
}
function previewResult(index){
 peekIndex=index;
 const b=$('peek');b.hidden=false;b.textContent=L('读取歌词…');
 all('[data-peek]').forEach(n=>n.classList.toggle('chosen',+n.dataset.peek===index));
 send('peek',{id:queryId,index});
}
function showResult(d){
 const b=$('peek');
 if(!b||queryId!==d.id||peekIndex!==d.index)return;
 if(d.error){b.textContent=L(d.error);return;}
 const title=d.instrumental?L('纯音乐'):[d.estimated?L('纯文本'):L('逐行同步'),d.total+L(' 行'),d.singleChinese?L('简体中文 · 单语'):d.zh?L('中文译文 ')+d.zh+' / '+d.total:L('未附中文译文')].join(' · ');
 b.innerHTML='<div class="peekHead"><b>'+esc(title)+'</b>'+act('useResult',L('使用此版本'),true)+'</div>'+
 d.rows.map(row=>'<p><time>'+(row.time>=0&&!d.estimated?clock(row.time):'♪')+'</time><span>'+esc(row.text)+(row.zh?'<em>'+esc(row.zh)+'</em>':'')+'</span></p>').join('');
 b.scrollIntoView({block:'nearest'});
}
function sync(){
 modal('sync',L('单曲时间校准'),true,'<section class="content"><div class="hint">'+esc(song.title)+L(' · 正值提前显示，负值延后显示。仅对这首歌生效。')+'</div><div class="timeAdjust"><button data-shift="-1000">−1</button><button data-shift="-100">−0.1</button><strong id="songOffset">'+signed(shift)+'</strong><button data-shift="100">+0.1</button><button data-shift="1000">+1</button></div><div class="row"><small>'+L('全局偏移 ')+signed(prefs.offset)+'</small>'+act('zero',L('单曲归零'))+'</div></section>');
}
function execute(action){
 if(action==='ai'&&err){send('retry');return;}
 if(['settings','ai','text'].includes(action)){settings(action);return;}
 switch(action){
 case 'insideWeb':dismiss();send('insideWeb');break;
 case 'installSpeech':case 'installModel':speechDownload=action==='installSpeech';installing=true;modelPercent=0;settings(speechDownload?'catalog':'ai');send(action);break;
 case 'cancelModel':send(action);break;
 case 'toggleQueue':toggleQueue();break;
 case 'showList':dismiss();queueTab='queue';toggleQueue(true);break;
 case 'showCurrentQueue':queueTab='queue';toggleQueue(true);break;
 case 'webHelp':
   modal('webHelp',L('连接 Chrome / Edge 网页队列'),true,'<div class="content">'+
    note(L('1. 开启「网页版队列助手」，点击下方按钮打开扩展文件夹。'))+
    note(L('2. 在 Chrome 或 Edge 的扩展管理页，使用开发者模式下的「加载已解压的扩展程序」，选择整个「网页队列助手」文件夹。'))+
    note(L('3. 刷新 music.youtube.com，打开播放页和待播列表。助手只同步网页已加载的歌曲和封面信息，网页改版可能影响可用性。'))+
    note(L('关闭助手会停止本机连接。若要移除扩展，请在浏览器的扩展管理页删除。助手文件夹包含仅供此设备使用的连接密钥，请勿分享。'))+
    '<div class="actions">'+(prefs.webQueue?act('helperFolder',L('打开助手文件夹'),true):'')+act('listPrefs',L('返回设置'))+'</div></div>');break;
 case 'showUserLists':dismiss();queueTab='cloud';toggleQueue(true);break;
 case 'askForget':
   modal('forget',L('移除配对？'),true,'<div class="content">'+note(L('删除保存在本机的配对信息。要彻底撤销权限，请同时在 YTMDesktop 的 Companion Server 设置中移除 Tinglan。'))+'<div class="actions">'+act('forget',L('移除配对'),true)+act('listPrefs',L('取消'))+'</div></div>');break;
 case 'forget':dismiss();send('forget');break;
 case 'listPrefs':settings('queue');break;
 case 'askClearRecent':
   modal('clearRecent',L('清空最近播放？'),true,'<div class="content">'+note(L('删除本机的播放记录，不影响本地喜欢和 YouTube Music 的历史。'))+'<div class="actions">'+act('clearRecent',L('确认清空'),true)+act('listPrefs',L('取消'))+'</div></div>');break;
 case 'clearRecent':send('clearRecent');settings('queue');break;
 case 'love':if(activeItem())send('heart',{tab:'queue',index:queueData.list.index,id:activeItem().id});break;
 case 'findTrack':if($('qSearch').hidden)findTrack();else closeFind();break;
 case 'hideFind':closeFind();break;
 case 'locate':showTab('queue');break;
 case 'follow':follow();break;
 case 'library':library();break;
 case 'sync':if(song)sync();break;
 case 'pin':save({pin:!prefs.pin});break;
 case 'dismiss':dismiss();break;
 case 'zero':send('offset',{ms:0});break;
 case 'browser':send('open',{browser:true});break;
 case 'refresh':send('refresh');dismiss();toast(L('正在重新检测播放器'));break;
 case 'currentSong':case 'titleOnly':
    $('query').value=(action==='titleOnly'?song.title:(song.title+' '+song.artist).trim()).slice(0,160);
    startSearch();break;
 case 'search':startSearch();break;
 case 'useResult':if(peekIndex>=0)send('pick',{id:queryId,index:peekIndex});break;
 case 'edit':
   modal('edit',L('粘贴歌词'),true,'<div class="content"><div class="hint">'+L('每句一行，可包含 [00:01.00] 时间标签。保存后将用于当前歌曲。')+'</div><textarea id="editor" maxlength="120000" placeholder="'+L('在此粘贴歌词')+'"></textarea><div class="actions">'+act('paste',L('保存并使用'),true)+act('library',L('返回'))+'</div></div>');
   $('editor').focus();break;
 case 'paste':if($('editor').value.trim())send('paste',{text:$('editor').value});break;
 case 'listenAsk':
   modal('listen',L('本机听写'),true,'<div class="content">'+note(L('仅在本机处理 ')+(L(song?.app)||L('播放器'))+L(' 进程的声音。浏览器中其他标签页的声音也可能被听到。请暂停其他音频，识别会比音乐晚约 6–10 秒。不会保存录音或将听写内容发送到网络。'))+'<div class="actions">'+act('listen',L('开始听写'),true)+act('dismiss',L('取消'))+'</div></div>');break;
 case 'reload':
   if(manual){modal('replace',L('恢复自动匹配'),true,'<div class="content">'+note(L('将移除为本曲保存的手动选择或导入内容，再重新检索歌词。原始文件不受影响。'))+'<div class="actions">'+act('replace',L('恢复自动匹配'),true)+act('dismiss',L('取消'))+'</div></div>');break;}
   dismiss();send('reload');break;
 case 'replace':dismiss();send('reload');break;
 case 'listen':case 'stopListen':dismiss();send(action);break;
 case 'test':
   if(customEngine){toast(L('请先保存并启用接口'));return;}
   testResult={busy:true,text:L('正在翻译测试句…')};showTest();send('test');break;
 case 'useRemote':{
    const endpoint=$('url').value.trim(),model=$('model').value.trim(),key=$('apiKey').value.trim();
    if(!model||!endpoint){toast(L('请填写接口地址和模型名称'));return;}
    save({engine:'remote',endpoint,model},key||undefined);customEngine=false;$('apiKey').value='';testResult=null;showTest();break;
 }
 case 'dropKey':save({engine:'local'},'');customEngine=false;settings('ai');toast(L('已移除密钥并切换到本地翻译'));break;
 case 'retranslate':if(!song){toast(L('请先播放一首歌'));return;}dismiss();send('retranslate');break;
 default:send(action);
 }
}
