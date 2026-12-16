'use strict';
const url='http://127.0.0.1:__PORT__/tinglan/queue/';
const key=crypto.subtle.importKey('raw',Uint8Array.from(atob('__LOCAL_KEY__'),s=>s.charCodeAt(0)),'AES-GCM',false,['encrypt','decrypt']);
async function syncQueue(payload){
  const k=await key,iv=crypto.getRandomValues(new Uint8Array(12));
  const raw=new TextEncoder().encode(JSON.stringify(payload));
  const encrypted=new Uint8Array(await crypto.subtle.encrypt({name:'AES-GCM',iv},k,raw));
  const msg=new Uint8Array(iv.length+encrypted.length);msg.set(iv);msg.set(encrypted,12);
  const response=await fetch(url,{method:'POST',body:msg,credentials:'omit',cache:'no-store',redirect:'error',referrerPolicy:'no-referrer',signal:AbortSignal.timeout(3000)});
  if(!response.ok)throw Error('offline');
  const bytes=new Uint8Array(await response.arrayBuffer());
  const plain=await crypto.subtle.decrypt({name:'AES-GCM',iv:bytes.slice(0,12)},k,bytes.slice(12));
  const data=JSON.parse(new TextDecoder().decode(plain));
  return data.nonce===payload.nonce?data:null;
}
chrome.runtime.onMessage.addListener((message,sender,respond)=>{
  if(sender.id!==chrome.runtime.id||!sender.tab||sender.frameId!==0||!sender.url?.startsWith('https://music.youtube.com/')||message?.type!=='queue')return;
  syncQueue({...message.data,nonce:crypto.randomUUID()}).then(respond,()=>respond(null));
  return true;
});
