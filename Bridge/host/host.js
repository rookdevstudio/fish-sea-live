'use strict';
const byId = id => document.getElementById(id);
const toggles = [...document.querySelectorAll('[data-command]')];
const numbers = {starterLimit:'starterCount', idleSeconds:'idleSeconds', fightCooldown:'fightCooldown'};
const viewSettings = {fishSizePercent:'fishSize', cameraZoomPercent:'cameraZoom', labelSizePercent:'labelSize'};
const dirty = new Set();
const viewEditing = new Set();
const rows = new Map();
let game = null;
let sessionId = '';
let pending = 0;
let pendingSince = 0;
let lastAction = '';
let pollTimer;

function notice(message, error = false) {
 const item = byId('notice');
 item.textContent = message;
 item.classList.toggle('error',error);
}

function connection(id, message, online) {
 const item = byId(id);
 item.textContent = message;
 item.classList.toggle('online',!!online);
}

function renderRows() {
 const query = byId('filter').value.trim().toLowerCase();
 const fish = (game?.viewers || []).filter(item=>item.name.toLowerCase().includes(query))
  .sort((a,b)=>b.level-a.level || b.health-a.health || a.name.localeCompare(b.name));
 const place = byId('fishRows');
 const shown = new Set();
 for (const viewer of fish) {
  let row = rows.get(viewer.id);
  if (!row) {
   row = document.createElement('tr');
   for (let i=0; i<6; i++) row.insertCell();
   const actions = document.createElement('div');
   actions.className = 'actions';
   for (const [command,label] of [['levelUp','Level +1'],['feed','Feed'],['fight','Fight'],['remove','Remove']]) {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = command==='levelUp' ? 'level-up' : 'subtle'+(command==='remove' ? ' danger' : '');
    button.textContent = label;
    button.dataset.command = command;
    button.setAttribute('aria-label',label+' '+viewer.name);
    button.addEventListener('click',()=>send(command,{userId:viewer.id}).catch(showFailure));
    actions.append(button);
   }
   row.cells[5].append(actions);
   rows.set(viewer.id,row);
  }
  const values = [viewer.name,viewer.level,viewer.health,viewer.comments,viewer.wins];
  for (let i=0; i<values.length; i++) {
   const value = String(values[i]);
   if (row.cells[i].textContent!==value) row.cells[i].textContent=value;
  }
  row.querySelector('[data-command="fight"]').disabled=viewer.busy;
  shown.add(viewer.id);
 }
 for (const [id,row] of rows) {
  if (!shown.has(id)) { row.remove(); rows.delete(id); }
 }
 for (let i=0; i<fish.length; i++) {
  const row = rows.get(fish[i].id);
  if (place.children[i]!==row) place.insertBefore(row,place.children[i]||null);
 }
 const empty = byId('empty');
 empty.hidden = fish.length>0;
 empty.textContent = !game ? 'Waiting for the game.' :
  (query ? 'No matching viewers.' : 'Viewer fish appear after the first chat message.');
}

function update(status) {
 const previous = game?.gameId;
 const sessionChanged = sessionId !== status.sessionId;
 sessionId = status.sessionId;
 game = status.game;
 connection('gameStatus',!game ? 'Game offline' : game.paused ? 'Game paused' : 'Game online',game&&!game.paused);
 connection('chatStatus',status.stream?.subscribed ? 'YouTube linked' :
  status.stream?.connected ? 'Chat connecting' : 'Chat offline',status.stream?.subscribed);
 const stream=status.stream;
 const canControl=!!game && (!game.bridgeSessionId || game.bridgeSessionId===sessionId);
 byId('chatDetail').textContent=stream?.reason || 'Bridge offline. Open OPEN_HOST_PANEL.bat to start it.';
 byId('reconnect').disabled=!sessionId;
 byId('liveReceived').textContent=stream?.chatEvents ?? '–';
 byId('liveApplied').textContent=game?.liveComments ?? '–';
 const latest=byId('latestChat');
 latest.hidden=!stream?.lastChatAt;
 if (!latest.hidden) {
  const applied=canControl && game.lastLiveChatSequence>=stream.lastChatSeq;
  const activity=applied ? 'Applied' : !game ? 'Waiting for game' :
   !game.chatEnabled ? 'Live chat is paused' : 'Waiting for delivery';
  const broadcast=stream.broadcast ? ' · '+stream.broadcast : '';
  latest.textContent=activity+' · '+stream.lastViewer+' · '+new Date(stream.lastChatAt).toLocaleTimeString()+broadcast;
 }
 if (previous!==game?.gameId || sessionChanged) {
  pending=0;
  dirty.clear();
  viewEditing.clear();
  lastAction='';
  notice(game ? 'Game connected.' : 'Open Fish Sea Live to connect.');
 }
 if (canControl && pending && game.lastHostSequence>=pending) {
  pending=0;
  lastAction=game.lastAction;
  notice(lastAction);
 } else if (pending && Date.now()-pendingSince>5500) {
  pending=0;
  notice('Command timed out. Check that the game is running.',true);
 } else if (game && !pending && game.lastAction!==lastAction && game.lastHostSequence>0) {
  lastAction=game.lastAction;
  notice(lastAction);
 }
 for (const id of ['toggles','settingsFields','demoFields','pause','reset','kingfisherAttack']) byId(id).disabled=!canControl;
 byId('viewFields').disabled=!canControl || !Number.isInteger(game?.cameraZoomPercent);
 byId('kingfisherAttack').disabled=!canControl || game.paused || game.birds===0 || (game.starters===0 && game.viewers.length===0);
 byId('labelSizePercent').disabled=!canControl || !Number.isInteger(game?.labelSizePercent);
 byId('pause').textContent=game?.paused ? 'Resume' : 'Pause';
 byId('starters').textContent=game?.starters ?? '–';
 byId('count').textContent=game?.viewers.length ?? '–';
 byId('birds').textContent=game?.birds ?? '–';
 if (game && !pending) {
  for (const toggle of toggles) toggle.checked=!!game[toggle.dataset.field];
  for (const id of Object.keys(numbers)) if (!dirty.has(id)) byId(id).value=game[id];
  for (const id of Object.keys(viewSettings)) {
   if (!viewEditing.has(id)) {
    byId(id).value=game[id] ?? 100;
    byId(id+'Value').value=byId(id).value+'%';
   }
  }
 }
 renderRows();
}

async function poll() {
 try {
  const response=await fetch('/status',{cache:'no-store',signal:AbortSignal.timeout(2500)});
  if (!response.ok) throw Error('Bridge unavailable');
  update(await response.json());
 } catch {
  update({game:null});
  notice('Bridge offline. Run RUN_BRIDGE.bat and refresh this page.',true);
 } finally { pollTimer=setTimeout(poll,750); }
}

async function send(command, params={}) {
 if (!game) throw Error('Open Fish Sea Live first.');
 const targetGame=game.gameId;
 const response=await fetch('/command',{method:'POST',headers:{'Content-Type':'application/json'},
  body:JSON.stringify({command,gameId:targetGame,...params}),signal:AbortSignal.timeout(3500)});
 const result=await response.json();
 if (!response.ok) throw Error(result.error||'Command failed');
 if (result.sessionId!==sessionId || targetGame!==game?.gameId) return;
 pending=Math.max(pending,result.seq);
 pendingSince=Date.now();
 notice('Sending command to the game…');
}

function showFailure(error) { notice(error.message,true); }
for (const [id, command] of Object.entries(viewSettings)) {
 const input=byId(id);
 input.addEventListener('input',()=>{
  viewEditing.add(id);
  byId(id+'Value').value=input.value+'%';
 });
 input.addEventListener('change',async()=>{
  const value=input.valueAsNumber;
  try { await send(command,{value}); }
  catch(error) { showFailure(error); }
  finally { if (input.valueAsNumber===value) viewEditing.delete(id); }
 });
}
byId('resetView').addEventListener('click',()=>send('resetView').catch(showFailure));
byId('reconnect').addEventListener('click',async()=>{
 try {
  const response=await fetch('/reconnect',{method:'POST',headers:{'Content-Type':'application/json'},body:'{}',
   signal:AbortSignal.timeout(3500)});
  if (!response.ok) throw Error('Could not reconnect chat.');
  notice('Reconnecting to Streamer.bot.');
 } catch(error) { showFailure(error); }
});
for (const input of toggles) input.addEventListener('change',()=>send(input.dataset.command,{value:Number(input.checked)}).catch(showFailure));
byId('pause').addEventListener('click',()=>send('pause',{value:Number(!game?.paused)}).catch(showFailure));
byId('filter').addEventListener('input',renderRows);
byId('demo').addEventListener('submit',event=>{
 event.preventDefault();
 send('demo',{name:byId('demoName').value,message:byId('demoMessage').value}).catch(showFailure);
});
for (const id of Object.keys(numbers)) byId(id).addEventListener('input',()=>dirty.add(id));
byId('settings').addEventListener('submit',async event=>{
 event.preventDefault();
 try {
  const changed = [...dirty];
  const values = changed.map(id=>[id,byId(id).valueAsNumber]);
  for (const [id,value] of values) {
   await send(numbers[id],{value});
   if (byId(id).valueAsNumber===value) dirty.delete(id);
  }
 } catch (error) { showFailure(error); }
});
byId('kingfisherAttack').addEventListener('click',()=>send('kingfisherAttack').catch(showFailure));
byId('reset').addEventListener('click',()=>byId('resetDialog').showModal());
byId('resetDialog').addEventListener('close',()=>{
 if (byId('resetDialog').returnValue==='reset') send('reset').catch(showFailure);
 byId('resetDialog').returnValue='';
});
window.addEventListener('pagehide',()=>clearTimeout(pollTimer));
window.addEventListener('pageshow',event=>{ if(event.persisted) poll(); });
poll();
