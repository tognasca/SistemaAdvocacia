const canEdit=['Artigos','Movimentos','Prazos','Agenda','Publicações','Interno']
const $=s=>document.querySelector(s), app=$('#app'), modal=$('dialog')
let state,tab='Visão geral',filter='',parent='',site
const esc=s=>String(s??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'",'&#39;')
const rows=k=>state.rows.filter(x=>x.kind===k)
const button=(label,act,cls='')=>`<button class="${cls}" data-act="${esc(act)}">${esc(label)}</button>`
const areas={
'Direito de família':'Divórcio, guarda, convivência e pensão. Na primeira conversa, identificamos as prioridades da família e os pontos que precisam de acordo.',
'Direito empresarial':'Constituição de sociedades, revisão de contratos comerciais e prevenção de conflitos entre sócios.',
'Direito imobiliário':'Compra, locação e regularização de imóveis. Analisamos o contrato, a matrícula e as obrigações das partes.',
'Direito do trabalho':'Orientação a profissionais e empresas sobre vínculos, verbas e condições de trabalho.',
'Direito civil':'Responsabilidade civil, obrigações, cobranças e negociação de acordos.',
'Sucessões':'Inventário, partilha, testamento e organização do patrimônio familiar.'}
const fields=(name,label,type='text',v='',opt=false)=>`<label>${label}${type==='area'?`<textarea rows="4" name="${name}" ${opt?'':'required'}>${esc(v)}</textarea>`:Array.isArray(type)?`<select name="${name}" ${opt?'':'required'}>${type.map(a=>{let [val,l]=Array.isArray(a)?a:[a,a];return `<option value="${esc(val)}" ${val===v?'selected':''}>${esc(l)}</option>`}).join('')}</select>`:`<input name="${name}" type="${type}" value="${esc(v)}" ${opt?'':'required'}>`}</label>`
const show=(title,content)=>{modal.querySelector('section').innerHTML='<h2>'+esc(title)+'</h2>'+content;modal.showModal();modal.scrollTop=0}
function form(k,inputs,send='Salvar'){
show(k,`<form><input type="hidden" name="kind" value="${esc(k)}">${inputs}<p role="alert"></p><button class="gold">${send} →</button></form>`)}
let timeout
function toast(t){$('#toast').textContent=t;clearTimeout(timeout);timeout=setTimeout(()=>$('#toast').textContent='',4500)}
async function post(url,data){
let res=await fetch('/'+url,{method:'POST',headers:{'X-Portal':'1'},body:data})
if(!res.ok)throw Error(res.status===401?'Confira seu acesso.':res.status===429?'Aguarde um minuto.':res.status===400||res.status===409?(await res.text()).slice(0,160):'Não foi possível concluir a operação.')
}
async function load(){
state=await (await fetch('/state')).json()
site=rows('Site')[0]||{title:'Aurora',body:'Atendimento jurídico para pessoas, famílias e empresas. Conheça as áreas do escritório e converse com a nossa equipe.',status:'Emerald Premium'}
document.body.className=site.status.split(' ')[0]
document.title=site.title+' | Advocacia'
state.user?dashboard():home()
}
const brand=()=>`<a href="#" class="brand"><span>⚖</span><div>${esc(site.title)}<small>ADVOCACIA</small></div></a>`
function home(){
app.innerHTML=`<header>${brand()}<nav><a href="#areas">Áreas de atuação</a><a href="#sobre">Escritório</a><a href="#contato">Contato</a></nav>${button('Área do cliente ↗','login','outline')}</header>
<section class="hero"><div><small>ADVOCACIA CONSULTIVA E CONTENCIOSA</small><h1>Clareza para<br>decisões <i>que<br>importam.</i></h1><p>${esc(site.body)}</p>${button('Solicitar atendimento  ↗','Contato','gold')} ${button('Acompanhar processo →','login','link')}</div><img src="/portico.svg" alt=""></section>
<section id="areas"><small>01 &nbsp; / &nbsp; ESPECIALIDADES</small><h2>Áreas de atuação</h2><div class="grid">${Object.keys(areas).map((a,i)=>button('0'+(i+1)+'　'+a+' ↗',a,'area')).join('')}</div></section>
<section id="sobre"><small>02 &nbsp; / &nbsp; O ESCRITÓRIO</small><h2>${esc(site.title)} Advocacia</h2><p>${esc(site.body)}</p><p>Na primeira conversa, ouvimos seu relato e identificamos os documentos necessários. Pelo portal, você pode acompanhar as etapas do processo e falar diretamente com a equipe.</p>
${rows('Artigos').map(x=>`<details><summary>${esc(x.title)}</summary><p>${esc(x.body)}</p></details>`).join('')}</section>
<footer id="contato">${brand()}${button('Agendar conversa','Contato','gold')}${site.owner?`<a href="https://wa.me/${site.owner}">WhatsApp ↗</a>`:''}${button('Privacidade','privacy','link')}${state.demo?'<small>DEMONSTRAÇÃO · DADOS FICTÍCIOS</small>':''}</footer>`}
const statuses={Contato:['Em contato','Qualificado','Agendado','Contratado','Arquivado'],Movimentos:['Publicado','Em revisão'],Artigos:['Publicado','Rascunho'],Processos:['Ativo','Pausado','Sigiloso','Arquivado'],Agenda:['Confirmado','Cancelado','Realizado'],Prazos:['Em revisão','Validado','Cumprido'],Publicações:['Em análise','Tratada'],Mensagens:['Lida','Respondida']}
const fmt=d=>d?new Date(d).toLocaleString('pt-BR',{dateStyle:'short',timeStyle:'short'}):''
function card(x){
let k=x.kind,proc=state.rows.find(y=>y.id===x.parent)
return `<article><small>${esc(k)} · ${esc(fmt(x.date||x.created))}</small><h3>${esc(x.title)}</h3><b>${esc(x.status)}</b><p>${esc([proc?.title,x.key,x.owner,x.body].filter(Boolean).join('\n'))}</p>
${k==='Documentos'?`<a href="/file/${x.id}">Baixar PDF ↓</a>`:''}
${k==='Processos'?button('Abrir processo →','open:'+x.id):''}
${state.staff&&canEdit.includes(k)?button('Editar','edit:'+x.id):''}
${state.staff&&statuses[k]?button('Atualizar situação','status:'+x.id):''}
${state.jud&&k==='Processos'&&x.status!=='Sigiloso'?button('Consultar DataJud','sync:'+x.id):''}</article>`}
function notices(){
const today=Date.now(),pending=rows('Prazos').filter(x=>x.status!=='Cumprido'&&Date.parse(x.date)<today+7*86400000)
const review=rows('Movimentos').filter(x=>x.status==='Em revisão')
const msg=rows('Mensagens').filter(x=>x.status==='Novo')
return '<div>'+[pending.length?button(pending.length+' prazo(s) vencidos ou nos próximos 7 dias','tab:Prazos'):'',review.length?button(review.length+' movimentação(ões) para revisar','tab:Movimentos'):'',msg.length?button(msg.length+' mensagem(ns) nova(s)','tab:Mensagens'):''].join('')+'</div>'
}
function dashboard(){
let tabs=['Visão geral',...(state.staff?['Contato','Clientes']:[]),'Processos','Movimentos','Agenda','Documentos','Mensagens',...(state.staff?['Prazos','Publicações','Interno','Artigos','Site','Auditoria']:[])]
let metrics=state.staff?['Contato','Processos','Agenda','Prazos']:['Processos','Movimentos','Agenda','Mensagens']
let overview=tab===tabs[0],current=state.rows.find(x=>x.id===parent)
let list=parent?state.rows.filter(x=>x.parent===parent):overview?state.rows.filter(x=>!['Auditoria','Site','Clientes'].includes(x.kind)).slice(0,8):rows(tab)
if(['Agenda','Prazos'].includes(tab))list.sort((a,b)=>a.date.localeCompare(b.date))
if(parent||tab==='Movimentos')list.sort((a,b)=>(b.date||b.created).localeCompare(a.date||a.created))
app.innerHTML=`<div class="shell"><aside>${brand()}${tabs.map(k=>button(k,'tab:'+k,k===tab?'active':'')).join('')}${button('Sair','logout')}</aside><section class="panel"><small>${esc(state.user)} · ${state.staff?'GESTÃO':'PORTAL'}</small><h2>${esc(current?.title||tab)}</h2>
${overview?`<div class="grid">${metrics.map(k=>button(k+'　'+rows(k).length,'tab:'+k,'area')).join('')}</div>${notices()}<h3>Atividade recente</h3>`:''}
${tab==='Site'?'<p>DataJud · '+(state.jud?'Chave configurada':'Sem chave configurada')+' · '+(state.interval?'Intervalo configurado de '+state.interval+' min':'Consulta manual')+'</p>':''}
${parent?button('← Processos','tab:Processos')+(state.staff?['Movimentos','Agenda','Prazos','Interno','Publicações']:[]).concat(['Documentos','Mensagens']).map(k=>button('+ '+k,k)).join(''):!overview&&tab!=='Auditoria'&&(state.staff||['Documentos','Mensagens'].includes(tab))?button(tab==='Site'?'Personalizar':'+ '+tab,tab,'gold'):''}
${!overview?'<input id="search" aria-label="Pesquisar" placeholder="Pesquisar nesta lista">':''}
<div class="cards">${list.map(card).join('')||'<p>Nenhum registro por enquanto.</p>'}</div></section></div>`
if($('#search'))$('#search').oninput=e=>document.querySelectorAll('article').forEach(a=>a.hidden=!a.textContent.toLowerCase().includes(e.target.value.toLowerCase()))
}
const F=fields
function contact(a='Outra área'){
form('Contato',F('title','Nome')+F('email','E-mail','email')+F('phone','Telefone com DDD','tel')+F('area','Área',['Outra área',...Object.keys(areas)],a)+F('date','Horário desejado, sujeito a confirmação','datetime-local','',true)+F('body','Como podemos ajudar? Evite dados sensíveis.','area')+'<input hidden name="trap"><label><input type="checkbox" name="consent" required> Autorizo o uso dos dados para responder à solicitação.</label>','Enviar solicitação')}
document.onclick=async e=>{
if(e.target.closest('.close'))return modal.close()
let act=e.target.closest('[data-act]')?.dataset.act
if(!act)return
let [k,id]=act.split(':'),x=state.rows.find(y=>y.id===id)
if(k==='login')return form('Acesso',F('email','E-mail ou usuário')+F('password','Senha','password')+(state.demo?'<details><summary>Acessos de demonstração</summary>admin / Aurora!Demo2027<br>cliente@demo.test / Cliente!Demo2027</details>':''),'Entrar')
if(k==='privacy')return show('Privacidade','<p>Usamos nome, telefone, e-mail e relato para responder e organizar o atendimento. Para solicitar acesso, correção ou exclusão, use o formulário indicando “Privacidade”. Envie documentos apenas no portal autenticado.</p>')
if(k==='Contato')return contact()
if(areas[k])return show(k,'<p>'+areas[k]+'</p>'+button('Solicitar atendimento','area:'+k,'gold'))
if(k==='area')return contact(id)
if(k==='logout'){await post('logout');tab='Visão geral';parent='';return load()}
if(k==='tab'||k==='open'){parent=k==='open'?id:'';tab=parent?'Processos':id;dashboard();scrollTo(0,0);return}
if(k==='edit')return form('Editar','<input type="hidden" name="id" value="'+id+'">'+F('title','Título','text',x.title)+(['Agenda','Prazos'].includes(x.kind)?F('date','Data e hora','datetime-local',x.date):'')+F('body','Descrição','area',x.body))
if(k==='status')return form('Estado','<input type="hidden" name="id" value="'+id+'">'+F('status','Situação',statuses[x.kind],x.status))
if(k==='sync'){let d=new FormData();d.set('kind','Consultar');d.set('id',id);try{await post('save',d);await load();toast('Consulta concluída')}catch(err){toast(err.message)}return}
if(k==='Site')return form(k,F('title','Nome do escritório','text',site.title)+F('body','Apresentação','area',site.body)+F('theme','Identidade visual',['Emerald Premium','Luxury Gold','Modern Minimal'],site.status)+F('phone','WhatsApp com código do país','tel',site.owner,true))
if(k==='Clientes')return form(k,F('title','Nome')+F('email','E-mail','email')+F('password','Senha de acesso · mínimo 12 caracteres','password'))
let owner=state.staff?F('owner','Cliente',rows('Clientes').map(y=>[y.key,y.title+' · '+y.key])):''
let bind=parent?'<input type="hidden" name="parent" value="'+parent+'">':owner
if(k==='Processos')return form(k,owner+F('title','Assunto')+F('cnj','Número CNJ')+F('body','Tribunal · sigla, ex. TJSP')+F('status','Monitoramento',statuses.Processos,'Pausado')+'<details><summary>Ficha interna · restrita à equipe</summary>'+['Responsável','Auxiliares','Comarca','Vara','Instância','Classe','Área','Partes','Distribuição','Valor','Fase','Honorários','Notas'].map(n=>F(n,n,n==='Distribuição'?'date':'text','',true)).join('')+'</details>')
if(k==='Documentos')return form(k,bind+F('file','PDF · até 5 MB','file'))
form(k,(k==='Artigos'?'':bind)+F('title','Título')+(['Agenda','Prazos'].includes(k)?F('date','Data e hora','datetime-local'):'')+F('body',k==='Interno'?'Nota restrita à equipe':'Descrição','area'))
}
document.onsubmit=async e=>{
e.preventDefault()
const form=e.target,d=new FormData(form),k=d.get('kind'),submit=form.querySelector('button')
submit.disabled=true
try{await post(k==='Acesso'?'login':'save',d);modal.close();await load();toast(k==='Contato'?'Solicitação recebida. Aguarde a confirmação da equipe.':k==='Acesso'?'Acesso realizado':'Registro salvo')}catch(err){form.querySelector('[role=alert]').textContent=err.message}finally{submit.disabled=false}
}
load().catch(()=>app.textContent='Serviço indisponível. Recarregue a página.')
