import {readFileSync} from 'node:fs';
import {join} from 'node:path';
import {runInNewContext} from 'node:vm';
import assert from 'node:assert/strict';
import {setTimeout as wait} from 'node:timers/promises';
const dir=process.argv[2];
const manifest=JSON.parse(readFileSync(join(dir,'manifest.json'),'utf8'));
assert.deepEqual(manifest.content_scripts[0].matches,['https://music.youtube.com/*']);
const content=readFileSync(join(dir,'content.js'),'utf8');
let worker;
const chrome={runtime:{id:'localtest',onMessage:{addListener:fn=>worker=fn}}};
const env={crypto,TextEncoder,TextDecoder,atob,fetch,AbortSignal,URL,chrome};
runInNewContext(readFileSync(join(dir,'worker.js'),'utf8'),env);
const {readRows,activateRow}=runInNewContext(content.replace(/\nrunBridge\(\);\s*$/,'\n({readRows,activateRow})'),{URL});
let clicked=-1;
function makeNode(title,author,i){
 const fields={'.song-title':{textContent:title,click(){clicked=i;}},'.byline':{textContent:author+' • Summer',querySelectorAll:()=>[]},'.duration':{textContent:i===0?'4:02':'3:24'},'img':{src:'https://i.ytimg.com/vi/music00000'+i+'/hqdefault.jpg'}};
 return {querySelector:s=>fields[s]||null,getAttribute:()=>null,hasAttribute:k=>k==='selected'&&i===0};
}
const doc={location:{href:'https://music.youtube.com/watch?v=music000000&list=PL0'},querySelectorAll:()=>[makeNode('Viva La Vida','Coldplay',0),makeNode('Autumn','Band',1)]};
const snapshot=readRows(doc);
assert.equal(snapshot.index,0);assert.equal(snapshot.rows[0].item.author,'Coldplay');
const sender={id:'localtest',frameId:0,tab:{id:123},url:doc.location.href};
assert.equal(worker({type:'queue',data:{}},{...sender,url:'https://unrelated.example/'},()=>assert.fail()),undefined);
const ping=(data)=>new Promise(resolve=>worker({type:'queue',data},sender,resolve));
const data={tab:crypto.randomUUID(),browser:'Chrome',playing:true,rev:1};
const first=await ping({...data,player:{queue:{items:snapshot.rows.map(r=>r.item),selectedItemIndex:0}},playlistId:snapshot.playlistId});
assert.ok(first&&!first.refresh);
let reply;
for(let i=0;i<30;i++){
 await wait(100);
 reply=await ping(data);
 if(reply?.choice)break;
}
assert.equal(reply?.choice?.order,1);
activateRow(snapshot,{...reply.choice,title:'different'});assert.equal(clicked,-1);
activateRow(snapshot,reply.choice);
assert.equal(clicked,1);
assert.ok(!(await ping(data)).choice);
console.log('OK');
