'use strict';
function readRows(doc){
  const rows=[];
  const page=new URL(doc.location.href);
  let index=-1;
  for(const node of doc.querySelectorAll('ytmusic-player-queue-item')){
    const field=s=>(node.querySelector(s)?.textContent||'').trim();
    const title=field('.song-title')||field('.title');
    if(!title)continue;
    const selected=node.hasAttribute('selected')||node.getAttribute('aria-selected')==='true';
    const img=node.querySelector('img')?.src||'';
    const by=node.querySelector('.byline');
    const author=Array.from(by?.querySelectorAll('a')||[]).filter(a=>!a.href?.includes('MPREb_')).map(a=>a.textContent.trim()).filter(Boolean).join(', ')||field('.byline').split(' • ')[0].trim();
    const link=node.querySelector('a[href*="watch?v="]')?.href;
    const id=(link?new URL(link,page).searchParams.get('v'):'')||img.match(/\/vi(?:_webp)?\/([a-zA-Z0-9_-]{11})\//)?.[1]||(selected?page.searchParams.get('v'):'')||'';
    if(selected)index=rows.length;
    rows.push({node,item:{title,author,duration:field('.duration'),videoId:id,thumbnails:img.startsWith('https://')?[{url:img,width:80}]:[]}});
    if(rows.length===1000)break;
  }
  if(index<0){
    const t=doc.querySelector('ytmusic-player-bar .title')?.textContent?.trim();
    const matches=rows.flatMap((r,i)=>r.item.title===t?[i]:[]);
    if(matches.length===1)index=matches[0];
  }
  return {rows,index,playlistId:page.searchParams.get('list')||''};
}
function activateRow(data,choice){
  const target=data.rows[choice?.order];
  if(!target||target.item.title!==choice.title||target.item.author!==choice.author||data.index===choice.order)return;
  const play=target.node.querySelector('#play-button, .play-button, ytmusic-play-button-renderer')||
             target.node.querySelector('.song-title')||target.node;
  play.click();
}
function runBridge(){
  const tab=crypto.randomUUID(),browser=/Edg\//.test(navigator.userAgent)?'Edge':'Chrome';
  let previous='',rev=0;
  async function send(){
    let delay=1700;
    try{
      const data=readRows(document);
      if(data.index<0){previous='';delay=3000;return;}
      const queue={items:data.rows.map(r=>r.item),selectedItemIndex:data.index};
      const identity=JSON.stringify(queue)+data.playlistId;
      const changed=previous!==identity;
      if(changed)rev++;
      const payload={tab,rev,browser,playing:document.querySelector('video')?.paused===false};
      if(changed){payload.player={queue};payload.playlistId=data.playlistId;}
      const answer=await chrome.runtime.sendMessage({type:'queue',data:payload});
      if(!answer){previous='';delay=6000;return;}
      previous=answer.refresh?'':identity;
      if(answer.refresh)delay=100;
      if(answer.choice&&answer.rev===rev){
        const fresh=readRows(document);
        if(fresh.rows[fresh.index]?.item.title===data.rows[data.index].item.title)activateRow(fresh,answer.choice);
      }
    }catch{previous='';delay=6000;}
    finally{if(chrome.runtime?.id)setTimeout(send,delay);}
  }
  send();
}
runBridge();
