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
if(state.central)return central()
state.user?dashboard():home()
if(state.suspended)toast('Acesso suspenso. Contate a gestão do escritório.')
}
const brand=()=>`<a href="#" class="brand"><span>⚖</span><div>${esc(site.title)}<small>ADVOCACIA</small></div></a>`
function home(){
app.innerHTML=`<header>${brand()}<nav><a href="#areas">Áreas de atuação</a><a href="#sobre">Escritório</a><a href="#contato">Contato</a></nav>${button('Área do cliente ↗','login','outline')}</header>
<section class="hero"><div><small>ADVOCACIA CONSULTIVA E CONTENCIOSA</small><h1>Clareza para<br>decisões <i>que<br>importam.</i></h1><p>${esc(site.body)}</p>${button('Solicitar atendimento  ↗','Contato','gold')} ${button('Acompanhar processo →','login','link')}</div><img src="/portico.svg" alt=""></section>
<section id="areas"><small>01 &nbsp; / &nbsp; ESPECIALIDADES</small><h2>Áreas de atuação</h2><div class="grid">${Object.keys(areas).map((a,i)=>button('0'+(i+1)+'　'+a+' ↗',a,'area')).join('')}</div></section>
<section id="sobre"><small>02 &nbsp; / &nbsp; O ESCRITÓRIO</small><h2>${esc(site.title)} Advocacia</h2><p>${esc(site.body)}</p><p>Na primeira conversa, ouvimos seu relato e identificamos os documentos necessários. Pelo portal, você pode acompanhar as etapas do processo e falar diretamente com a equipe.</p>
${rows('Equipe').length?'<h3>Equipe</h3><div class="cards">'+rows('Equipe').map(x=>'<article><h3>'+esc(x.title)+'</h3><p>'+esc(x.body)+'</p></article>').join('')+'</div>':''}
${rows('Artigos').map(x=>`<details><summary>${esc(x.title)}</summary><p>${esc(x.body)}</p></details>`).join('')}</section>
<footer id="contato">${brand()}${button('Agendar conversa','Contato','gold')}${site.owner?`<a href="https://wa.me/${site.owner}">WhatsApp ↗</a>`:''}${button('Privacidade','privacy','link')}${state.demo?'<small>DEMONSTRAÇÃO · DADOS FICTÍCIOS</small>':''}</footer>`}
const money=n=>new Intl.NumberFormat('pt-BR',{style:'currency',currency:'BRL'}).format(n/100)
const paid=x=>rows('Pagamentos').filter(y=>y.parent===x.id).reduce((s,y)=>s+Number(y.amount),0)
const balance=x=>Number(x.amount)-paid(x)
const overdue=x=>balance(x)>0&&Date.parse(x.date+'T23:59:59')<Date.now()
function finance(){
 const bills=rows('Financeiro')
 return '<div class="stats">'+[['Recebido',bills.reduce((s,x)=>s+paid(x),0)],['A receber',bills.reduce((s,x)=>s+balance(x),0)],['Em atraso',bills.filter(overdue).reduce((s,x)=>s+balance(x),0)]].map(([label,n])=>'<div><small>'+label+'</small><h3>'+money(n)+'</h3></div>').join('')+'</div>'
}
function integrationPanel(){
 return button('Configurar monitoramento','Monitoramento','gold')+'<p>Escritório · '+esc(state.office)+'</p><p>Os indicadores mostram a configuração local. A disponibilidade de cada provedor depende da conta e do serviço externo.</p><div class="cards">'+Object.entries(state.integrations).map(([name,on])=>'<article><h3>'+name+'</h3><b>'+(on?(name==='DJEN'?'Consulta manual':'Configurado'):'Sem configuração')+'</b></article>').join('')+'</div><p>Segundo fator por e-mail · '+(state.mfa?'Ativo':'Desativado')+'</p>'
}
function extras(x){
 const k=x.kind
 let out=''
 if(x.amount)out+='<p class="amount">'+money(x.amount)+(k==='Financeiro'?'<br>Saldo '+money(balance(x))+(overdue(x)?' · Em atraso':''):'')+'</p>'
 if(!state.staff)return out+(k==='Contratos'&&x.status==='Compartilhado'?button('Confirmar leitura','Aceite:'+x.id):'')
 if(k==='Permissões'&&x.status==='Ativa')out+=Date.parse(x.date)>Date.now()?button('Revogar acesso','Revogar:'+x.id):'<p>Expirada</p>'
 if(k==='Processos'&&x.status!=='Sigiloso')out+=button('Liberar documentos','Permissões:'+x.id)
 if(k==='Assinatura'){
 const link=rows('Recorrência')[0]
 if(link){
 out+='<p>Mercado Pago · '+esc(link.status)+'<br>A autorização da assinatura não confirma pagamentos.</p>'
 if(link.body&&link.status==='Aguardando autorização')out+='<a target="_blank" rel="noopener noreferrer" href="'+esc(link.body)+'">Abrir checkout ↗</a>'
 out+=button('Consultar assinatura','Conciliar:'+link.id)
 }else if(state.integrations['Mercado Pago']&&x.status==='Ativa')out+=button('Preparar checkout mensal','Checkout:'+x.id)
 else out+='<p>Plano interno. O checkout exige um plano ativo e o Mercado Pago configurado.</p>'
 }
 if(k==='Financeiro'&&balance(x)>0)out+=button('Registrar pagamento','Receber:'+x.id)
 if(k==='Contato')out+=button('Confirmar reunião','Agendar:'+x.id)
 if(k==='Envios'&&x.status==='Falha')out+=button('Reenviar','Reenviar:'+x.id)
 if(k==='Processos'&&x.status!=='Sigiloso')out+=button('Buscar publicações e movimentos','Importar:'+x.id)
 if(['Movimentos','Publicações'].includes(k)&&state.integrations.OpenAI)out+=button('Gerar resumo interno','Resumo:'+x.id)
 return out
}
function operation(k,x){
 let content='<input type="hidden" name="id" value="'+x.id+'">'
 if(k==='Receber')content+='<p>Saldo '+money(balance(x))+'</p>'+F('reais','Valor recebido (R$)','text',(balance(x)/100).toFixed(2).replace('.',','))+F('body','Forma de pagamento',['Pix','Transferência','Cartão','Dinheiro','Outro'])
 if(k==='Agendar')content+=F('date','Data e horário confirmados','datetime-local',x.date)
 if(k==='Aceite')content+='<p>Confirmar que você leu o contrato? Este registro não equivale a uma assinatura digital.</p>'
 if(k==='Importar')content+=F('source','Fonte de consulta',['DJEN','Escavador','Codilo'].filter(s=>state.integrations[s]))+'<p>Consulta externa para este processo. O fornecedor pode cobrar pelo uso. Verifique a autorização e a cobertura.</p>'
 if(k==='Resumo')content+='<label><input required type="checkbox" name="consent"> Autorizo enviar o título e o texto deste registro à OpenAI. Conferi os dados e a autorização do cliente.</label><p>O rascunho ficará em Interno para revisão.</p>'
 form(k,content,'Confirmar')
}
function schedule(){
 const dates=state.rows.filter(x=>['Prazos','Agenda'].includes(x.kind)&&!['Cumprido','Cancelado','Realizado'].includes(x.status)).sort((a,b)=>a.date.localeCompare(b.date)).slice(0,5)
 return dates.length?'<h3>Agenda e prazos em aberto</h3><div class="schedule">'+dates.map(x=>button(fmt(x.date)+' · '+x.title,'tab:'+x.kind)).join('')+'</div>':''
}
const statuses={Privacidade:["Em análise","Respondida","Concluída"],Colaboradores:['Ativo','Bloqueado'],Clientes:['Bloqueado','Ativo'],Contratos:['Compartilhado','Arquivado'],Equipe:['Publicado','Rascunho'],Assinatura:['Ativa','Suspensa','Cancelada'],Contato:['Em contato','Qualificado','Agendado','Contratado','Arquivado'],Movimentos:['Publicado','Em revisão'],Artigos:['Publicado','Rascunho'],Processos:['Ativo','Pausado','Sigiloso','Arquivado'],Agenda:['Confirmado','Cancelado','Realizado'],Prazos:['Em revisão','Validado','Cumprido'],Publicações:['Em análise','Tratada'],Mensagens:['Lida','Respondida']}
const fmt=d=>d?new Date(d.length===10?d+'T12:00':d).toLocaleString('pt-BR',{dateStyle:'short',timeStyle:'short'}):''
function card(x){
let k=x.kind,proc=state.rows.find(y=>y.id===x.parent)
return `<article><small>${esc(k)} · ${esc(fmt(x.date||x.created))}</small><h3>${esc(x.title)}</h3><b>${esc(x.status)}</b><p>${esc([proc?.title,x.key,x.owner,x.body].filter(Boolean).join('\n'))}</p>
${k==='Documentos'?`<a href="/file/${x.id}">Baixar PDF ↓</a>`:''}
${k==='Processos'?button('Abrir processo →','open:'+x.id):''}
${state.staff&&canEdit.includes(k)?button('Editar','edit:'+x.id):''}
${signing(x)}${taskButtons(x)}${extras(x)}${state.staff&&statuses[k]&&x.status!=='Assinado'&&!(k==='Assinatura'&&rows('Recorrência').length)?button('Atualizar situação','status:'+x.id):''}
${state.jud&&k==='Processos'&&x.status!=='Sigiloso'?button('Consultar DataJud','sync:'+x.id):''}</article>`}
function notices(){
const today=Date.now(),pending=rows('Prazos').filter(x=>x.status!=='Cumprido'&&Date.parse(x.date)<today+7*86400000)
const review=rows('Movimentos').filter(x=>x.status==='Em revisão')
const msg=rows('Mensagens').filter(x=>x.status==='Novo')
return '<div>'+[pending.length?button(pending.length+' prazo(s) vencidos ou nos próximos 7 dias','tab:Prazos'):'',review.length?button(review.length+' movimentação(ões) para revisar','tab:Movimentos'):'',msg.length?button(msg.length+' mensagem(ns) nova(s)','tab:Mensagens'):''].join('')+'</div>'
}
function dashboard(){
let tabs=state.worker?['Tarefas','Horas','Documentos']:['Visão geral',...(state.staff?['Tarefas','Horas','Relatórios','Contato','Clientes','Colaboradores','Despesas']:[]),'Processos','Movimentos','Agenda','Documentos','Mensagens','Contratos','Financeiro','Pagamentos','Privacidade',...(state.staff?['Permissões','Prazos','Equipe','Envios','Integrações','Assinatura','Parcelas','Publicações','Interno','Artigos','Site','Auditoria']:[])]
let metrics=state.staff?['Contato','Processos','Agenda','Prazos']:['Processos','Movimentos','Agenda','Mensagens']
if(!tabs.includes(tab)){tab=tabs[0];parent=''}
let overview=tab==='Visão geral',current=state.rows.find(x=>x.id===parent)
let list=parent?state.rows.filter(x=>x.parent===parent):overview?state.rows.filter(x=>!['Auditoria','Site','Clientes','Recorrência'].includes(x.kind)).slice(0,8):rows(tab)
if(['Agenda','Prazos'].includes(tab))list.sort((a,b)=>a.date.localeCompare(b.date))
if(parent||tab==='Movimentos')list.sort((a,b)=>(b.date||b.created).localeCompare(a.date||a.created))
app.innerHTML=`<div class="shell"><aside>${brand()}${tabs.map(k=>button(k,'tab:'+k,k===tab?'active':'')).join('')}${!state.staff?(state.worker?'':button('Avisos','Avisos'))+button('Alterar senha','Senha'):''}${button('Sair','logout')}</aside><section class="panel"><small>${esc(state.user)} · ${state.staff?'GESTÃO':state.worker?'EQUIPE':'PORTAL'}</small><h2>${esc(current?.title||tab)}</h2>
${overview?`<div class="grid">${metrics.map(k=>button(k+'　'+rows(k).length,'tab:'+k,'area')).join('')}</div>${state.staff?button("Tarefas atrasadas · "+rows("Tarefas").filter(delayed).length,"tab:Tarefas"):""}${notices()}${schedule()}<h3>Atividade recente</h3>`:''}
${tab==='Privacidade'&&!state.staff?button('Exportar dados visíveis','Exportar'):''}
${tab==='Financeiro'?finance()+(state.staff?cash():''):tab==='Despesas'?cash():''}
${tab==='Tarefas'?board():tab==='Relatórios'?reports():''}
${tab==='Integrações'?integrationPanel():''}
${tab==='Site'?'<p>DataJud · '+(state.jud?'Chave configurada':'Sem chave configurada')+' · '+(state.interval?'Intervalo configurado de '+state.interval+' min':'Consulta manual')+'</p>':''}
${parent?button('← Processos','tab:Processos')+(state.staff?['Tarefas','Despesas','Movimentos','Agenda','Prazos','Interno','Publicações','Financeiro','Contratos']:[]).concat(['Documentos','Mensagens']).map(k=>button('+ '+k,k)).join(''):!overview&&!state.worker&&!(tab==='Privacidade'&&state.staff)&&!['Permissões','Parcelas','Tarefas','Horas','Relatórios','Auditoria','Envios','Pagamentos','Integrações'].includes(tab)&&!(tab==='Assinatura'&&rows(tab).length)&&(state.staff||['Documentos','Mensagens'].includes(tab))?button(tab==='Site'?'Personalizar':'+ '+tab,tab,'gold'):''}
${!overview&&!['Tarefas','Relatórios','Integrações'].includes(tab)?'<input id="search" aria-label="Pesquisar" placeholder="Pesquisar nesta lista">':''}
<div class="cards">${['Tarefas','Relatórios','Integrações'].includes(tab)?'':list.map(card).join('')||'<p>Nenhum registro por enquanto.</p>'}</div></section></div>`
if(tab==='Tarefas'){drawBoard();$('.controls').oninput=drawBoard}
if(tab==='Relatórios'){drawReport();$('.controls').oninput=drawReport}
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
if(k==='Exportar'){
 const link=document.createElement('a')
 link.href=URL.createObjectURL(new Blob([JSON.stringify({email:state.user,registros:state.rows.filter(x=>x.owner===state.user)},null,2)],{type:'application/json'}))
 link.download='meus-registros.json';link.click();setTimeout(()=>URL.revokeObjectURL(link.href),10000);return
}
if(k==='Privacidade')return form(k,F('title','Solicitação',['Acesso','Correção','Exclusão','Revogação'])+F('body','Detalhes do pedido','area')+'<p>O escritório analisará o pedido. Nenhum registro é apagado automaticamente.</p>')
if(k==='Revogar')return form(k,hiddenField('id',id)+'<p>Revogar o acesso de '+esc(x.owner)+' aos documentos deste processo?</p>','Revogar')
if(k==='Permissões'){
 const choices=operators().slice(1)
 if(!choices.length)return toast('Cadastre um colaborador ativo primeiro.')
 return form(k,hiddenField('id',id)+'<p>Autoriza a leitura de todos os PDFs atuais e futuros deste processo durante o período informado.</p>'+F('owner','Colaborador',choices)+F('days','Dias de acesso · máximo 30','number','1')+F('body','Justificativa','area'))
}
if(k==='Plano'||k==='Licença')return planForm(k,id)
if(k==='Certificado')return form(k,hiddenField('id',id)+F('fingerprint','SHA-256 do certificado do cliente')+'<p>Confira a identidade e o certificado por canal independente antes de vincular. Nunca envie a chave privada.</p>')
if(k==='Assinar')return form(k,hiddenField('id',id)+'<p>Assine o arquivo original sem alterações no seu assinador e selecione somente o arquivo de assinatura destacada.</p>'+F('signature','Assinatura CMS .p7s','file'))
if(k==='Checkout')return form(k,'<p>'+esc(x.title)+' · '+money(x.amount)+' por mês. O pagador confirma a contratação no Mercado Pago.</p>'+F('email','E-mail do pagador','email')+'<label><input type="checkbox" name="confirm" required> Autorizo criar a solicitação mensal pendente no Mercado Pago.</label>','Criar checkout')
if(k==='Conciliar')return form(k,x.status==='A conferir'?F('providerId','ID da assinatura no Mercado Pago'):'<p>Consultar a situação atual no Mercado Pago?</p>','Consultar')
if(k==='downloadReport')return downloadReport()
if(['Colaboradores','Tarefas','Mover','Delegar','Horas','Gerar prazo','Despesas','Baixa'].includes(k))return workForm(k,x)
if(['Receber','Agendar','Importar','Resumo','Aceite','Reenviar'].includes(k))return operation(k,x)
if(k==='Monitoramento')return form(k,'<label><input type="checkbox" name="djen" '+(rows('Monitoramento')[0]?.status==='Ativo'?'checked':'')+'> Consultar o DJEN para processos ativos</label><p>Intervalo em minutos · '+state.interval+'. Zero indica modo manual. Requer PostgreSQL. A consulta não substitui a conferência de intimações.</p>')
if(k==='Avisos'){
 const prefs=rows('Avisos')[0]
 return form(k,F('phone','WhatsApp com DDI e DDD','tel',prefs?.body,true)+'<label><input type="checkbox" name="opt" '+(prefs?.status==='Autorizado'?'checked':'')+'> Autorizo o escritório a enviar avisos genéricos de atualização por WhatsApp quando o serviço estiver ativo.</label><p>Desmarque e salve para cancelar a autorização.</p>')
}
if(k==='Senha')return form(k,F('current','Senha atual','password')+F('password','Nova senha · 12 caracteres ou mais','password'))
if(k==='recover')return form('Recuperar',F('email','E-mail cadastrado','email'),'Enviar código')
if(k==='login')return form('Acesso',F('email','E-mail ou usuário')+F('password','Senha','password')+(state.mfa?F('code','Código de e-mail · deixe vazio no primeiro envio','text','',true):'')+(state.recovery?'<button type="button" data-act="recover">Esqueci minha senha</button>':'')+(state.demo?'<details><summary>Acessos de demonstração</summary>admin / Aurora!Demo2027<br>cliente@demo.test / Cliente!Demo2027</details>':''),'Entrar')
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
if(k==='Equipe')return form(k,F('title','Nome e registro profissional')+F('body','Perfil e atuação','area'))
if(['Contratos','Financeiro','Assinatura'].includes(k)){
const who=k==='Assinatura'?'':parent?bind+'<input type="hidden" name="owner" value="'+esc(state.rows.find(x=>x.id===parent).owner)+'">':owner
return form(k,who+F('title',k==='Assinatura'?'Plano contratado':'Descrição')+(k==='Contratos'?'':F('reais','Valor (R$)')+F('date','Vencimento','date'))+F('body',k==='Contratos'?'Conteúdo do contrato':'Observações','area','',true))
}
if(k==='Processos')return form(k,owner+F('title','Assunto')+F('cnj','Número CNJ')+F('body','Tribunal · sigla, ex. TJSP')+F('status','Monitoramento',statuses.Processos,'Pausado')+'<details><summary>Ficha interna · restrita à equipe</summary>'+['Responsável','Auxiliares','Comarca','Vara','Instância','Classe','Área','Partes','Distribuição','Valor','Fase','Honorários','Notas'].map(n=>F(n,n,n==='Distribuição'?'date':'text','',true)).join('')+'</details>')
if(k==='Documentos')return form(k,bind+F('file','PDF · até 5 MB','file'))
form(k,(k==='Artigos'?'':bind)+F('title','Título')+(['Agenda','Prazos'].includes(k)?F('date','Data e hora','datetime-local'):'')+F('body',k==='Interno'?'Nota restrita à equipe':'Descrição','area'))
}
document.onsubmit=async e=>{
e.preventDefault()
const form=e.target,d=new FormData(form),k=d.get('kind'),submit=form.querySelector('.gold')
if(d.has('reais')){
 const value=d.get('reais').trim().replace(',','.')
 if(!/^\d{1,10}(\.\d{1,2})?$/.test(value)){form.querySelector('[role=alert]').textContent='Informe um valor como 1500,00';return}
 d.set('amount',String(Math.round(Number(value)*100)))
}
submit.disabled=true
try{
if(k==='Recuperar'||k==='Redefinir'){
 await post('recover',d)
 if(k==='Recuperar')return form('Redefinir','<p>Se a conta estiver ativa, o código chegará por e-mail. Ele vale por dez minutos.</p>'+hiddenField('email',d.get('email'))+F('code','Código de oito dígitos')+F('password','Nova senha de 12 a 256 caracteres','password'),'Trocar senha')
 modal.close();toast('Senha atualizada. Entre com a nova senha.');return
}
await post(k==='Acesso'?'login':['Certificado','Assinar'].includes(k)?'signature':['Plano','Licença'].includes(k)?'central':'save',d);modal.close();if(k==='Senha'){tab='Visão geral';parent=''}
if(k==='Tarefas'||k==='Gerar prazo'){tab=k==='Tarefas'?'Tarefas':'Prazos';parent=''}
await load();toast(k==='Contato'?'Solicitação recebida. Aguarde a confirmação da equipe.':k==='Acesso'?'Acesso realizado':'Registro salvo')}catch(err){form.querySelector('[role=alert]').textContent=err.message}finally{submit.disabled=false}
}
async function central(){
 const res=await fetch('/central')
 if(!res.ok)throw Error('Central indisponível')
 const offices=await res.json()
 app.innerHTML='<header>'+brand()+button('Sair','logout','outline')+'</header><section class="panel"><small>ADMINISTRAÇÃO SAAS</small><h2>Escritórios</h2><div class="cards">'+offices.map(x=>'<article><h3>'+esc(x.key)+'</h3>'+(x.available?'<b>'+esc(x.status)+'</b><p>'+esc(x.plan||'Plano não cadastrado')+' · '+money(x.amount||0)+'<br>Vencimento · '+esc(x.date||'—')+'<br>Provedor · '+esc(x.billing||'Sem vínculo')+'<br>'+x.clients+' clientes · '+x.staff+' colaboradores ativos</p>'+(!x.billing?button('Editar plano','Plano:'+x.key):'')+button(x.status==='Ativa'?'Suspender acesso':'Reativar acesso','Licença:'+x.key):'<p>Base indisponível</p>')+'</article>').join('')+'</div></section>'
 state.offices=offices
}
function planForm(k,key){
 const x=state.offices.find(o=>o.key===key)
 const status=x.status==='Ativa'?'Suspensa':'Ativa'
 const info='<p>Escritório · '+esc(key)+'</p>'+hiddenField('key',key)+hiddenField('version',x.version)
 const input=k==='Plano'?F('title','Plano','text',x.plan)+F('reais','Mensalidade em reais','text',x.amount?(x.amount/100).toFixed(2):'')+F('date','Vencimento','date',x.date):'<p>Nova situação · '+status+'. Essa alteração controla o acesso ao portal e não cancela cobranças externas.</p>'+hiddenField('status',status)
 form(k,info+input+F('reason','Justificativa para auditoria'),'Confirmar alteração')
}
function signing(x){
 if(x.kind!=='Contratos')return ''
 let out='<p><a href="/contract/'+x.id+'/original">Baixar original para assinatura ↓</a></p>'
 if(x.status==='Assinado')return out+'<p><a href="/contract/'+x.id+'/p7s">Baixar assinatura .p7s ↓</a></p>'
 if(state.staff)return out+button(x.certificate?'Trocar certificado':'Vincular certificado','Certificado:'+x.id)
 return out+(x.certificate?button('Enviar assinatura .p7s','Assinar:'+x.id):'<p>Aguardando vínculo do certificado pelo escritório.</p>')
}
load().catch(()=>app.textContent='Serviço indisponível. Recarregue a página.')
