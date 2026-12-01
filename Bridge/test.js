'use strict';
const assert=require('node:assert/strict');
const {Readable}=require('node:stream');
const {createHash}=require('node:crypto');
process.env.STREAMERBOT_PASSWORD='test-only';
const {server,parseStreamerEvent,backlog}=require('./server.js');
function chat(id,text,channel='UC-1',name='Arun'){
 return {event:{source:'YouTube',type:'Message'},data:{eventId:id,user:{name,id:channel},message:{message:text}}};
}
let a=parseStreamerEvent(chat('m1','hello'));assert.equal(a.kind,'comment');assert.equal(a.name,'Arun');assert.equal(a.userId,'UC-1');
assert.equal(parseStreamerEvent(chat('m1','hello')),null,'duplicate ignored');
assert.equal(parseStreamerEvent(chat('m2','fight')),null,'rapid spam blocked');
let b=parseStreamerEvent(chat('m3','fight','UC-2','Priya'));assert.equal(b.message,'fight');
let c=parseStreamerEvent({event:{source:'YouTube',type:'NewSubscriber'},data:{eventId:'s1',user:{id:'UC-3',name:'Kavin'}}});
assert.equal(c.kind,'subscriber');assert.equal(parseStreamerEvent({event:{source:'YouTube',type:'NewSubscriber'},data:{eventId:'s1',user:{id:'UC-3',name:'Kavin'}}}),null);
assert.equal(backlog.length,3);

class StreamerFixture extends EventTarget {
 static instance;
 constructor() {
  super();
  StreamerFixture.instance=this;
  this.requests=[];
 }
 send(text) { this.requests.push(JSON.parse(text)); }
 packet(value) { this.dispatchEvent(new MessageEvent('message',{data:JSON.stringify(value)})); }
}

function request(method,url,body) {
 const req=Readable.from(body ? [JSON.stringify(body)] : []);
 Object.assign(req,{method,url,headers:{host:'127.0.0.1:8778','content-type':'application/json'}});
 return new Promise(resolve=>{
  let status;
  server.emit('request',req,{
   writeHead(code) { status=code; },
   end(text) {
    const body=String(text??'');
    resolve({status,data:body.startsWith('{')?JSON.parse(body):body});
   }
  });
 });
}

async function checkDelivery() {
 global.WebSocket=StreamerFixture;
 assert.equal((await request('POST','/reconnect',{})).status,202);
 const ws=StreamerFixture.instance;
 ws.dispatchEvent(new Event('open'));
 ws.packet({request:'Hello',authentication:{salt:'salt',challenge:'challenge'}});
 const digest=value=>createHash('sha256').update(value).digest('base64');
 assert.deepEqual(ws.requests[0],{request:'Authenticate',id:'fishsea-auth',
  authentication:digest(digest('test-onlysalt')+'challenge')});
 ws.packet({id:'fishsea-auth',status:'ok'});
 assert.deepEqual(ws.requests[1].events,{YouTube:['Message','NewSubscriber']});
 ws.packet({id:'fishsea-subscribe',status:'ok'});
 ws.packet({event:{source:'YouTube',type:'Message'},data:{
  eventId:'m4',broadcast:{title:'Test broadcast'},user:{name:'Maya',id:'UC-4'},message:'hello from live'
 }});
 const status=(await request('GET','/status')).data;
 assert.equal(status.stream.lastViewer,'Maya');
 assert.equal(status.stream.broadcast,'Test broadcast');
 assert.equal(status.stream.subscribed,true);
 assert.equal(status.game,null);

 const game='1'.repeat(32);
 const startup=(await request('GET','/events?game='+game)).data;
 assert.equal(startup.events.at(-1).message,'hello from live','startup delivers queued chat');
 const position='&session='+startup.sessionId+'&after='+startup.lastSeq;
 assert.deepEqual((await request('GET','/events?game='+game+position)).data.events,[]);
 const online={gameId:game,bridgeSessionId:startup.sessionId,viewers:[{id:'UC-4',name:'Maya'}]};
 assert.equal((await request('POST','/game',online)).status,200);
 const accepted=await request('POST','/command',{gameId:game,command:'feed',userId:'UC-4'});
 assert.equal(accepted.status,202);
 assert.equal(accepted.data.sessionId,startup.sessionId);
 const next=(await request('GET','/events?game='+game+position)).data.events[0];
 assert.equal(next.command,'feed');
 assert.equal((await request('POST','/command',{gameId:game,command:'levelUp',userId:'UC-4'})).status,202);
 assert.equal(backlog.at(-1).command,'levelUp');
 assert.equal(next.targetGame,game);
 assert.equal((await request('GET','/events?game='+'2'.repeat(32))).data.events.length,0,
  'restart skips acknowledged chat and commands for the previous game');
 for (const [command,value] of [['fishSize',140],['cameraZoom',125],['resetView',undefined],['kingfisherAttack',undefined],['labelSize',175]]) {
  const result=await request('POST','/command',{gameId:game,command,value});
  assert.equal(result.status,202);
  assert.equal(backlog.at(-1).command,command);
  assert.equal(backlog.at(-1).value,value);
 }
 assert.equal((await request('POST','/command',{gameId:game,command:'fishSize',value:181})).status,400);
 assert.equal((await request('POST','/command',{gameId:game,command:'cameraZoom',value:59})).status,400);
 const page=await request('GET','/host');
 assert.equal(page.status,200);
 assert.match(String(page.data),/Reconnect chat/);
 assert.match(String(page.data),/Camera zoom/);
 assert.match(String(page.data),/Viewer name and level size/);
 assert.match(String(page.data),/Launch kingfisher attack/);
}

checkDelivery().then(()=>console.log('PASS: YouTube format, authentication, queued delivery, host panel and game-scoped actions.'),
 error=>{ console.error(error);process.exitCode=1; });
