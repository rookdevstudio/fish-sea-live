'use strict';
// FISH SEA LIVE V1. No npm dependencies. Node.js 22+ (bundled WebSocket global).
// Streamer.bot -> 127.0.0.1 localhost bridge -> Unity HTTP polling.
const http = require('node:http');
const crypto = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const HOST = '127.0.0.1';
const PORT = Number(process.env.FISH_SEA_PORT || 8778);
const launcherId = process.env.FISH_SEA_LAUNCH_ID || '';
const STREAMER_WS = process.env.STREAMERBOT_WS || 'ws://127.0.0.1:8080/';
const STREAMER_PASSWORD = process.env.STREAMERBOT_PASSWORD || '';
const state = {
 connected:false, subscribed:false, reason:'Waiting for Streamer.bot', chatEvents:0,
 subscriberEvents:0, lastViewer:'', lastChatAt:0, lastChatSeq:0, broadcast:''
};
const sessionId = crypto.randomUUID();
let socket = null, timer = null, handshakeTimer = null, helloTimer = null, seq = 0;
const backlog = [];
const seenMessageIds = new Set(),lastCommentByViewer=new Map(),subscriberIds=new Map();
const norm=s=>String(s??'').replace(/[\u0000-\u001f]/g,' ').trim().slice(0,140);
function val(o,...paths){ for(const p of paths){let x=o;for(const k of p.split('.'))x=x?.[k];if(x!==undefined&&x!==null&&x!=='')return x;}return undefined; }
function dedup(id){if(!id)return true;if(seenMessageIds.has(id))return false;seenMessageIds.add(id);while(seenMessageIds.size>6000)seenMessageIds.delete(seenMessageIds.values().next().value);return true;}
function push(kind,name,userId,message,source='youtube',eventId=''){
 const evt={seq:++seq,kind,name:norm(name).slice(0,35)||'VIEWER',userId:norm(userId).slice(0,95),message:norm(message),eventId:norm(eventId),source};
 backlog.push(evt);if(backlog.length>1000)backlog.shift();
 if(source==='youtube' && kind==='comment'){
  state.chatEvents++;
  state.lastViewer=evt.name;
  state.lastChatAt=Date.now();
  state.lastChatSeq=evt.seq;
 } else if(source==='youtube' && kind==='subscriber') state.subscriberEvents++;
 return evt;
}
function parseStreamerEvent(obj){
 if(!obj||String(obj.event?.source).toLowerCase()!=='youtube')return null;
 const type=String(obj.event.type||''); const d=obj.data||{};
 if(type==='Message'){
  const raw=val(d,'message.message','message.text','text','comment.text');
  const message=typeof d.message==='string' ? d.message : raw;
  if(typeof message!=='string'||!message.trim())return null;
  const name=norm(val(d,'user.name','user.displayName','user.userName','user.username','user.login','displayName','author.name')||'VIEWER');
  const uid=norm(val(d,'user.id','user.channelId','user.userId','author.channelId','author.id')||'name:'+name.toLowerCase());
  const mid=norm(val(d,'eventId','messageId','message.id','id')||'');
  if(!dedup(mid))return null;
  // 1.5 sec per-viewer cooldown to discourage chat spam. All message text works (fight special in Unity).
  const now=Date.now();const until=lastCommentByViewer.get(uid)||0;
  if(now-until<1500)return null;
  lastCommentByViewer.set(uid,now);while(lastCommentByViewer.size>10000)lastCommentByViewer.delete(lastCommentByViewer.keys().next().value);
  state.broadcast=norm(d.broadcast?.title);
  return push('comment',name,uid,message,'youtube',mid);
 }
 if(type==='NewSubscriber'){
  const name=norm(val(d,'user.name','user.displayName','user.userName','user.username','displayName')||'');
  if(!name)return null;
  const uid=norm(val(d,'user.id','user.channelId','user.userId')||'name:'+name.toLowerCase());
  const mid=norm(val(d,'eventId','id')||'');if(!dedup(mid))return null;
  if(subscriberIds.has(uid)&&Date.now()-subscriberIds.get(uid)<24*3600000)return null;
  subscriberIds.set(uid,Date.now());while(subscriberIds.size>3000)subscriberIds.delete(subscriberIds.keys().next().value);
  return push('subscriber',name,uid,'','youtube',mid);
 }
 return null;
}
const wanted=['Message','NewSubscriber'];
function subscribe(ws) {
 ws.send(JSON.stringify({request:'Subscribe',id:'fishsea-subscribe',events:{YouTube:wanted}}));
}
function hash(text) {
 return crypto.createHash('sha256').update(text,'utf8').digest('base64');
}
function connect(){
 clearTimeout(timer);
 try{
  const ws=new WebSocket(STREAMER_WS);socket=ws;
  state.reason='Connecting to the Streamer.bot WebSocket server.';
  handshakeTimer=setTimeout(()=>{
   if(socket!==ws)return;
   state.reason='Streamer.bot did not finish the connection. Check its WebSocket server.';
   ws.close();
  },5500);
  ws.addEventListener('open',()=>{
   state.connected=true;state.reason='Waiting for Streamer.bot to introduce itself.';
   // Older versions can accept Subscribe without first sending Hello.
   helloTimer=setTimeout(()=>{if(socket===ws && !state.subscribed) subscribe(ws);},700);
  });
  ws.addEventListener('message',packet=>{
   if(socket!==ws)return;
   let o;try{o=JSON.parse(String(packet.data))}catch{return;}
   if(o.request==='Hello'){
    clearTimeout(helloTimer);
    const {salt,challenge}=o.authentication||{};
    if(!STREAMER_PASSWORD||!salt||!challenge){
     subscribe(ws);
     return;
    }
    const authentication=hash(hash(STREAMER_PASSWORD+salt)+challenge);
    ws.send(JSON.stringify({request:'Authenticate',id:'fishsea-auth',authentication}));
    return;
   }
   if(o.id==='fishsea-auth'){
    if(o.status==='ok') subscribe(ws);
    else {
     clearTimeout(handshakeTimer);
     state.reason='Streamer.bot rejected the WebSocket password.';
    }
    return;
   }
   if(o.id==='fishsea-subscribe'){
    clearTimeout(handshakeTimer);
    state.subscribed=o.status==='ok';
    state.reason=state.subscribed ? 'Listening for YouTube chat. Streamer.bot must be monitoring your LIVE.' :
     'YouTube subscription failed. Check Streamer.bot and its WebSocket authentication.';
    return;
   }
   if(state.subscribed) parseStreamerEvent(o);
  });
  ws.addEventListener('error',()=>{
   if(socket===ws) state.reason='Start the Streamer.bot WebSocket server on 127.0.0.1:8080.';
  });
  ws.addEventListener('close',()=>{
   if(socket!==ws)return;
   clearTimeout(handshakeTimer);
   clearTimeout(helloTimer);
   if(state.subscribed) state.reason='Streamer.bot disconnected. Retrying automatically.';
   socket=null;state.connected=false;state.subscribed=false;timer=setTimeout(connect,3000);
  });
 }catch(e){state.reason=norm(e.message);clearTimeout(timer);timer=setTimeout(connect,3000);}
}
function respond(res,code,data){
 res.writeHead(code,{'Content-Type':'application/json; charset=utf-8','Cache-Control':'no-store','X-Content-Type-Options':'nosniff'});
 res.end(JSON.stringify(data));
}
async function receive(req, max = 5000) {
 let body = '';
 req.setEncoding('utf8');
 for await (const chunk of req) {
  body += chunk;
  if (body.length > max) throw Error('Body too large');
 }
 const value = JSON.parse(body);
 if (!value || typeof value !== 'object' || Array.isArray(value)) throw Error('Expected object');
 return value;
}

const assets = new Map([
 ['/host', ['index.html', 'text/html; charset=utf-8']],
 ['/host.css', ['host.css', 'text/css; charset=utf-8']],
 ['/host.js', ['host.js', 'text/javascript; charset=utf-8']]
].map(([url, [filename,type]]) => [url, {type, body: fs.readFileSync(path.join(__dirname,'host',filename))}]));

const settings = {
 pause: [0,1], music: [0,1], effects: [0,1], chat: [0,1],
 fights: [0,1], idleHunts: [0,1], idleSeconds: [30,3600],
 fightCooldown: [0,120], starterCount: [0,30], fishSize: [50,180], cameraZoom: [60,180], labelSize: [75,225]
};
const targetedCommands = new Set(['feed','fight','remove','levelUp']);
const allowedHosts = new Set([HOST+':'+PORT,'localhost:'+PORT]);
const validGameId = id => typeof id === 'string' && /^[a-f0-9]{32}$/.test(id);
let snapshot = null;
let lastHeartbeat = 0;
let confirmedSeq = 0;
const gameOnline = () => !!snapshot && Date.now()-lastHeartbeat < 4500;

function hostCommand(data) {
 const command = data.command;
 if (Object.hasOwn(settings,command)) {
  const [min,max] = settings[command];
  if (!Number.isInteger(data.value) || data.value < min || data.value > max) return null;
  return {command, value:data.value};
 }
 if (targetedCommands.has(command)) {
  const userId = norm(data.userId);
  return userId && snapshot.viewers.some(viewer => viewer.id === userId) ? {command,userId} : null;
 }
 if (command === 'demo') {
  const name = norm(data.name).replace(/[<>]/g,'').trim().slice(0,24);
  const message = norm(data.message);
  return name && message ? {command,name,message} : null;
 }
 return command === 'reset' || command === 'resetView' || command === 'kingfisherAttack' ? {command} : null;
}

const server=http.createServer(async(req,res)=>{
 if (!allowedHosts.has(req.headers.host)) return respond(res,403,{error:'Open the panel on this PC'});
 if (!req.url?.startsWith('/') || req.url.startsWith('//')) return respond(res,400,{error:'Invalid route'});
 const url=new URL(req.url,'http://'+HOST+':'+PORT);
 if (req.method==='POST' &&
     (!/^application\/json(?:;|$)/i.test(req.headers['content-type'] || '') ||
     (req.headers.origin && req.headers.origin !== 'http://'+req.headers.host)))
  return respond(res,403,{error:'Local JSON requests only'});

 if (req.method==='GET' && url.pathname==='/') {
  res.writeHead(302,{Location:'/host'}); return res.end();
 }
 if (req.method==='GET' && assets.has(url.pathname)) {
  const {type,body}=assets.get(url.pathname);
  res.writeHead(200,{'Content-Type':type,'Cache-Control':'no-store','X-Content-Type-Options':'nosniff',
   'Content-Security-Policy':"default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'"});
  return res.end(body);
 }
 if(req.method==='GET'&&url.pathname==='/health')return respond(res,200,{ok:true,app:'FISH SEA LIVE',sessionId,launcherId,...state,lastSeq:seq});
 if(req.method==='GET'&&url.pathname==='/events'){
  const gameId = url.searchParams.get('game');
  const requestedSession = url.searchParams.get('session');
  const cursor=Number(url.searchParams.get('after')||0);
  const after=Number.isSafeInteger(cursor) ? Math.max(0,Math.min(cursor,seq)) : 0;
  const activeGame=validGameId(gameId);
  if(activeGame && requestedSession===sessionId) confirmedSeq=Math.max(confirmedSeq,after);
  const start=!activeGame || requestedSession===sessionId ? after : confirmedSeq;
  const events=backlog.filter(e=>e.seq>start && (e.kind!=='host'||e.targetGame===gameId)).slice(0,100);
  return respond(res,200,{sessionId,connected:state.connected,subscribed:state.subscribed,lastSeq:events.length?events[events.length-1].seq:seq,events});
 }
 if (req.method==='GET' && url.pathname==='/status')
  return respond(res,200,{sessionId,game:gameOnline()?snapshot:null,stream:state});

 if (req.method==='POST' && url.pathname==='/reconnect') {
  clearTimeout(handshakeTimer);
  clearTimeout(helloTimer);
  const previous=socket;
  socket=null;state.connected=false;state.subscribed=false;
  previous?.close();
  connect();
  return respond(res,202,{ok:true});
 }

 if (req.method==='POST' && ['/game','/command','/test'].includes(url.pathname)) {
  let data;
  try { data = await receive(req,url.pathname==='/game' ? 90000 : 5000); }
  catch { return respond(res,400,{ok:false,error:'Invalid JSON'}); }

  if (url.pathname === '/game') {
   if (!validGameId(data.gameId) || !Array.isArray(data.viewers) || data.viewers.length>120 ||
       !data.viewers.every(viewer=>viewer && typeof viewer.id==='string' && typeof viewer.name==='string'))
    return respond(res,400,{ok:false,error:'Invalid game status'});
   snapshot=data;
   lastHeartbeat=Date.now();
   return respond(res,200,{ok:true});
  }

  if (url.pathname === '/command') {
   if (!gameOnline() || data.gameId !== snapshot.gameId)
    return respond(res,409,{ok:false,error:'The game is offline or has restarted'});
   const command=hostCommand(data);
   if (!command) return respond(res,400,{ok:false,error:'Invalid command or viewer left'});
   const event={seq:++seq,kind:'host',source:'operator',...command,targetGame:snapshot.gameId};
   backlog.push(event);
   if(backlog.length>1000)backlog.shift();
   return respond(res,202,{ok:true,seq:event.seq,sessionId});
  }

  const kind=data.kind==='subscriber'?'subscriber':'comment';
  const name=norm(data.name||'TEST VIEWER');
  const uid=norm(data.userId||'test:'+name.toLowerCase());
  if(kind==='comment'&&!norm(data.message))return respond(res,400,{ok:false,error:'message required'});
  return respond(res,200,{ok:true,event:push(kind,name,uid,norm(data.message||''),'local-test','test-'+crypto.randomUUID())});
 }
 respond(res,404,{error:'Not found'});
});
server.on('error',error => {
 console.error(error.code==='EADDRINUSE' ? 'Fish Sea port '+PORT+' is already in use.' : error.message);
 if (require.main===module) process.exitCode=1;
});
if(require.main===module){
 server.listen(PORT,HOST,()=>{
  console.log('\nFISH SEA LIVE - Bridge listening http://'+HOST+':'+PORT);
  console.log('Streamer.bot WebSocket: '+STREAMER_WS);
  console.log('Host panel: http://'+HOST+':'+PORT+'/host');
  console.log('Press Ctrl+C to stop.');
  connect();
 });
}
module.exports={server,parseStreamerEvent,push,state,backlog};

