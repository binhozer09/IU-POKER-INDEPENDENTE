(() => {
'use strict';
const $=s=>document.querySelector(s), suits=['♠','♥','♦','♣'], ranks=['2','3','4','5','6','7','8','9','10','J','Q','K','A'];
const rank=r=>r==='A'?14:r==='K'?13:r==='Q'?12:r==='J'?11:r==='10'?10:Number(r);
const labels=['Carta alta','Um par','Dois pares','Trinca','Sequência','Flush','Full house','Quadra','Straight flush'];
let players=[],deck=[],board=[],pot=0,street='Pré-flop',dealer=5,current=0,currentBet=0,minRaise=20,small=10,big=20,handNo=0,acted=[],done=true,busy=false,history=[],nextHandTimer=null,actionTimer=null,actionDeadline=0,dealPending=false,cardsRevealed=false,dealingIndex=-1,preAction="",timeBank=30,sitOut=false,layoutMode=0,sessionHands=0,playerStats=[];
const ACTION_SECONDS=15;
function stopActionTimer(){if(actionTimer)clearInterval(actionTimer);actionTimer=null;actionDeadline=0}
function startActionTimer(i){stopActionTimer();if(done||i<0||!players[i]||!able(players[i]))return;actionDeadline=Date.now()+ACTION_SECONDS*1000;const tick=()=>{if(done||current!==i){stopActionTimer();return}const left=Math.max(0,(actionDeadline-Date.now())/1000),node=document.querySelector('.p-seat.active .turn-timer');if(node){node.textContent=Math.ceil(left);node.style.setProperty('--timer-progress',left/ACTION_SECONDS)}if(left<=0){stopActionTimer();if(current===i&&!done){const p=players[i],action=p.bet<currentBet?'fold':'check';status(i===0?'Tempo esgotado. Ação automática.':players[i].name+' demorou.');perform(i,action)}}};tick();actionTimer=setInterval(tick,100)}
const fmt=n=>Math.floor(n).toLocaleString('pt-BR');
const alive=()=>players.filter(p=>!p.fold);
const able=p=>p&&!p.fold&&!p.all&&p.chips>0;
function shuffle(){deck=[];for(const s of suits)for(const r of ranks)deck.push({s,r});for(let i=deck.length-1;i>0;i--){const j=Math.floor(Math.random()*(i+1));[deck[i],deck[j]]=[deck[j],deck[i]]}}
const draw=()=>deck.pop();
function next(from,pred=able){for(let k=1;k<=players.length;k++){const i=(from+k)%players.length;if(pred(players[i]))return i}return -1}
function pay(p,n){const v=Math.min(Math.max(0,n),p.chips);p.chips-=v;p.bet+=v;p.total+=v;pot+=v;if(!p.chips)p.all=true;return v}
function combinations(a,k){const out=[];function rec(start,cur){if(cur.length===k){out.push(cur.slice());return}for(let i=start;i<=a.length-(k-cur.length);i++){cur.push(a[i]);rec(i+1,cur);cur.pop()}}rec(0,[]);return out}
function evaluateFive(cs){
 const rs=cs.map(c=>rank(c.r)).sort((a,b)=>b-a),flush=cs.every(c=>c.s===cs[0].s),u=[...new Set(rs)];
 const seq=u.slice();if(seq.includes(14))seq.push(1);let straight=0;for(let i=0;i<=seq.length-5;i++)if(seq[i]-seq[i+4]===4){straight=seq[i];break}
 const g=[...new Set(rs)].map(r=>({r,n:rs.filter(x=>x===r).length})).sort((a,b)=>b.n-a.n||b.r-a.r);
 if(flush&&straight)return [8,straight];
 if(g[0].n===4)return [7,g[0].r,g[1].r];
 if(g[0].n===3&&g[1].n===2)return [6,g[0].r,g[1].r];
 if(flush)return [5,...rs];
 if(straight)return [4,straight];
 if(g[0].n===3)return [3,g[0].r,...g.slice(1).map(x=>x.r).sort((a,b)=>b-a)];
 if(g[0].n===2&&g[1].n===2)return [2,Math.max(g[0].r,g[1].r),Math.min(g[0].r,g[1].r),g[2].r];
 if(g[0].n===2)return [1,g[0].r,...g.slice(1).map(x=>x.r).sort((a,b)=>b-a)];
 return [0,...rs];
}
function compare(a,b){for(let i=0;i<Math.max(a.length,b.length);i++){const d=(a[i]||0)-(b[i]||0);if(d)return d}return 0}
function evaluate(cards){let best=null;for(const c of combinations(cards,5)){const s=evaluateFive(c);if(!best||compare(s,best)>0)best=s}return best}
function handLabel(p){return labels[evaluate([...p.cards,...board])[0]]}
function status(s){$('#game-status').textContent=s}
// Início da partida: listener delegado e registrado antes dos controles secundários.
document.addEventListener('click',e=>{
 const button=e.target.closest('#start-game');if(!button)return;
 e.preventDefault();
 const overlay=$('#start-overlay'),stage=$('#game-stage');
 if(overlay)overlay.hidden=true;
 if(stage)stage.classList.remove('game-locked');
 try{newGame()}catch(error){status('Erro ao iniciar a mesa. Atualize a página e tente novamente.');console.error('IU POKER start error:',error)}
},true);
function renderCard(c,back=false){if(back||!c)return '<span class="p-card back"><b>IU</b><i>♠</i></span>';return '<span class="p-card '+('♥♦'.includes(c.s)?'red':'')+'"><b>'+c.r+'</b><i>'+c.s+'</i></span>'}
function renderChipStack(amount,kind='pot'){
 if(!amount)return '';
 const count=Math.min(7,Math.max(2,Math.ceil(amount/80)));
 const colors=['ivory','red','blue','black','green'];
 const color=amount>=1000?'black':amount>=300?'green':amount>=100?'blue':amount>=40?'red':'ivory';
 return '<span class="chip-stack '+kind+' '+color+'" aria-label="'+fmt(amount)+' fichas">'+Array.from({length:count},(_,i)=>'<i class="casino-chip" style="--n:'+i+'"><b></b></i>').join('')+'</span>';
}
function render(){
 $('#pot-value').textContent=fmt(pot);$('#pot-chips').innerHTML=renderChipStack(pot,'pot');$('#street-label').textContent=street.toUpperCase();$('#hand-count').textContent='MÃO '+handNo;
 $('#community-cards').innerHTML=Array.from({length:5},(_,i)=>renderCard(board[i],!board[i])).join('');
 $('#poker-seats').innerHTML=players.map((p,i)=>'<div class="p-seat '+(i===current&&!done?'active':'')+' '+(p.fold?'out':'')+' '+(i===0?'me':'')+' '+(Date.now()<(p.dealingUntil||0)?'dealing':'')+(dealingIndex===i?' deal-active':'')+'">'+(i===current&&!done?'<span class="turn-timer" aria-label="Tempo para agir">15</span>':'')+'<div class="p-seat-top"><span class="p-avatar" style="background-image:url(https://randomuser.me/api/portraits/'+(i===2||i===4?'women':'men')+'/'+([12,32,44,68,21,56][i])+'.jpg)"></span><span><b>'+p.name+'</b><small>'+(p.fold?'FOLD':p.all?'ALL-IN':i===dealer?'DEALER':'')+'</small></span></div><strong>'+fmt(p.chips)+'</strong><div class="p-hole">'+(p.cards.map(c=>renderCard(c,!(p.show||i===0))).join(''))+'</div><small class="p-bet">'+(p.bet?'APOSTA '+fmt(p.bet):'')+'</small>'+renderChipStack(p.bet,'seat-chips')+'</div>').join('');
 $('#my-stack').textContent=fmt(players[0].chips);$('#blind-text').textContent='BLINDS '+fmt(small)+' / '+fmt(big);
 $('#my-hole').innerHTML=players[0].cards.map(c=>renderCard(c,!cardsRevealed)).join('');
 const maxTotal=players[0].bet+players[0].chips,minTotal=Math.min(maxTotal,currentBet+minRaise);$('#raise-slider').min=minTotal;$('#raise-slider').max=Math.max(minTotal,maxTotal);if(Number($('#raise-slider').value)<minTotal||Number($('#raise-slider').value)>maxTotal)$('#raise-slider').value=minTotal;$('#raise-number').textContent=fmt(Number($('#raise-slider').value));
 const call=Math.max(0,currentBet-players[0].bet);
 $('#check-call').textContent=call?'PAGAR '+fmt(call):'PASSAR';
 $('#raise-button').textContent=currentBet>players[0].bet?'AUMENTAR':'APOSTAR';
 $('#all-in').textContent='ALL-IN '+fmt(players[0].chips);
}
function controls(on){document.querySelectorAll('.action-button').forEach(b=>b.disabled=!on);$('#raise-slider').disabled=!on;$('#action-panel').classList.toggle('your-turn',on)}
function log(s){history.unshift('Mão '+handNo+' · '+s);history=history.slice(0,30)}
function initPlayers(){players=['Você','Rafa','Bia','Caio','Luna','Theo'].map((name,i)=>({name,chips:500,bet:0,total:0,fold:false,all:false,cards:[],show:false,human:i===0,stats:{vpip:0,pfr:0,hands:0,raises:0}})) ;playerStats=players.map(p=>p.stats)}
function startHand(){
 if(players.filter(p=>p.chips>0).length<2){status('Partida encerrada. Inicie uma nova partida.');return}
 stopActionTimer();preAction='';sessionHands++;players.forEach(p=>p.stats.hands++);handNo++;if(handNo>1&&handNo%5===1){small*=2;big*=2}
 shuffle();board=[];pot=0;currentBet=0;minRaise=big;acted=Array(6).fill(false);done=false;busy=false;dealPending=true;cardsRevealed=false;dealingIndex=-1;
 players.forEach(p=>{p.bet=0;p.total=0;p.fold=p.chips===0;p.all=false;p.cards=[];p.show=false;p.dealingUntil=0});
 for(let r=0;r<2;r++)for(let k=1;k<=6;k++){const p=players[(dealer+k)%6];if(!p.fold)p.cards.push(draw())}
 street='Pré-flop';$('#next-hand').hidden=false;$('#next-hand').textContent='ABRIR CARTAS  ↗';controls(false);log('Nova mão · aguardando distribuição');render();status('Toque em ABRIR CARTAS para distribuir as cartas na mesa.');
}
function animateDeal(){
 if(!dealPending||done)return;
 dealPending=false;$('#next-hand').hidden=true;controls(false);status('Distribuindo as cartas…');
 const order=[];for(let round=0;round<2;round++)for(let k=1;k<=6;k++){const i=(dealer+k)%6;if(!players[i].fold)order.push(i)}
 let n=0;
 const step=()=>{
  if(n<order.length){dealingIndex=order[n++];render();setTimeout(step,185);return}
  dealingIndex=-1;cardsRevealed=true;players.forEach(p=>{p.dealingUntil=Date.now()+650});render();
  const sb=next(dealer),bb=next(sb);pay(players[sb],small);pay(players[bb],big);currentBet=Math.max(...players.map(p=>p.bet));current=next(bb);
  status('Cartas distribuídas. Boa partida!');log('Cartas distribuídas · blinds '+fmt(small)+'/'+fmt(big));progress();
 };
 step();
}
function roundComplete(){return players.every((p,i)=>p.fold||p.all||(acted[i]&&p.bet===currentBet))}
function actionable(){return players.filter(able).length}
function advanceStreet(){
 players.forEach(p=>p.bet=0);currentBet=0;minRaise=big;acted=Array(6).fill(false);
 if(street==='Pré-flop'){draw();board.push(draw(),draw(),draw());street='Flop'}
 else if(street==='Flop'){draw();board.push(draw());street='Turn'}
 else if(street==='Turn'){draw();board.push(draw());street='River'}
 current=next(dealer);render();log(street+' aberto');
}
function runout(){while(board.length<5){draw();board.push(draw())}street='River';render();showdown()}
function progress(){
 if(done)return;
 if(alive().length===1){awardUncontested();return}
 if(actionable()===0){runout();return}
 if(roundComplete()){
  if(street==='River'){showdown();return}
  advanceStreet();
  if(actionable()===0){runout();return}
 }
 if(current===0){busy=false;controls(true);render();status('Sua vez. Escolha sua ação.');if(preAction){const choice=preAction;preAction='';if(choice==='checkfold'){if(currentBet>players[0].bet)perform(0,'fold');else perform(0,'check');return}if(choice==='check'&&currentBet===players[0].bet){perform(0,'check');return}if(choice==='call'&&currentBet>players[0].bet){perform(0,'call');return}}return}
 controls(false);render();status(players[current].name+' está pensando…');
 if(!busy){busy=true;setTimeout(botAction,650+Math.random()*500)}
}
function botStrength(p){
 const a=rank(p.cards[0].r),b=rank(p.cards[1].r);let v=(a+b)/29;
 if(a===b)v+=.32;if(p.cards[0].s===p.cards[1].s)v+=.08;if(Math.abs(a-b)===1)v+=.05;
 if(board.length>=3){try{v=Math.max(v,.25+evaluate([...p.cards,...board])[0]*.085)}catch{}}
 return Math.min(1,v);
}
function botAction(){
 busy=false;if(done)return;const p=players[current];if(!able(p)){current=next(current);progress();return}
 const call=Math.max(0,currentBet-p.bet),strength=botStrength(p),ratio=call/Math.max(1,p.chips+call);
 let a='call';
 if(!call)a=strength>.8&&Math.random()<.22?'raise':'check';
 else if(ratio>.35&&strength<.48&&Math.random()<.78)a='fold';
 else if(p.chips<=call)a='allin';
 else if(strength>.9&&Math.random()<.14&&p.chips>call+minRaise)a='raise';
 perform(current,a);
}
function perform(i,action){
 const p=players[i],beforeBet=p.bet,call=Math.max(0,currentBet-p.bet),old=currentBet;
 if(action==='fold')p.fold=true;
 if(action==='call')pay(p,call);
 if(action==='check'&&call>0){status('Você precisa pagar ou desistir.');return}
 if(action==='allin'){pay(p,p.chips);if(p.bet>currentBet){const diff=p.bet-currentBet;currentBet=p.bet;if(diff>=minRaise){minRaise=diff;acted=Array(6).fill(false)}}}
 if(action==='raise'){
  const target=Math.min(p.bet+p.chips,Math.max(currentBet+minRaise,Number($('#raise-slider').value)||currentBet+minRaise));
  if(target>currentBet){pay(p,target-p.bet);currentBet=p.bet;minRaise=currentBet-old;acted=Array(6).fill(false)}else pay(p,p.chips);
 }
 if(i===0&&(action==='call'||action==='raise'||action==='allin'))p.stats.vpip++;if(action==='raise'||action==='allin')p.stats.pfr++;
 p.lastAction=action==='fold'?'DESISTIU':action==='check'?'CHECK':action==='call'?'PAGOU '+fmt(p.bet-beforeBet):action==='raise'?'AUMENTOU '+fmt(p.bet-beforeBet):'ALL-IN '+fmt(p.bet-beforeBet);
 acted[i]=true;
 if(alive().length===1){awardUncontested();return}
 current=next(i);controls(false);render();progress();
}
function showGameOver(){
 controls(false);done=true;
 $('#next-hand').hidden=true;
 $('#game-status').textContent='Suas fichas acabaram. Inicie uma nova partida para jogar novamente.';
 $('#game-stage').classList.add('game-locked');
 $('#game-over-overlay').hidden=false;
}
function queueNextHand(){
 controls(false);$('#next-hand').hidden=true;
 if(nextHandTimer)clearTimeout(nextHandTimer);
 if(players[0].chips<=0){showGameOver();return}
 if(players.filter(p=>p.chips>0).length<2){status('Você venceu a mesa! Todos os adversários ficaram sem fichas.');return}
 status('Mão encerrada. Preparando a próxima mão…');
 nextHandTimer=setTimeout(()=>{
  if(!done||players[0].chips<=0)return;
  dealer=next(dealer,p=>p.chips>0);
  startHand();
  animateDeal();
 },2500);
}
function awardUncontested(){const w=alive()[0],won=pot;w.chips+=pot;pot=0;done=true;players.forEach(p=>p.show=false);render();controls(false);status(w.name+' ganhou '+fmt(won)+' fichas: os demais desistiram.');log(w.name+' levou o pote');queueNextHand()}
function showdown(){
 if(done)return;const eligible=alive();players.forEach(p=>p.show=!p.fold);
 let levels=[...new Set(players.map(p=>p.total).filter(x=>x>0))].sort((a,b)=>a-b);
 if(levels.length){const top=levels.at(-1),prior=levels.length>1?levels.at(-2):0,topP=players.filter(p=>p.total>=top);if(topP.length===1){const p=topP[0],refund=top-prior;p.total-=refund;p.chips+=refund;pot-=refund}}
 levels=[...new Set(players.map(p=>p.total).filter(x=>x>0))].sort((a,b)=>a-b);let prev=0,results=[];
 for(const level of levels){const contributors=players.filter(p=>p.total>=level),amount=(level-prev)*contributors.length,contenders=contributors.filter(p=>!p.fold);prev=level;if(!amount||!contenders.length)continue;
  const scored=contenders.map(p=>({p,s:evaluate([...p.cards,...board])}));let best=scored[0].s;for(const x of scored)if(compare(x.s,best)>0)best=x.s;
  const winners=scored.filter(x=>compare(x.s,best)===0).map(x=>x.p).sort((a,b)=>((players.indexOf(a)-dealer-1+6)%6)-((players.indexOf(b)-dealer-1+6)%6));
  winners.forEach((w,j)=>w.chips+=Math.floor(amount/winners.length)+(j<amount%winners.length?1:0));
  results.push(winners.map(w=>w.name).join(' / ')+' · '+fmt(amount));
 }
 pot=0;done=true;render();controls(false);const hero=players[0];let message=results.join(' | ')+' · Sua mão: '+handLabel(hero);status(message);log('Showdown · '+message);queueNextHand();
}
function newGame(){stopActionTimer();timeBank=30;preAction='';sitOut=false;$('#sitout-toggle').textContent='SIT OUT';if(nextHandTimer)clearTimeout(nextHandTimer);$('#game-over-overlay').hidden=true;$('#game-stage').classList.remove('game-locked');initPlayers();dealer=5;handNo=0;small=10;big=20;history=[];$('#next-hand').hidden=true;startHand()}
$('#fold').addEventListener('click',()=>{if(!done&&current===0&&able(players[0]))perform(0,'fold')});
$('#check-call').addEventListener('click',()=>{if(!done&&current===0&&able(players[0]))perform(0,currentBet>players[0].bet?'call':'check')});
$('#raise-button').addEventListener('click',()=>{if(!done&&current===0&&able(players[0]))perform(0,'raise')});
$('#all-in').addEventListener('click',()=>{if(!done&&current===0&&able(players[0]))perform(0,'allin')});
$('#raise-slider').addEventListener('input',()=>{$('#raise-number').textContent=fmt(Number($('#raise-slider').value))});
$('#new-game').addEventListener('click',newGame);
function openTableModal(title,content){
 $('#table-modal-title').textContent=title;
 const node=$('#table-modal-content');node.innerHTML='';
 if(Array.isArray(content)){
  if(!content.length){node.textContent='Ainda não há jogadas registradas nesta partida.';return}
  const list=document.createElement('ol');list.className='history-list';
  content.forEach(item=>{const li=document.createElement('li');li.textContent=item;list.appendChild(li)});node.appendChild(list);
 }else node.textContent=content;
 $('#table-modal').hidden=false;
}
$('#history-open').addEventListener('click',()=>openTableModal('HISTÓRICO DE MÃOS',history));
$('#table-menu-open').addEventListener('click',()=>openTableModal('MENU DA MESA',[
 'IU POKER · TEXAS HOLD’EM',
 '6 lugares · 1 jogador e 5 adversários automáticos',
 'Blinds atuais: '+fmt(small)+' / '+fmt(big),
 'Temporizador de ação: '+ACTION_SECONDS+' segundos',
 'As fichas são virtuais. Não há apostas com dinheiro real.',
 'Use HISTÓRICO para consultar as últimas ações.',
 'Use TELA CHEIA para ampliar a mesa.'
]));
$('#table-modal').addEventListener('click',e=>{if(e.target.id==='table-modal'||e.target.closest('[data-modal-close]'))$('#table-modal').hidden=true});
document.addEventListener('keydown',e=>{if(e.key==='Escape')$('#table-modal').hidden=true});
$('#next-hand').addEventListener('click',()=>{if(dealPending){animateDeal();return}if(done){if(nextHandTimer)clearTimeout(nextHandTimer);dealer=next(dealer,p=>p.chips>0);startHand()}});
$('#restart-game').addEventListener('click',newGame);


function showSettings(){
 openTableModal('CONFIGURAÇÕES',[
  'Atalhos de teclado: C = check/call · F = fold · A = all-in',
  'Exibição de fichas em Big Blinds: '+(document.body.classList.contains('bb-view')?'ATIVADA':'DESATIVADA'),
  'Baralho de alto contraste: disponível nesta mesa',
  'As preferências são locais nesta sessão.'
 ]);
}
function updatePreaction(){document.querySelectorAll('[data-preaction]').forEach(b=>b.classList.toggle('selected',b.dataset.preaction===preAction))}
document.querySelectorAll('[data-preaction]').forEach(b=>b.addEventListener('click',()=>{
 preAction=preAction===b.dataset.preaction?'':b.dataset.preaction;updatePreaction();
 status(preAction?'Pré-ação armada: '+b.textContent+'. Será cancelada se a situação mudar.':'Pré-ação cancelada.');
}));
document.querySelectorAll('[data-size]').forEach(b=>b.addEventListener('click',()=>{
 const p=players[0];if(!p||done)return;
 const x=b.dataset.size;let target;
 if(x==='2.5'||x==='3')target=Math.max(currentBet+minRaise,Math.round(big*Number(x)));
 else if(x==='pot')target=currentBet+Math.max(minRaise,pot+Math.max(0,currentBet-p.bet));
 else target=currentBet+Math.max(minRaise,Math.round(pot*Number(x)/100));
 target=Math.min(p.bet+p.chips,target);$('#raise-slider').value=target;$('#raise-number').textContent=fmt(target);
}));
$('#timebank-button').addEventListener('click',()=>{
 if(done||current!==0||timeBank<=0){status('Banco de tempo disponível apenas na sua vez.');return}
 timeBank=Math.max(0,timeBank-15);actionDeadline+=15000;$('#timebank-value').textContent=timeBank+'s';status('Mais 15 segundos adicionados ao relógio.');
});
$('#sitout-toggle').addEventListener('click',()=>{
 sitOut=!sitOut;$('#sitout-toggle').textContent=sitOut?'VOLTAR À MESA':'SIT OUT';
 if(sitOut&&current===0&&!done){perform(0,currentBet>players[0].bet?'fold':'check')}
 status(sitOut?'Você ficará ausente a partir da próxima mão.':'Você voltou à mesa.');
});
$('#layout-toggle').addEventListener('click',()=>{
 layoutMode=(layoutMode+1)%3;document.body.dataset.tableLayout=['normal','compact','wide'][layoutMode];
 status('Layout da mesa: '+['normal','compacto','amplo'][layoutMode]+'.');
});
$('#settings-open').addEventListener('click',showSettings);
$('#reaction-button').addEventListener('click',()=>{
 const box=$('#side-reaction');box.textContent='👏  ❤️  😂  😎';box.classList.add('show');
 setTimeout(()=>box.classList.remove('show'),2400);
});
document.addEventListener('click',e=>{
 const seat=e.target.closest('.p-seat');if(!seat)return;
 const idx=[...document.querySelectorAll('.p-seat')].indexOf(seat),p=players[idx];if(!p)return;
 const vpip=p.stats.hands?Math.round(p.stats.vpip/p.stats.hands*100):0,pfr=p.stats.hands?Math.round(p.stats.pfr/p.stats.hands*100):0;
 openTableModal('SMART HUD · '+p.name,[
  'VPIP: '+vpip+'%',
  'PFR: '+pfr+'%',
  '3-Bet: '+(p.stats.raises>1?'calculando':'0%'),
  'ATS: '+(p.stats.raises?'ativo':'—'),
  'Mãos observadas: '+p.stats.hands,
  'Estatísticas aproximadas desta sessão local.'
 ]);
});
document.addEventListener('keydown',e=>{
 if(e.target.matches('input,textarea'))return;
 if(e.key.toLowerCase()==='c'&&current===0&&!done)$('#check-call').click();
 if(e.key.toLowerCase()==='f'&&current===0&&!done)$('#fold').click();
 if(e.key.toLowerCase()==='a'&&current===0&&!done)$('#all-in').click();
});

const fullscreenButton=$('#fullscreen-toggle');
function updateFullscreenButton(){
 const active=!!document.fullscreenElement;
 document.documentElement.classList.toggle('fullscreen-mode',active);
 fullscreenButton.textContent=active?'⤢ SAIR DA TELA CHEIA':'⛶ TELA CHEIA';
 fullscreenButton.setAttribute('aria-label',active?'Sair da tela cheia':'Ativar tela cheia e modo paisagem');
}
fullscreenButton.addEventListener('click',async()=>{
 try{
  if(!document.fullscreenElement){
   await document.documentElement.requestFullscreen();
   if(screen.orientation&&screen.orientation.lock){
    try{await screen.orientation.lock('landscape')}catch(e){status('Tela cheia ativada. Se não virar automaticamente, gire o celular para a horizontal.')}
   }
  }else{
   if(screen.orientation&&screen.orientation.unlock)screen.orientation.unlock();
   await document.exitFullscreen();
  }
 }catch(e){
  status('Seu navegador não permite tela cheia automática. Gire o celular para a horizontal e tente novamente.');
 }
 updateFullscreenButton();
});
document.addEventListener('fullscreenchange',updateFullscreenButton);
function quickRaise(amount){if(done||current!==0||!able(players[0]))return;const p=players[0],maxTotal=p.bet+p.chips,target=Math.min(maxTotal,Math.max(currentBet+minRaise,currentBet+amount));$('#raise-slider').value=target;perform(0,'raise')}
$('#bet-10').addEventListener('click',()=>quickRaise(10));
$('#bet-40').addEventListener('click',()=>quickRaise(40));
$('#bet-100').addEventListener('click',()=>quickRaise(100));

})();