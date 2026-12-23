const stages=['Pendente','Em andamento','Em revisão','Concluída']
const priorities=['Normal','Alta','Urgente']
const operators=()=>[['admin','Gestão'],...rows('Colaboradores').filter(c=>c.status==='Ativo').map(c=>[c.key,c.title+' · '+c.key])]
const workerName=email=>operators().find(([key])=>key===email)?.[1]||email
const dayBR=()=>new Intl.DateTimeFormat('sv-SE',{timeZone:'America/Sao_Paulo'}).format(new Date())
const shortDay=day=>day.slice(0,10).split('-').reverse().join('/')
const delayed=x=>x.status!=='Concluída'&&Date.parse(x.date+'-03:00')<Date.now()
const referenced=id=>state.rows.find(x=>x.id===id)
const hiddenField=(name,value)=>'<input type="hidden" name="'+name+'" value="'+esc(value)+'">'
const duration=n=>Math.floor(n/60)+'h '+String(n%60).padStart(2,'0')+'min'
function workForm(k,x){
 const target=x?hiddenField('id',x.id)+hiddenField('version',x.version):''
 const proc=parent?hiddenField('parent',parent):F('parent','Processo',[['','Sem vínculo'],...rows('Processos').map(p=>[p.id,p.title+' · '+p.key])],'',true)
 const assignment=()=>F('owner','Responsável',operators(),x?.kind==='Tarefas'?x.owner:'admin')+F('priority','Prioridade',priorities,x?.priority||'Normal')+F('date','Entrega · horário de Brasília','datetime-local',x?.kind==='Tarefas'?x.date:'')
 switch(k){
 case 'Colaboradores':form(k,'<p>Acesso restrito às tarefas atribuídas e aos próprios apontamentos. O perfil não aparece no site.</p>'+F('title','Nome')+F('email','E-mail','email')+F('password','Senha inicial · 12 caracteres ou mais','password'));break
 case 'Tarefas':form(k,(x?hiddenField('source',x.id)+'<p>Origem · '+esc(x.title)+'</p>':proc)+F('title','Tarefa','text',x?.title||'')+assignment()+F('body','Instruções ao responsável','area','',true));break
 case 'Mover':form(k,target+F('status','Etapa',state.staff?stages:stages.slice(0,3),x.status));break
 case 'Delegar':form(k,target+assignment());break
 case 'Gerar prazo':form(k,hiddenField('source',x.id)+'<p>Confirme a data com o profissional responsável. O prazo será registrado para revisão.</p>'+F('title','Providência','text',x.title)+F('date','Prazo · horário de Brasília','datetime-local')+F('body','Critério e observações','area'));break
 case 'Horas':form(k,target+'<p>'+esc(x.title)+'</p>'+F('date','Dia trabalhado','date',dayBR())+F('minutes','Duração em minutos','number')+F('body','Trabalho realizado','area'));break
 case 'Despesas':form(k,proc+F('title','Despesa')+F('reais','Valor (R$)')+F('date','Vencimento','date')+F('body','Fornecedor, categoria e observações','area','',true));break
 case 'Baixa':form(k,target+F('status','Situação',['Paga','Cancelada'])+F('date','Data da baixa','date',dayBR()));break
 default:return false
 }
 return true
}
function taskButtons(x){
 if(x.kind==='Tarefas')return (state.staff||x.status!=='Concluída'?button('Mover','Mover:'+x.id):'')+button('Registrar horas','Horas:'+x.id)+(state.staff?button('Delegar','Delegar:'+x.id):'')
 if(x.kind==='Horas')return '<p>'+duration(x.minutes)+'</p>'
 if(!state.staff)return ''
 if(x.kind==='Despesas')return x.status==='Em aberto'?button('Dar baixa','Baixa:'+x.id):'<p>Baixa · '+esc(shortDay(x.settled))+'</p>'
 if(['Prazos','Publicações','Movimentos'].includes(x.kind)){
 const related=state.rows.filter(y=>y.source===x.id).map(y=>y.kind+' · '+y.status)
 return '<p>'+esc(related.join('\n'))+'</p>'+button('Criar tarefa','Tarefas:'+x.id)+(x.kind!=='Prazos'?button('Criar prazo','Gerar prazo:'+x.id):'')
 }
 return ''
}
function taskCard(x){
 let hours=rows('Horas').filter(y=>y.source===x.id).reduce((sum,y)=>sum+y.minutes,0)
 let source=referenced(x.source),proc=referenced(x.parent)
 return '<article class="task '+(delayed(x)?'late':'')+'"><small>'+esc(x.priority)+(delayed(x)?' · ATRASADA':'')+'</small><h3>'+esc(x.title)+'</h3><time>'+esc(shortDay(x.date)+' · '+x.date.slice(11,16))+'</time><p>'+esc([workerName(x.owner),proc?.title,source?.title,x.body,hours?duration(hours):''].filter(Boolean).join('\n'))+'</p>'+taskButtons(x)+'</article>'
}
function board(){
 return '<div class="controls">'+(state.staff?button('Nova tarefa','Tarefas','gold')+F('assigned','Responsável',[['','Todos'],...operators()],'',true):'')+F('when','Período',['Todos','Atrasadas','Hoje','Próximos 7 dias'])+'<label>Pesquisar<input id="taskSearch" type="search"></label></div><div id="lanes" class="lanes"></div>'
}
function drawBoard(){
 const q=$('#taskSearch').value.trim().toLowerCase(),assigned=$('[name=assigned]')?.value,period=$('[name=when]').value
 const items=rows('Tarefas').filter(x=>!assigned||x.owner===assigned).filter(x=>[x.title,x.body,x.owner,referenced(x.parent)?.title].join(' ').toLowerCase().includes(q)).filter(x=>{
 if(period==='Todos')return true
 if(period==='Atrasadas')return delayed(x)
 if(period==='Hoje')return x.date.startsWith(dayBR())
 const diff=Date.parse(x.date+'-03:00')-Date.now()
 return diff>=0&&diff<=604800000
 }).sort((a,b)=>a.date.localeCompare(b.date))
 $('#lanes').innerHTML=stages.map(stage=>{
 const group=items.filter(x=>x.status===stage)
 return '<section><h3>'+stage+' · '+group.length+'</h3>'+group.map(taskCard).join('')+(group.length?'':'<p>Sem tarefas</p>')+'</section>'
 }).join('')
}
const reportKinds=['Tarefas','Horas','Prazos','Agenda','Publicações','Financeiro','Pagamentos','Despesas']
function reports(){
 return '<div class="controls">'+F('category','Relatório',reportKinds)+F('start','De','date','',true)+F('end','Até','date','',true)+F('ownerFilter','Responsável ou cliente',[['','Todos'],...Array.from(new Set(state.rows.filter(x=>reportKinds.includes(x.kind)&&x.owner).map(x=>x.owner))).sort()],'',true)+button('Exportar CSV','downloadReport','gold')+'</div><div id="report"></div>'
}
function reportData(){
 const get=n=>$('[name='+n+']').value
 const category=get('category'),start=get('start'),end=get('end'),owner=get('ownerFilter')
 const day=x=>x.date?x.date.slice(0,10):new Intl.DateTimeFormat('sv-SE',{timeZone:'America/Sao_Paulo'}).format(new Date(x.created))
 const list=rows(category).filter(x=>(!owner||x.owner===owner)&&(!start||day(x)>=start)&&(!end||day(x)<=end)).sort((a,b)=>day(a).localeCompare(day(b)))
 const financial=['Financeiro','Pagamentos','Despesas'].includes(category)
 const header=['Data','Descrição','Responsável ou cliente','Processo','Situação',...(financial?['Valor']:category==='Horas'?['Minutos','Serviço']:[])]
 const data=list.map(x=>{
 const ref=referenced(x.parent),proc=ref?.kind==='Processos'?ref:referenced(ref?.parent)
 return [shortDay(day(x)),x.title,x.owner,proc?.key||'',x.status,...(financial?[money(x.amount)]:category==='Horas'?[x.minutes,x.body]:[])]
 })
 const total=category==='Horas'?duration(list.reduce((n,x)=>n+x.minutes,0)):financial?money(list.filter(x=>x.status!=='Cancelada').reduce((n,x)=>n+Number(x.amount),0)):''
 return {category,table:[header,...data],summary:list.length+' registro(s)'+(total?' · '+total:'')}
}
function drawReport(){
 const {table,summary}=reportData()
 $('#report').innerHTML='<h3>'+esc(summary)+'</h3><p>Filtro por vencimento ou data da atividade. Pagamentos usam a data do lançamento. Despesas canceladas não entram no total.</p><div class="tablewrap"><table>'+table.map((r,i)=>'<tr>'+r.map(cell=>i?'<td>'+esc(cell)+'</td>':'<th>'+esc(cell)+'</th>').join('')+'</tr>').join('')+'</table></div>'
}
function downloadReport(){
 const {category,table}=reportData()
 const csv=table.map(r=>r.map(c=>{
 const text=String(c).replace(/[\r\n]+/g,' ')
 return '"'+(/^\s*[=+@-]/.test(text)?"'":'')+text.replaceAll('"','""')+'"'
 }).join(';')).join('\r\n')
 const link=document.createElement('a')
 link.href=URL.createObjectURL(new Blob(['\uFEFF',csv],{type:'text/csv;charset=utf-8'}))
 link.download=category+'-'+dayBR()+'.csv'
 link.click()
 setTimeout(()=>URL.revokeObjectURL(link.href),10000)
}
function cash(){
 const income=rows('Pagamentos').reduce((sum,x)=>sum+Number(x.amount),0)
 const expenses=status=>rows('Despesas').filter(x=>x.status===status).reduce((sum,x)=>sum+Number(x.amount),0)
 return '<div class="stats">'+[['Despesas pagas',expenses('Paga')],['A pagar',expenses('Em aberto')],['Saldo dos lançamentos',income-expenses('Paga')]].map(([name,value])=>'<div><small>'+name+'</small><h3>'+money(value)+'</h3></div>').join('')+'</div>'
}
