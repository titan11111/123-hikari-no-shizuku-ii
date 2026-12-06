/* ===== day123追加: ためて使うアイテム（回復薬・魔力水） ===== */
const D3I={max:9,bag:{hp:2,mp:1},key:null,pad:false};
function D3I_save(){lsSet('d123items',JSON.stringify(D3I.bag));}
function D3I_load(cont){D3I.bag={hp:2,mp:1};if(cont){try{Object.assign(D3I.bag,JSON.parse(lsGet('d123items','{}')));}catch(e){}}D3I_save();}
addEventListener('keydown',e=>{if(!e.repeat&&e.code==='KeyH')D3I.key='hp';if(!e.repeat&&e.code==='KeyN')D3I.key='mp';});
function D3I_use(k){
  const name=k==='hp'?'回復薬':'魔力水';
  if(D3I.bag[k]<=0){sfx('clang');fxText(pl.x+6,pl.y-8,name+'が ない','#9aa0bb');return;}
  if(k==='hp'?G.hp>=G.hpMax:G.mp>=G.mpMax){fxText(pl.x+6,pl.y-8,'まんたん！','#9aa0bb');return;}
  D3I.bag[k]--;D3I_save();
  if(k==='hp')G.hp=Math.min(G.hpMax,G.hp+40);else G.mp=Math.min(G.mpMax,G.mp+30);
  fxText(pl.x+6,pl.y-8,k==='hp'?'HP+40':'MP+30',k==='hp'?'#7dff9a':'#49bfff');sfx('absorb');
  burst(pl.x+6,pl.y+6,16,k==='hp'?['#7dff9a','#ffffff']:['#49bfff','#ffffff'],1.4,26);
}
function D3I_tick(){
  const gp=navigator.getGamepads&&[...navigator.getGamepads()].find(Boolean),down=!!(gp&&gp.buttons[10]&&gp.buttons[10].pressed);
  if(down&&!D3I.pad)D3I.key=G.hp/G.hpMax<=G.mp/G.mpMax?'hp':'mp';D3I.pad=down;
  if(D3I.key){D3I_use(D3I.key);D3I.key=null;}
}
const D3I_baseUpdate=playerUpdate;playerUpdate=function(){D3I_baseUpdate();D3I_tick();};
const D3I_baseKill=killEnemy;killEnemy=function(e){const was=e.dead;D3I_baseKill(e);
  if(was||Math.random()>=.15)return;const k=Math.random()<.6?'hp':'mp';if(D3I.bag[k]>=D3I.max)return;
  D3I.bag[k]++;D3I_save();fxText(e.x+e.w/2,e.y-4,(k==='hp'?'回復薬':'魔力水')+' +1','#ffe070');sfx('ok');};
const D3I_baseStart=startGame;startGame=function(cont){D3I_load(cont);D3I_baseStart(cont);};
const D3I_baseHUD=drawHUD;drawHUD=function(){D3I_baseHUD();
  UT('回復薬×'+D3I.bag.hp+'（H）',5,30,{size:6,col:D3I.bag.hp?'#ff8aa0':'#6a6e80'});
  UT('魔力水×'+D3I.bag.mp+'（N）',70,30,{size:6,col:D3I.bag.mp?'#8fd8ff':'#6a6e80'});};
