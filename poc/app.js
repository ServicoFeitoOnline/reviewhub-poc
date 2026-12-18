(function(){

'use strict';
const M = window.ReviewModel;
const $ = s => document.querySelector(s);
const h = value => String(value??'').replace(/[&<>"']/g, c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const icon = (key,w=18,extra='')=>`<svg class="icon ${extra}" width="${w}" height="${w}" viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.85" stroke-linecap="round" stroke-linejoin="round">${ReviewIcons[key]||ReviewIcons.circle}</svg>`;
const user = id=>M.people.find(o=>o.id===id);
const project = id=>M.projects.find(o=>o.id===id);
const initials = name=>name.trim().split(' ').map(n=>n[0]).slice(0,2).join('');
const roleTitle={admin:'Administrador',author:'Solicitante',manager:'Gestora global'};
const projectIcons={api:'braces',portal:'app-window',pedidos:'package',mobile:'smartphone'};
const statusTitles={approved:'Aprovado',blocked:'Bloqueado',warning:'Com aviso',pending:'Em análise'};
const statusIcons={approved:'circle-check',warning:'triangle-alert',blocked:'circle-x',pending:'clock-3'};
const titles={all:'Pull requests',requests:'Exceções',history:'Histórico',metrics:'Indicadores',roles:'Perfis de acesso',rules:'Regras de revisão'};
const monogram=(p,small=false)=>`<span class="avatar a-${p?.id||'system'} ${small?'small':''}">${p?initials(p.name):icon('bot',16)}</span>`;
const picon=id=>`<span class="picon p-${id}">${icon(projectIcons[id],16)}</span>`;
const platform=name=>`<svg class="platform" viewBox="0 0 32 32" role="img" aria-label="${name}"><title>${name}</title>${name==='GitLab'?'<path fill="#e24329" d="M1 14.4 5.1 2.7c.25-.8 1.45-.8 1.75-.06L10.3 12h11.4l3.45-9.35c.25-.8 1.5-.8 1.75.05L31 14.4q1.8 4.85-2.25 8L16 31 3.25 22.4Q-.8 19.25 1 14.4Z"/><path fill="#fc6d26" d="M1.1 14c4.5.1 10.8 5.1 14.9 8.1L16 31 3 22.1Q-.7 19.3 1.1 14M30.9 14c-4.5.1-10.8 5.1-14.9 8.1V31l13-8.9q3.7-2.8 1.9-8.1"/><path fill="#fca326" d="m16 22 11-8.4-6 13.9-5 3.5-5-3.5-6-13.9Z"/><path fill="#e24329" d="M5.2 12h21.6L16 22Z"/>':'<path fill="#2684ff" fill-rule="evenodd" d="M2.25 3.5H30a1 1 0 0 1 1 1.2l-4.2 23.1q-.2 1.1-1.4 1.1H6.8q-1.2 0-1.4-1.1L1.2 4.7a1 1 0 0 1 1.05-1.2Zm9.35 8 1.4 9h6l1.4-9Z"/><path fill="#1653c0" d="M20.4 11.5h9.34L26.8 28q-.2.9-1.4.9h-9L11.6 11.5l1.4 9h6Z"/>'}</svg>`;
const key='reviewhub-visual-v2';
function fresh(){return {who:'lucas',prs:M.seed(),read:{},mails:[]}}
function restore(){try{return JSON.parse(localStorage.getItem(key))||fresh()}catch{return fresh()}}
let db=restore();
function persist(){try{localStorage.setItem(key,JSON.stringify(db))}catch{/* Funciona mesmo no modo privado sem armazenamento. */}}
persist();
const me=()=>user(db.who);
const accessible=()=>M.projects.filter(o=>me().projects.includes(o.id));
const canSee=p=>me().projects.includes(p.project)&&(me().role!=='author'||p.author===db.who);
const canDecide=p=>canSee(p)&&me().role==='admin'&&p.author!==db.who;
const startFilters=()=>({q:'',status:'',platform:'',pipeline:'',days:'',sort:'new',page:1});
let filters=startFilters(),scope='',view='all',currentId=null,tab='checks',popup='',timer,processing=null,guide=false;
const list=()=>db.prs.filter(p=>canSee(p)&&(!scope||p.project===scope)).sort((a,b)=>b.updated-a.updated);
const requested=p=>p.checks.some(c=>c.resolution==='requested');
const openRequests=()=>list().filter(requested);
const fmtDate=(ms,full=false)=>new Date(ms).toLocaleString('pt-BR',{day:'2-digit',month:'2-digit',...(full?{year:'numeric'}:{}),hour:'2-digit',minute:'2-digit'});
function ago(ms){
 const mins=Math.floor((Date.now()-ms)/60000);
 if(mins<=0)return 'Agora';
 if(mins<60)return `Há ${mins} min`;
 if(mins<1440)return `Há ${Math.floor(mins/60)} h`;
 const days=Math.floor(mins/1440);
 return days===1?'Ontem':`Há ${days} dias`;
}
const pill=(s,label)=>`<span class="pill ${s}"><i></i>${label||statusTitles[s]}</span>`;
function checkSymbol(p,source){
 const s=M.status(p,source),label=source+' · '+statusTitles[s];
 return `<span class="checkmark ${s}" aria-label="${label}" title="${label}">${icon(statusIcons[s],19)}</span>`;
}
function btn(action,txt,ic,style='secondary',data=''){
 return `<button type="button" class="btn ${style}" data-action="${action}" ${data}>${ic?icon(ic,17):''}${txt}</button>`;
}
function toast(txt,type='approved'){
 clearTimeout(timer);
 $('#toasts').innerHTML=`<div class="toast ${type}">${icon(statusIcons[type])}${h(txt)}</div>`;
 timer=setTimeout(()=>$('#toasts').innerHTML='',4500);
}
function closePopup(){$('#popup').innerHTML='';popup=''}
function changeView(next,projectId=scope,prId=null){
 closePopup(); closeDialog(); document.body.classList.remove('menu-open');
 filters=startFilters();scope=projectId;currentId=prId;view=next;tab='checks'; render();window.scrollTo(0,0);
}
function showPr(id,tabName='checks'){
 const p=db.prs.find(v=>v.id===+id);
 if(!p||!canSee(p))return;
 closePopup();closeDialog();currentId=p.id;tab=tabName;render();window.scrollTo(0,0);
}
function switchTo(id,keep=false){
 if(!user(id))return;
 db.who=id;persist();
 if(!me().projects.includes(scope))scope='';
 const p=db.prs.find(r=>r.id===currentId);
 if(keep&&p&&canSee(p))changeView('all',scope,p.id);
 else changeView('all','');
}
const navItem=(id,ic,count=0)=>`<button data-action="nav" data-id="${id}" class="nav-item ${view===id?'active':''}">${icon(ic,19)}${titles[id]}${count?`<b>${count}</b>`:''}</button>`;
function sidebar(){
 return `<nav><div class="nav-title">Menu principal</div>
 ${navItem('all','git-pull-request')}${navItem('requests','shield-alert',openRequests().length)}${navItem('history','history')}${navItem('metrics','chart-column')}
 <div class="nav-title split">Projetos</div>
 ${accessible().map(p=>`<button class="nav-item proj ${p.id===scope?'active':''}" data-id="${p.id}" data-action="project">${picon(p.id)}${h(p.name)}</button>`).join('')}
 <div class="nav-title split">Configuração</div>
 ${navItem('rules','book-open')}${navItem('roles','users')}
 </nav>
 <div class="aside-bottom">
 <button class="guide-box" data-action="guide"><span class="guide-head">${icon('circle-play',20)} Guia da demo</span><span>Explore o fluxo de revisão passo a passo.</span>${icon('arrow-up-right',16,'out')}</button>
 <button class="reset-btn" data-action="reset">${icon('rotate-ccw',16)}Reiniciar demo</button>
 </div>`;
}
function alerts(){
 const prList=list();
 return [...db.mails.filter(m=>me().role==='admin'&&prList.some(p=>p.id===m.prId)).map(m=>({...m,mail:true})),...prList.filter(p=>me().role==='author'?M.status(p)!=='approved'||p.checks.some(c=>c.resolution==='accepted'):requested(p)).map(p=>({prId:p.id,title:`PR #${p.id} · ${requested(p)?'Exceção solicitada':statusTitles[M.status(p)]}`,body:p.title,time:p.updated}))].sort((a,b)=>b.time-a.time);
}
function toolbar(){
 const u=me(),unread=alerts().filter(a=>a.time>(db.read[db.who]||0)).length;
 return `<button class="brand" data-action="nav" data-id="all" aria-label="eLaw ReviewHub, voltar à lista de PRs"><img src="assets/brand.svg" alt="eLaw" width="86" height="42"><span>ReviewHub</span></button>
 <button data-action="menu" class="ic menu" aria-label="Alternar menu">${icon('panel-left',19)}</button><span class="sep"></span>
 <button class="scope selector" data-action="scope" title="Filtrar por projeto">${scope?picon(scope):icon('layers',18)}${scope?h(project(scope).name):'Todos os projetos'}${icon('chevron-down',15)}</button>
 <div class="grow"></div>
 <button class="demo-badge" data-action="guide" title="Como usar a demonstração"><i></i>Modo demonstração</button>
 <button class="ic bell" data-action="alerts" aria-label="Notificações" title="Notificações">${icon('bell',20)}${unread?'<i></i>':''}</button><span class="sep"></span>
 <button class="person selector" data-action="people" title="Trocar perfil" aria-label="Trocar perfil, atual ${u.name}">${monogram(u)}<span class="identity"><strong>${u.name}</strong><small>${roleTitle[u.role]}</small></span>${icon('chevron-down',16)}</button>`;
}
function heading(title,desc,buttons=''){
 return `<div class="page-heading"><div><h1>${title}</h1><p>${desc}</p></div><div class="actions">${buttons}</div></div>`;
}
function sparkline(values){
 const max=Math.max(...values,1);
 const coords=values.map((v,i)=>[i*16,36-v/max*29]);
 let d=`M${coords[0][0]} ${coords[0][1]}`;
 coords.slice(1).forEach(([x,y],i)=>d+=` C${x-8} ${coords[i][1]} ${x-8} ${y} ${x} ${y}`);
 const id='spark'+(++sparkline.count);
 return `<svg viewBox="0 0 98 42" class="spark" aria-hidden="true"><defs><linearGradient x1="0" y1="0" x2="0" y2="1" id="${id}"><stop offset="0" stop-color="currentColor" stop-opacity=".2"/><stop offset="1" stop-color="currentColor" stop-opacity="0"/></linearGradient></defs><path d="${d} L96 42H0Z" fill="url(#${id})"/><path d="${d}" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round"/></svg>`;
}
function stats(prs){
 sparkline.count=0;
 const defs=[['','Total de PRs','git-pull-request'],['approved','Aprovados','circle-check'],['warning','Com avisos','triangle-alert'],['blocked','Bloqueados','octagon-x'],['pending','Em análise','clock-3']];
 const today=new Date().setHours(0,0,0,0);
 return `<div class="stats">${defs.map(([s,title,ic])=>{
 const rows=prs.filter(p=>!s||M.status(p)===s);
 const dates=Array.from({length:7},(_,i)=>{const d=new Date(today);d.setDate(d.getDate()-6+i);return d.getTime()});
 const values=dates.map((date,i)=>rows.filter(p=>p.updated>=date&&(!dates[i+1]||p.updated<dates[i+1])).length);
 return `<button class="stat ${s||'total'} ${s&&filters.status===s?'selected':''}" data-action="status" data-id="${s}" title="Filtrar por ${title.toLowerCase()}. Gráfico de PRs por dia da última atualização, últimos 7 dias."><span class="stat-title"><span>${icon(ic,18)}</span>${title}</span><strong>${rows.length}</strong>${sparkline(values)}</button>`;
 }).join('')}</div>`;
}
const norm=s=>String(s).normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase();
function filtered(rows){
 const f=filters;
 return rows.filter(p=>{
  const pr=project(p.project);
  return (!f.q||norm([p.title,`#${p.id}`,user(p.author).name,pr.name,p.branch].join(' ')).includes(norm(f.q.trim())))&&(!f.status||M.status(p)===f.status)&&(!f.platform||pr.platform===f.platform)&&(!f.pipeline||pr.pipeline===f.pipeline)&&(!f.days||p.updated>=Date.now()-f.days*86400000)
 }).sort((a,b)=>f.sort==='new'?b.updated-a.updated:a.updated-b.updated);
}
const opt=(arr,active)=>arr.map(([id,label])=>`<option value="${h(id)}" ${String(id)===String(active)?'selected':''}>${h(label)}</option>`).join('');
function filterBar(){
 const more=[filters.platform,filters.pipeline,filters.days].filter(Boolean).length;
 return `<div class="filters">
 <label class="search">${icon('search',17)}<input id="query" type="search" autocomplete="off" placeholder="Buscar por título, ID ou autor..." aria-label="Buscar por título, ID ou autor" value="${h(filters.q)}"><kbd>/</kbd></label>
 <div class="grow"></div>
 <label class="select small-select"><select id="status" aria-label="Filtrar por status">${opt([['','Todos os status'],...Object.entries(statusTitles)],filters.status)}</select>${icon('chevron-down',15)}</label>
 ${btn('filter','Filtros'+(more?' ('+more+')':''),'sliders-horizontal',more?'secondary on':'secondary')}</div>`;
}
function prTable(){
 const rows=filtered(view==='requests'?openRequests():list());
 const limit=7, max=Math.max(1,Math.ceil(rows.length/limit));
 filters.page=Math.min(filters.page,max);
 const start=(filters.page-1)*limit;
 return !rows.length?empty('Nenhum PR encontrado',view==='requests'&&!openRequests().length?'Não há pedidos de exceção pendentes neste escopo.':'Tente remover filtros ou mudar o termo de busca.',view==='requests'&&!openRequests().length?btn('nav','Ver pull requests','arrow-left','secondary','data-id="all"'):btn('clear','Limpar filtros','x')):
 `<div class="table-scroll"><table class="prs"><thead><tr><th>Pull request</th><th class="author-col">Autor</th><th class="small-col">CI</th><th class="small-col">IA</th><th>Status</th><th class="date-col"><button class="sort" data-action="sort">Atualização ${icon(filters.sort==='new'?'arrow-down':'arrow-up',14)}</button></th><th></th></tr></thead><tbody>
 ${rows.slice(start,start+limit).map(p=>{
 const pr=project(p.project),author=user(p.author);
 return `<tr data-action="open" data-id="${p.id}">
 <td><div class="pr-name">${platform(pr.platform)}<div><button data-action="open" data-id="${p.id}" class="subject">${h(p.title)}</button><div class="meta">#${p.id} <b>·</b> ${pr.name}</div></div></div></td>
 <td class="author-col"><span class="inline author">${monogram(author,true)}<span>${author.name}</span></span></td><td class="small-col">${checkSymbol(p,'CI')}</td><td class="small-col">${checkSymbol(p,'IA')}</td>
 <td>${pill(M.status(p),view==='requests'?'Em contestação':null)}${requested(p)&&view!=='requests'?`<span class="pending-mark" title="Exceção solicitada">${icon('message-square',14)}</span>`:''}</td>
 <td class="date-col time" title="${fmtDate(p.updated,true)}">${ago(p.updated)}</td><td class="go">${icon('chevron-right',17)}</td></tr>`}).join('')}</tbody></table></div>
 <div class="paginator"><span>Exibindo <strong>${start+1}–${Math.min(rows.length,start+limit)}</strong> de <strong>${rows.length}</strong> PRs</span>
 <div><button class="pg" aria-label="Página anterior" data-action="page" data-id="${filters.page-1}" ${start===0?'disabled':''}>${icon('chevron-left',15)}</button>
 ${Array.from({length:max},(_,i)=>`<button class="pg ${i+1===filters.page?'here':''}" data-action="page" data-id="${i+1}">${i+1}</button>`).join('')}
 <button class="pg" aria-label="Próxima página" data-action="page" data-id="${filters.page+1}" ${filters.page>=max?'disabled':''}>${icon('chevron-right',15)}</button></div></div>`;
}
function empty(lead,desc,act=''){return `<div class="empty">${icon('inbox',34)}<h3>${lead}</h3><p>${desc}</p>${act}</div>`}
function overview(){
 const requests=view==='requests';
 return heading(titles[view],requests?'Pedidos de exceção que aguardam uma decisão.':'Acompanhe as revisões automáticas dos seus projetos.',requests||me().role==='manager'?'':btn('simulate','Simular PR','plus','primary'))+
 (requests?'':stats(list()))+`<section class="card table-card">${filterBar()}<div id="list">${prTable()}</div></section>`;
}


const actions={
 request:['Solicitar exceção','Explique ao administrador por que esse bloqueio deve ser revisto.','Enviar solicitação','send'],
 ignore:['Ignorar aviso','O líder técnico receberá um e-mail simulado com a sua decisão. O registro ficará no histórico.','Ignorar e continuar','mail'],
 accept:['Aprovar exceção','Esta autorização vale apenas para esse bloqueio e commit. O sistema ainda verifica as demais pendências.','Aprovar exceção','check'],
 reject:['Recusar exceção','O PR seguirá bloqueado. O autor poderá corrigir o código ou enviar uma nova justificativa.','Manter bloqueio','x'],
 fix:['Simular correção','Um novo commit corrige este apontamento. A CI e a IA refazem a revisão e as decisões anteriores perdem a validade.','Enviar correção','git-commit-horizontal'],
 commit:['Simular novo commit','Um novo commit mantém o código deste exemplo e reinicia a revisão. Os avisos ignorados e as exceções anteriores perdem a validade.','Criar novo commit','git-commit-horizontal'],
 retry:['Repetir análise','A análise interrompida será executada novamente neste commit.','Analisar novamente','refresh-cw']
};
const reviewButton=(c,type,txt,ic,style='primary')=>btn('act',txt,ic,style,`data-kind="${type}" data-check="${c?.id||''}"`);
const resLabel={requested:'Exceção solicitada',accepted:'Exceção aprovada',rejected:'Exceção recusada',ignored:'Aviso ignorado'};
const suggestions={architecture:'O domínio já calcula o desconto. A linha 28 apenas exibe o valor.',dependency:'O fornecedor ainda exige o formato antigo para esta importação pontual.',test:'A regra da promoção mudou. Solicito revisão do valor esperado no teste.',build:'A compilação foi concluída no ambiente de referência. Peço a conferência desta execução.'};
function outcome(p){
 const s=M.status(p);
 if(s==='approved')return 'O revisor aprovou este commit. O PR está pronto para seguir.';
 if(s==='pending')return 'A revisão aguarda uma verificação obrigatória.';
 if(requested(p))return 'O PR continua bloqueado até a decisão do administrador ou uma correção.';
 if(s==='warning')return 'O solicitante precisa corrigir ou ignorar cada aviso.';
 return 'O solicitante pode corrigir a alteração ou pedir uma exceção.';
}
function finding(p,c){
 const resolved=['accepted','ignored'].includes(c.resolution);
 const owner=p.author===db.who;
 const state=resolved||c.level==='ok'?'approved':c.level;
 let buttons='';
 if(c.level==='pending'&&(canDecide(p)||owner))buttons=reviewButton(c,'retry','Repetir análise','refresh-cw');
 if(c.resolution==='requested'&&canDecide(p))buttons=reviewButton(c,'accept','Aprovar exceção','check','positive')+reviewButton(c,'reject','Recusar','x','danger-outline');
 if(!resolved&&['blocked','warning'].includes(state)&&owner){
   if(state==='warning')buttons=reviewButton(c,'ignore','Ignorar aviso','mail','secondary');
   else if(c.resolution!=='requested')buttons=reviewButton(c,'request','Solicitar exceção','shield-alert');
   buttons+=reviewButton(c,'fix','Simular correção','git-commit-horizontal',state==='warning'?'primary':'secondary');
 }
 const actionsHtml=buttons?`<div class="actions">${buttons}</div>`:'';
 const jump=!resolved&&['blocked','warning'].includes(state)&&!owner&&c.resolution!=='requested'?
   btn('switch',`Continuar como ${user(p.author).name.split(' ')[0]}`,'user-round','secondary',`data-id="${p.author}"`):
   c.resolution==='requested'&&!canDecide(p)?btn('switch','Ver como administrador','shield-check','secondary','data-id="lucas"'):'';
 return `<article class="card finding ${state}"><div class="check-head"><span class="status-square">${icon(statusIcons[state],20)}</span>
 <div><span class="eyebrow">${c.source==='CI'?'Integração contínua':'Inteligência artificial'}${c.rule!==c.source?' · '+h(c.rule):''}</span><h3>${h(c.title)}</h3></div>
 <div class="grow"></div>${pill(state,resLabel[c.resolution]||(c.level==='ok'?'Sem pendências':null))}</div>
 <div class="check-content">
 ${c.file?`<span class="filename">${icon('file-code-2',15)}${h(c.file)}</span>`:''}<p>${h(c.detail)}</p>
 ${c.suggestion?`<div class="guidance">${icon('sparkles',17)}<div><b>Sugestão</b><p>${h(c.suggestion)}</p></div></div>`:''}
 ${c.reason?`<div class="comment"><b>${h(user(p.author).name)} · ${c.level==='blocked'?'Justificativa':'Observação'}</b><p>${h(c.reason)}</p></div>`:''}
 ${c.decision?`<div class="comment"><b>Decisão do administrador</b><p>${h(c.decision)}</p></div>`:''}
 ${c.resolution==='ignored'?`<div class="note">${icon('mail',16)}E-mail simulado registrado no histórico.</div>`:''}
 ${actionsHtml}${jump?`<div class="demo-jump">${jump}<span>Troca de perfil na demo</span></div>`:''}</div></article>`;
}
function timeline(p){
 return `<section class="card tl"><h3>Histórico do PR</h3>${[...p.history].reverse().map(item=>{
 const a=user(item.actor);return `<div class="event">${monogram(a,true)}<div><b>${a?.name||'ReviewHub'}</b> <small>${fmtDate(item.time,true)}</small><p>${h(item.text)}</p></div></div>`}).join('')}</section>`;
}
function detail(p){
 const proj=project(p.project), a=user(p.author), s=M.status(p);
 const values=[['Projeto',picon(proj.id)+proj.name],['Solicitante',monogram(a,true)+a.name],['Plataforma',platform(proj.platform)+proj.platform],['Pipeline',icon('workflow',16)+proj.pipeline],['Tecnologia',icon('code-xml',16)+proj.tech],['Commit',icon('git-commit-horizontal',16)+p.sha],['Atualização',fmtDate(p.updated,true)]];
 return `<button class="back" data-action="back">${icon('arrow-left',16)}${titles[view]}</button>
 <div class="detail-title"><h1><span>#${p.id}</span> ${h(p.title)}</h1>${pill(s)}</div>
 <p class="detail-meta">${icon('git-branch',15)} ${h(p.branch)} ${icon('arrow-right',14)} main</p>
 <div class="detail-layout"><div class="review-main">
 <div class="tabs">${[['checks','Revisão',icon('list-checks',17)],['history','Histórico',icon('history',17)]].map(([k,l,i])=>`<button data-action="tab" data-id="${k}" class="${tab===k?'current':''}">${i}${l}</button>`).join('')}</div>
 ${tab==='history'?timeline(p):[...p.checks].sort((a,b)=>Number(a.level==='ok')-Number(b.level==='ok')).map(c=>finding(p,c)).join('')}</div>
 <aside class="detail-aside"><section class="card summary"><h3>Resumo do PR</h3><p>${outcome(p)}</p>
 ${values.map(([label,val])=>`<div class="summary-row"><span>${label}</span><strong>${val}</strong></div>`).join('')}
 ${db.who===p.author?reviewButton(null,'commit','Novo commit','git-commit-horizontal','secondary wide'):''}
 </section>
 <div class="mode-note">${icon('info',16)}<span>Ambiente de demonstração. As decisões só alteram os dados deste navegador.</span></div></aside></div>`;
}
function render(){
 const p=db.prs.find(r=>r.id===currentId);
 const text=p?`PR #${p.id}`:titles[view];
 document.title=`${text} · eLaw ReviewHub`;
 const content=p?detail(p):['all','requests'].includes(view)?overview():window.insights({view,rows:list(),who:me(),scope});
 $('#app').innerHTML=`<header>${toolbar()}</header>
 <aside id="sidebar">${sidebar()}</aside><button class="shade" data-action="menu" aria-label="Fechar menu"></button>
 <div id="shell"><main>${content}</main></div>`;
}
function selectPopup(type,el){
 const box=$('#popup');
 if(popup===type)return closePopup();
 closePopup();popup=type;
 let body='',title='';
 if(type==='people'){
  title='Trocar perfil';
  body=M.people.map(u=>`<button class="option" data-action="switch" data-id="${u.id}">${monogram(u)}<span><b>${u.name}</b><small>${roleTitle[u.role]}${u.projects.length===1?' · Consultivo':''}</small></span>${u.id===db.who?icon('check',17):''}</button>`).join('');
 }else if(type==='scope'){
  title='Projeto em exibição';
  body=[{id:'',name:'Todos os projetos'},...accessible()].map(p=>`<button class="option" data-action="project" data-id="${p.id}">${p.id?picon(p.id):icon('layers')}<span>${p.name}</span>${scope===p.id?icon('check',17):''}</button>`).join('');
 }else{
  title='Notificações da demo';
  body=alerts().map(a=>`<button class="option" data-action="open-history" data-id="${a.prId}">${icon(a.mail?'mail':'message-square',18)}<span><b>${h(a.title)}</b><small>${h(a.body)}</small><small>${ago(a.time)}</small></span></button>`).join('')||'<p class="nothing">Sem notificações no momento.</p>';
  db.read[db.who]=Date.now();persist();el.querySelector('i')?.remove();
 }
 const r=el.getBoundingClientRect();
 const w=Math.min(type==='alerts'?344:285,window.innerWidth-24);
 box.innerHTML=`<div class="popover" style="width:${w}px;top:${r.bottom+10}px;left:${Math.max(12,Math.min(innerWidth-w-12,type==='scope'?r.left:r.right-w))}px"><h4>${title}</h4>${body}</div>`;
}
const dlg=$('#modal');
function dialog(title,content,footer='',klass=''){
 closePopup();document.body.classList.remove('menu-open');
 dlg.className=klass;
 dlg.innerHTML=`<form id="dform"><div class="dlg-head"><h2 id="dialog-title">${title}</h2>${klass==='processing'?'':`<button type="button" class="ic" data-action="close" aria-label="Fechar">${icon('x',20)}</button>`}</div>
 <div class="dlg-content">${content}</div>${footer?`<div class="dlg-actions">${footer}</div>`:''}</form>`;
 if(!dlg.open)dlg.showModal();
}
function closeDialog(){if(dlg.open&&!processing)dlg.close()}
const cancel=()=>btn('close','Cancelar');
const submit=(label,ic,style='primary')=>`<button class="btn ${style}" type="submit">${ic?icon(ic,16):''}${label}</button>`;
function field(title,id,entries,val){
 return `<label class="field"><span>${title}</span><span class="select"><select name="${id}" id="${id}">${opt(entries,val)}</select>${icon('chevron-down',16)}</span></label>`;
}
function filterDlg(){
 const choices=prop=>[...new Set(accessible().map(p=>p[prop]))].map(name=>[name,name]);
 dialog('Filtrar pull requests',
 field('Plataforma','platform',[['','Todas as plataformas'],...choices('platform')],filters.platform)+
 field('Local da pipeline','pipeline',[['','Todas as pipelines'],...choices('pipeline')],filters.pipeline)+
 field('Última atualização','days',[['','Todo o período'],[1,'Últimas 24 horas'],[3,'Últimos 3 dias'],[7,'Últimos 7 dias']],filters.days),
 btn('clear','Limpar filtros',null,'link')+'<div class="grow"></div>'+cancel()+submit('Aplicar filtros','check'));
 $('#dform').onsubmit=e=>{e.preventDefault();Object.assign(filters,Object.fromEntries(new FormData(e.target)),{page:1});closeDialog();render()};
}
function simulate(scenario='architecture'){
 const sc=M.scenarios.find(s=>s.id===scenario),projectId=scope||'api';
 const authors=me().role==='author'?[me()]:M.people.filter(u=>u.role==='author');
 dialog('Simular pull request',`<p class="intro">Escolha uma situação para ver a CI e a IA em ação.</p>
 ${field('Cenário','scenario',M.scenarios.map(o=>[o.id,o.title]),sc.id)}
 <p class="scenario-copy" id="description">${sc.description}</p>
 <label class="field"><span>Título do PR</span><input name="title" id="prTitle" required maxlength="90" value="${h(sc.prTitle)}"></label>
 <div class="two-fields">${field('Projeto','project',accessible().map(p=>[p.id,p.name]),projectId)}
 ${field('Solicitante','author',authors.map(p=>[p.id,p.name]),authors[0].id)}</div>
 <p class="mode-note">${icon('info',16)}Você vai acompanhar a revisão como solicitante. Nenhum PR real será criado.</p>`,
 cancel()+submit('Iniciar revisão','play'),'simulate');
 $('#scenario').onchange=e=>{const demo=M.scenarios.find(s=>s.id===e.target.value);$('#prTitle').value=demo.prTitle;$('#description').textContent=demo.description};
 $('#dform').onsubmit=e=>{
  e.preventDefault();const data=Object.fromEntries(new FormData(e.target));
  const p=M.create({...data,id:Math.max(...db.prs.map(pr=>pr.id))+1});
  progress(p,()=>{db.prs.unshift(p);db.who=p.author;persist();changeView('all',scope,p.id)});
 };
}
function progress(p,done){
 const lines=['Recebendo o commit '+p.sha,'Executando a CI','Revisando alterações com IA'];
 dialog('Analisando PR #'+p.id,`<p class="intro">${h(p.title)}</p><div class="progress-steps">${lines.map((l,i)=>`<div id="step${i}">${icon('circle-dashed')}${l}</div>`).join('')}</div><small>Simulação local. Sem conexão com serviços externos.</small>`,'','processing');
 let i=0;
 function step(){
  if(i>0)$('#step'+(i-1)).innerHTML=icon('circle-check',19,'ok')+lines[i-1];
  if(i===3){processing=null;closeDialog();done();return}
  $('#step'+i).innerHTML=icon('loader-circle',18,'spin')+lines[i++];
  processing=setTimeout(step,520);
 }
 step();
}
function actDlg(kind,cid){
 const p=db.prs.find(p=>p.id===currentId),c=p.checks.find(c=>c.id===cid);
 const [title,desc,label,ic]=actions[kind],note=['request','ignore','reject','accept'].includes(kind);
 const required=kind==='request',prompt=required?'Justificativa':kind==='ignore'?'Motivo (opcional)':'Parecer (opcional)';
 const example=kind==='request'?(suggestions[c.id]||'Solicito uma revisão desta regra para o cenário descrito.'):kind==='accept'?'Conferi o trecho e autorizo a exceção para este commit.':kind==='reject'?'A regra continua válida. Corrija o trecho e envie um novo commit.':'A equipe está ciente e vai revisar este ponto na próxima entrega.';
 dialog(title,`<p class="intro">${desc}</p><div class="ref"><b>PR #${p.id}</b> · ${h(c?.title||p.title)}<small>${project(p.project).name} · ${p.sha}</small></div>
 ${note?`<label class="field"><span>${prompt}</span><textarea id="reason" name="reason" rows="4" ${required?'required':''} maxlength="500" placeholder="Escreva uma observação..."></textarea></label><button type="button" class="example" id="suggest">${icon('wand-sparkles',15)} Usar exemplo</button>`:''}`,cancel()+submit(label,ic,kind==='reject'?'destructive':kind==='accept'?'positive':'primary'));
 if(note)$('#suggest').onclick=()=>{$('#reason').value=example;$('#reason').focus()};
 $('#dform').onsubmit=e=>{
  e.preventDefault();const reason=$('#reason')?.value.trim()||'';
  if(required&&!reason){$('#reason').value='';$('#reason').reportValidity();return}
  try{M.act(p,kind,db.who,cid,reason)}catch(err){closeDialog();toast(err.message,'blocked');return}
  if(kind==='ignore')db.mails.unshift({prId:p.id,title:`E-mail simulado · PR #${p.id}`,time:p.updated,body:`${me().name} ignorou “${c.title}” no commit ${p.sha}.`});
  persist();
  const after=()=>{tab='checks';render();window.scrollTo(0,0);
   const msgs={ignore:'Aviso ignorado. E-mail simulado ao líder técnico.',request:'Exceção enviada ao administrador do projeto.',reject:'Exceção recusada. O PR continua bloqueado.',accept:'Exceção aprovada para este commit.',fix:'Correção revisada.',commit:'Novo commit revisado.',retry:'Análise concluída.'};
   toast(msgs[kind]+(M.status(p)==='approved'?' PR aprovado.':''),kind==='reject'?'blocked':'approved')};
  if(['fix','commit','retry'].includes(kind))progress(p,after);else{closeDialog();after()}
 };
}


function showGuide(){
 const steps=[
 ['42','Contestação de bloqueio','Entre como Ana e peça uma exceção. Depois, decida como Lucas.'],
 ['41','Aviso de teste ausente','Entre como Bruno. Ignore o aviso e veja o e-mail no histórico.'],
 ['40','Aprovação automática','Confira o resultado de um PR que passou em todas as verificações.'],
 ['34','Duas pendências','Resolva o aviso e veja por que o bloqueio permanece.'],
 ['36','Análise interrompida','Simule uma falha técnica e repita a análise.']
 ];
 dialog('Guia da demonstração',`<p class="intro">Selecione um exemplo para entrar no perfil do solicitante. Os dados são fictícios.</p>
 <div class="guide-list">${steps.map(([num,title,desc])=>`<button type="button" data-action="guide-pr" data-id="${num}"><em>#${num}</em><span><b>${title}</b><small>${desc}</small></span>${icon('chevron-right',17)}</button>`).join('')}</div>
 <p class="mode-note">${icon('info',16)}A demo guarda suas decisões neste navegador. Reinicie para recuperar os exemplos originais.</p>`,
 btn('reset','Reiniciar demo','rotate-ccw','link')+`<div class="grow"></div>`+btn('close','Fechar'));
}
function resetDialog(){
 dialog('Reiniciar demonstração?',`<p class="intro">Os PRs criados e as decisões simuladas neste navegador serão substituídos pelos exemplos originais. Nenhum dado externo será alterado.</p>`,cancel()+submit('Reiniciar demo','rotate-ccw'));
 $('#dform').onsubmit=e=>{e.preventDefault();db=fresh();persist();changeView('all','');toast('Exemplos originais restaurados.')};
}
document.addEventListener('click',e=>{
 const b=e.target.closest('[data-action]');
 if(!b){if(!e.target.closest('#popup'))closePopup();return}
 const {action,id,kind,check}=b.dataset;
 if(['people','scope','alerts'].includes(action)){selectPopup(action,b);return}
 closePopup();
 switch(action){
 case 'menu':document.body.classList.toggle(innerWidth<=1000?'menu-open':'hide-menu');break;
 case 'nav':changeView(id);break;
 case 'project':changeView(['roles','rules'].includes(view)?'all':view,id);break;
 case 'open':showPr(id);break;
 case 'open-history':showPr(id,'history');break;
 case 'switch':switchTo(id,true);toast(`Perfil ativo: ${me().name}`);break;
 case 'back':currentId=null;render();window.scrollTo(0,0);break;
 case 'tab':tab=id;render();break;
 case 'act':actDlg(kind,check);break;
 case 'filter':filterDlg();break;
 case 'clear':filters=startFilters();closeDialog();render();break;
 case 'page':filters.page=+id;$('#list').innerHTML=prTable();break;
 case 'sort':filters.sort=filters.sort==='new'?'old':'new';filters.page=1;$('#list').innerHTML=prTable();break;
 case 'status':filters.status=filters.status===id?'':id;filters.page=1;render();break;
 case 'reset':resetDialog();break;
 case 'simulate':simulate();break;
 case 'guide':showGuide();break;
 case 'guide-pr':{
  const r=db.prs.find(p=>p.id===+id);db.who=r.author;persist();changeView('all','',r.id);toast('Perfil ativo: '+me().name);break;
 }
 case 'close':closeDialog();break;
 }
});
document.addEventListener('input',e=>{
 if(e.target.id==='query'){filters.q=e.target.value;filters.page=1;$('#list').innerHTML=prTable()}
});
document.addEventListener('change',e=>{
 if(e.target.id==='status'){filters.status=e.target.value;filters.page=1;render()}
});
document.addEventListener('keydown',e=>{
 if(e.key==='Escape'){
  if(popup){closePopup();return}
  if(dlg.open)return;
  if(document.body.classList.contains('menu-open')){document.body.classList.remove('menu-open');return}
  if(currentId){currentId=null;render()}
 }
 if(e.key==='/'&&!dlg.open&&!e.target.closest('input,textarea,select')&&$('#query')){e.preventDefault();$('#query').focus()}
});
dlg.addEventListener('cancel',e=>{if(processing)e.preventDefault()});
dlg.addEventListener('click',e=>{if(e.target===dlg&&e.target.closest('dialog')&&e.clientX!==0){const b=dlg.getBoundingClientRect();if(e.clientX<b.left||e.clientX>b.right||e.clientY<b.top||e.clientY>b.bottom)closeDialog()}});
window.addEventListener('resize',closePopup);
Object.assign(window,{h,icon,project,user,fmtDate,monogram,heading});
render();

})();

