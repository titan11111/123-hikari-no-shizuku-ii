/* ===== day123追加: 下攻撃で乗っ取り / 召喚(立体魔法陣と蒸気) ===== */
const D3={ally:null,wait:0,can:false,plunge:false,key:false,padPrev:false,stage:0,steam:[]};
addEventListener('keydown',e=>{if(e.code==='KeyG'&&!e.repeat)D3.key=true;});
function D3_weak(e){return !e.dead&&!e.possessed&&e!==boss&&(BRAIN[e.t]||e.t==='knight'||e.t==='bars')&&(e.downT>0||e.hp*2<=e.maxhp);}
function D3_take(e){D3.plunge=false;pl.vx=pl.vy=0;D3.can=true;if(BRAIN[e.t])brainwash(e);else startPossess(e);}
function D3_summon(){
  if(!D3.can||D3.ally||D3.wait>0||pl.mode!=='norm')return;
  const k=mkEnemy('knight',pl.x+6+pl.dir*36,pl.y+pl.h);k.dir=pl.dir;k.state='PATROL';
  D3.ally={k,t:0,life:900,cd:0,floor:pl.y+pl.h,cx:k.x+k.w/2};D3.wait=1800;pl.inv=Math.max(pl.inv,30);D3.steam.length=0;
  sfx('tele');sfx('bell');banner('召喚！ まもりの騎士');
}
function D3_tick(){
  if(D3.stage!==G.stage){D3.stage=G.stage;D3.ally=null;D3.wait=0;}
  if(D3.wait>0)D3.wait--;
  const gp=navigator.getGamepads&&[...navigator.getGamepads()].find(Boolean),down=!!(gp&&gp.buttons[11]&&gp.buttons[11].pressed);
  if(D3.key||(down&&!D3.padPrev))D3_summon();D3.key=false;D3.padPrev=down;
  if(pl.mode==='host')D3.can=true;
  const A=D3.ally;if(!A)return;const k=A.k;A.t++;
  if(A.t>40&&A.t<130)for(let i=0;i<3;i++)D3.steam.push({x:A.cx+rnd(-22,22),y:A.floor-rnd(0,6),vx:rnd(-.9,.9),vy:-rnd(.5,2.2),r:rnd(2,5),t:0,life:rint(28,52),front:i===0});
  if(A.t===44){sfx('crumble');sfx('fire');shake=8;}
  for(let i=D3.steam.length-1;i>=0;i--){const p=D3.steam[i];p.t++;p.x+=p.vx;p.y+=p.vy;p.vy*=.96;p.r+=.18;if(p.t>p.life)D3.steam.splice(i,1);}
  if(A.t<110)return;
  if(--A.life<=0){burst(k.x+k.w/2,k.y+k.h/2,18,['#c9a0ff','#ffffff'],1.6,28);D3.ally=null;return;}
  if(A.cd>0)A.cd--;
  const cx0=k.x+k.w/2;let best=null,bd=200;
  for(const o of E){if(o.dead||o.possessed||!o.dmg||Math.abs(o.y+o.h/2-(k.y+k.h/2))>60)continue;const d=Math.abs(o.x+o.w/2-cx0);if(d<bd){bd=d;best=o;}}
  if(boss&&boss.active&&!boss.dead&&Math.abs(boss.x+boss.w/2-cx0)<bd)best=boss;
  const tx=best?best.x+best.w/2:pl.x+6-pl.dir*28,dx=tx-cx0,reach=best?best.w/2+26:10;
  if(Math.abs(dx)>1)k.dir=dx<0?-1:1;
  const walk=A.cd<25&&Math.abs(dx)>reach-(best?6:0);
  if(walk)k.x+=k.dir*1.5;
  if(Math.abs(k.y+k.h-(pl.y+pl.h))>48&&pl.onG){k.x=pl.x-8;k.y=pl.y+pl.h-k.h;}
  if(best&&A.cd===0&&Math.abs(dx)<=reach){A.cd=45;k.st=0;if(best===boss)bossDamage(12,k.dir,{});else damageEnemy(best,22,k.dir,{stomp:1});sfx('scythe');}
  k.state=A.cd>25?'ATTACK':'PATROL';k.st++;k.anim+=walk?1:.3;
}
function D3_circle(A,front){
  const age=A.t,open=Math.min(1,age/24),fade=Math.max(0,Math.min(1,(170-age)/30));if(fade<=0)return;
  const X=Math.round(A.cx-camx),Y=Math.round(A.floor-camy)-1,r=46*open;
  cx.save();cx.beginPath();cx.rect(X-80,front?Y:Y-40,160,40);cx.clip();   // 奥は人物の後ろ、手前は前
  cx.globalAlpha=fade*(front?1:.55);cx.lineWidth=front?2:1;
  for(const [rr,col] of [[r,'#c080ff'],[r*.76,'#ffd873']]){cx.strokeStyle=col;cx.beginPath();cx.ellipse(X,Y,rr,rr*.3,0,0,6.28);cx.stroke();}
  cx.strokeStyle='#c080ff';
  for(let i=0;i<6;i++){const a=age*.045+i*1.047,b=a+2.094;cx.beginPath();cx.moveTo(X+Math.cos(a)*r*.76,Y+Math.sin(a)*r*.23);cx.lineTo(X+Math.cos(b)*r*.76,Y+Math.sin(b)*r*.23);cx.stroke();}
  cx.fillStyle='#fff0b0';for(let i=0;i<10;i++){const a=-age*.03+i*.628,s=Math.sin(a)>0?3:2;cx.fillRect(Math.round(X+Math.cos(a)*r*.88),Math.round(Y+Math.sin(a)*r*.27)-s,s-1,s+1);}
  cx.restore();
}
function D3_steamDraw(front){for(const p of D3.steam){if(p.front!==front)continue;cx.globalAlpha=.6*(1-p.t/p.life);cx.fillStyle=p.t&1?'#e8e4ff':'#cfc8e8';cx.beginPath();cx.arc(Math.round(p.x-camx),Math.round(p.y-camy),p.r,0,6.28);cx.fill();}cx.globalAlpha=1;}
function D3_drawAlly(){
  const A=D3.ally;if(!A)return;
  D3_circle(A,false);D3_steamDraw(false);
  if(A.t>=80&&!(A.life<120&&(G.t&4))){cx.save();cx.globalAlpha=Math.min(1,(A.t-80)/30);drawEnemy(A.k);cx.restore();glow(A.k.x+A.k.w/2,A.k.y+A.k.h/2,22,'#a060ff',.3);}
  D3_steamDraw(true);D3_circle(A,true);cx.globalAlpha=1;
}
const D3_baseUpdate=playerUpdate;
playerUpdate=function(){
  // 空中で ↓+B = 下攻撃
  if(pl.mode==='norm'&&!pl.onG&&!D3.plunge&&K.d&&hit('b')){D3.plunge=true;KP.b=true;PR.b=0;sfx('jump');}
  D3_baseUpdate();
  if(D3.plunge){
    if(pl.mode!=='norm')D3.plunge=false;
    else{pl.vy=6.6;pl.vx*=.5;
      for(const e of E){if(e.dead||e.possessed||!ov(pl,{x:e.x,y:e.y-6,w:e.w,h:e.h+6}))continue;
        if(D3_weak(e)){D3_take(e);break;}
        if(e.hurtable){D3.plunge=false;damageEnemy(e,22,pl.dir,{stomp:1});pl.vy=-4.6;pl.inv=Math.max(pl.inv,14);break;}}
      if(D3.plunge&&boss&&!boss.dead&&boss.active&&ov(pl,boss)){D3.plunge=false;bossDamage(18,pl.dir,{});pl.vy=-4.6;pl.inv=Math.max(pl.inv,14);}
      if(D3.plunge&&pl.onG){D3.plunge=false;shake=Math.max(shake,4);burst(pl.x+6,pl.y+pl.h,10,['#a6ecff','#ffffff'],1.4,18);}}}
  D3_tick();
};
const D3_baseDraw=drawPlayer;
drawPlayer=function(){D3_drawAlly();D3_baseDraw();};
/* 乗っ取り中は、どの体でも頭の上にスライムが乗る */
const D3_baseRider=drawBrainRider;
drawBrainRider=function(){const e=pl&&pl.mode==='host'&&pl.host;if(!e)return;if(e.brain){D3_baseRider();return;}
  drawBlob(e.x+e.w/2,e.y+1+Math.sin(G.t*.2),10,7,PAL.slime,{eyes:true});};
