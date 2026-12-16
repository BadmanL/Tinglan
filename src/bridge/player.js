(() => {
 if(window!==window.top||location.origin!=='https://music.youtube.com'||!window.chrome?.webview)return;
 /*queue-reader*/
 const root=()=>document.querySelector('ytmusic-player-bar');
 const media=()=>document.querySelector('video.html5-main-video')||document.querySelector('video');
 const compact=s=>(s||'').trim();
 const send=value=>chrome.webview.postMessage(value);
 let latest='',previous='',lastQueue=0,lastSent=0,queueData=null,wasAd=false;
 function poll(force=false){
   const el=root(),v=media();if(!el||!v)return;
   const now=Date.now();
   const title=compact(el.querySelector('.title')?.textContent)||navigator.mediaSession?.metadata?.title||'';
   const artist=compact(el.querySelector('.byline a')?.textContent)||compact(el.querySelector('.byline')?.textContent).split(' • ')[0]||navigator.mediaSession?.metadata?.artist||'';
   if(!title||!Number.isFinite(v.duration)||v.duration<1)return;
   const ad=!!document.querySelector('.ad-showing, .ad-interrupting');
   const changed=title!==latest||wasAd!==ad;
   wasAd=ad;
   if(changed||force||now-lastQueue>1800){
     lastQueue=now;
     const data=readRows(document);
     const queue={items:data.rows.map(i=>i.item),selectedItemIndex:data.index};
     const signature=JSON.stringify(queue)+data.playlistId;
     if(signature!==previous||changed||force){
       previous=signature;
       queueData={player:{queue},playlistId:data.playlistId};
     }
   }
   if(!force&&!changed&&!queueData&&now-lastSent<(v.paused?1200:175))return;
   const img=document.querySelector('ytmusic-player #song-image img, #song-image img')?.src||
     [...(navigator.mediaSession?.metadata?.artwork||[])].sort((a,b)=>parseInt(b.sizes)-parseInt(a.sizes))[0]?.src||
     el.querySelector('img.image, img#img, img')?.src||'';
   send({type:'state',title,artist,duration:v.duration,position:v.currentTime,rate:v.playbackRate,
    playing:!v.paused&&!v.ended,art:img,ad,queueData});
   queueData=null;lastSent=now;latest=title;
 }
 chrome.webview.addEventListener('message',async event=>{
   const d=event.data;
   const bar=root(),v=media();
   if(!bar||!v||!d)return;
   try{
    if(d.cmd==='choose'){
       const data=readRows(document);
       const row=data.rows[d.order];
       if(!row||row.item.title!==d.title||row.item.author!==d.author)throw Error('queue');
       activateRow(data,d);
    }else if(d.cmd==='seek')v.currentTime=Math.max(0,Math.min(v.duration,d.seconds));
    else if(d.cmd==='play')v.paused?await v.play():v.pause();
    else if(d.cmd==='next'||d.cmd==='prev'){
       const control=bar.querySelector(d.cmd==='next'?'.next-button':'.previous-button');
       if(!control||control.disabled)throw Error('unsupported');
       control.click();
    }
    setTimeout(()=>poll(true),280);
   }catch{send({type:'error'});}
 });
 for(const evt of ['playing','pause','seeked','durationchange','ratechange','ended','loadedmetadata'])
   document.addEventListener(evt,()=>poll(true),true);
 document.addEventListener('timeupdate',()=>poll(),true);
 setInterval(()=>poll(),650);
})();
