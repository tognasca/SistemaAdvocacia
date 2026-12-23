const assert=require('node:assert/strict')
const base=process.env.BASE||'http://127.0.0.1:5274'
function session(){
 let cookie=''
 return async (path,fields,status=200)=>{
 const body=new FormData()
 for(let [k,v] of Object.entries(fields||{}))body.set(k,v)
 const res=await fetch(base+'/'+path,{method:fields?'POST':'GET',headers:{Cookie:cookie,'X-Portal':'1'},body:fields?body:undefined})
 if(res.headers.get('set-cookie'))cookie=res.headers.get('set-cookie').split(';')[0]
 const txt=await res.text()
 assert.equal(res.status,status,path+' '+res.status+' '+(res.ok?'':txt.slice(0,120)))
 if(path==='state')return JSON.parse(txt)
 }
}
;(async()=>{
const guest=session(),admin=session(),client=session(),other=session()
assert.equal((await guest('state')).demo,true)
await guest('save',{kind:'Clientes'},401)
await guest('save',{kind:'Contato',title:'Pessoa teste',email:'teste@example.org',phone:'11999999999',consent:'on',body:'Atendimento'})
await admin('login',{email:'admin',password:'Aurora!Demo2027'})
const email='test'+Date.now()+'@demo.test',password='Teste!Cliente2027'
await admin('save',{kind:'Clientes',title:'Teste isolado',email,password})
await client('login',{email,password})
await other('login',{email:'cliente@demo.test',password:'Cliente!Demo2027'})
let n=String(Date.now()).slice(-7),t='20268260100',cnj=n+String(98-Number(BigInt(n+t+'00')%97n)).padStart(2,'0')+t
let proc={kind:'Processos',title:'Teste',owner:email,body:'TJSP',cnj,status:'Pausado'}
await admin('save',{...proc,cnj:'123'},400)
await admin('save',{...proc,Responsável:'Privado'})
assert((await admin('state')).rows.some(x=>x.kind==='Interno'&&x.owner===email))
assert(!(await client('state')).rows.some(x=>x.kind==='Interno'))
await admin('save',proc,409)
const parent=(await client('state')).rows.find(x=>x.key===cnj).id
await admin('save',{kind:'Movimentos',title:'Revisar',parent})
let id=(await admin('state')).rows.find(x=>x.parent===parent).id
assert(!(await client('state')).rows.some(x=>x.id===id))
await admin('save',{kind:'Estado',id,status:'Publicado'})
assert((await client('state')).rows.some(x=>x.id===id))
await admin('save',{kind:'Editar',id,title:'Atualizado',body:'Revisão'})
assert(!(await client('state')).rows.some(x=>x.id===id))
const agenda={kind:'Agenda',owner:email,title:'Reunião',date:new Date(Date.now()+86400000).toISOString()}
await admin('save',agenda)
await admin('save',agenda,409)
await client('save',{kind:'Documentos',parent,file:new File(['%PDF-1.4\n%%EOF'],'teste.pdf')})
const doc=(await client('state')).rows.find(x=>x.kind==='Documentos')
await client('file/'+doc.id)
await other('file/'+doc.id,null,404)
assert(!(await other('state')).rows.some(x=>x.owner===email))
assert(!(await guest('state')).rows.some(x=>x.kind==='Contato'))
await admin('save',{kind:'Financeiro',title:'Honorários',owner:email,amount:'12000',date:'2027-02-23'})
let bill=(await client('state')).rows.find(x=>x.kind==='Financeiro')
assert.equal(bill.amount,'12000')
await admin('save',{kind:'Receber',id:bill.id,amount:'9000'})
await admin('save',{kind:'Receber',id:bill.id,amount:'3001'},400)
await admin('save',{kind:'Receber',id:bill.id,amount:'3000'})
assert.equal((await client('state')).rows.find(x=>x.id===bill.id).status,'Quitado')
await admin('save',{kind:'Contratos',owner:email,title:'Termo de teste',body:'Termo'})
let term=(await admin('state')).rows.find(x=>x.kind==='Contratos'&&x.owner===email)
assert(!(await client('state')).rows.some(x=>x.id===term.id))
await admin('save',{kind:'Estado',id:term.id,status:'Compartilhado'})
await other('save',{kind:'Aceite',id:term.id},404)
await client('save',{kind:'Aceite',id:term.id})
await client('save',{kind:'Avisos',phone:'5511000000000',opt:'on'})
assert.equal((await client('state')).rows.find(x=>x.kind==='Avisos').status,'Autorizado')
await client('save',{kind:'Avisos'})
assert.equal((await client('state')).rows.find(x=>x.kind==='Avisos').body,'')
await client('save',{kind:'Monitoramento'},401)
await admin('save',{kind:'Monitoramento'})
await admin('save',{kind:'Resumo',id,consent:'on'},400)
await client('save',{kind:'Senha',current:password,password:'Nova!Senha2027'})
await client('login',{email,password},401)
await client('login',{email,password:'Nova!Senha2027'})
console.log('PASS avisos, controle de monitoramento, IA desligada e senha')
const account=(await admin('state')).rows.find(x=>x.kind==='Clientes'&&x.key===email)
await admin('save',{kind:'Estado',id:account.id,status:'Bloqueado'})
assert.equal((await client('state')).user,null)
console.log('PASS financeiro, contratos e revogação')
console.log('PASS API: contato, autenticação, CNJ, duplicidade, revisão, documentos e isolamento')
const {chromium}=require(process.env.PLAYWRIGHT||'playwright')
const browser=await chromium.launch({channel:'chrome',headless:true,args:['--disable-gpu']})
try{
for(const width of [390,1366]){
const p=await browser.newPage({viewport:{width,height:850}})
p.setDefaultTimeout(9000)
await p.goto(base)
await p.locator('.hero').waitFor()
assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth))
await p.locator('.outline').click()
await p.fill('[name=email]','admin')
await p.fill('[name=password]','Aurora!Demo2027')
await p.click('form button')
await p.locator('.panel').waitFor()
await p.click('[data-act="tab:Processos"]')
await p.locator('article').first().waitFor()
assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth))
for(const t of ['Financeiro','Contratos','Integrações','Equipe']){
await p.click('[data-act="tab:'+t+'"]')
assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth))
}
console.log('PASS Chrome',width)
await p.close()
}
}finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
