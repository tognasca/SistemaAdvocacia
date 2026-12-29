const { spawn }=require('node:child_process')
const assert=require('node:assert/strict')
const { setTimeout: pause }=require('node:timers/promises')
if(!process.env.DB || process.env.ASPNETCORE_ENVIRONMENT!=='Development')throw Error('Use uma base de testes em Development.')
const base=process.env.BASE||'http://127.0.0.1:5274'
const second='http://127.0.0.1:5398'
const worker=spawn('dotnet',['bin/Release/net10.0/Advocacia.dll'],{
 env:{...process.env,CENTRAL_PASSWORD:'',CENTRAL_OFFICES:'',OFFICE:'isolated-test',ASPNETCORE_URLS:second},stdio:['ignore','ignore','inherit'],windowsHide:true})
async function request(host,route,cookie='',data,status=200){
 const body=data?new FormData():null
 if(data)for(const [k,v] of Object.entries(data))body.set(k,v)
 const res=await fetch(host+'/'+route,{method:data?'POST':'GET',headers:{cookie,'X-Portal':'1'},body})
 assert.equal(res.status,status,route+' · '+res.status)
 if(route==='state'||route==='central'&&!data&&status===200)return await res.json()
 if(route==='login')return res.headers.get('set-cookie').split(';')[0]
}
;(async()=>{
 try{
 let ready=false
 for(let i=0;i<60;i++){
 try{if((await fetch(second+'/health')).ok){ready=true;break}}catch{}
 await pause(600)
 }
 assert(ready)
 const login={email:'admin',password:'Aurora!Demo2027'}
 const a=await request(base,'login','',login)
 const b=await request(second,'login','',login)
 const other=await request(second,'state',b)
 assert.equal(other.office,'isolated-test')
 const source=await request(base,'state',a)
 assert.notEqual(source.office,other.office)
 const firstIds=new Set(source.rows.map(x=>x.id))
 assert(!other.rows.some(x=>firstIds.has(x.id)))
 assert.equal((await request(second,'state',a.replace(/^adv_[^=]+=/,'adv_isolated-test='))).user,null)
 const doc=source.rows.find(x=>x.kind==='Documentos')
 if(doc)await request(second,'file/'+doc.id,b,null,404)
 const proc=source.rows.find(x=>x.kind==='Processos')
 await request(second,'save',b,{kind:'Estado',status:'Pausado',id:proc.id},404)
 const name='mesmo-'+Date.now()+'@demo.test'
 const test={kind:'Clientes',email:name,title:'Isolamento',password:'DemoLocal!2027'}
 await request(base,'save',a,test)
 await request(second,'save',b,test)
 const find=state=>state.rows.find(x=>x.key===name).id
 assert.notEqual(find(await request(base,'state',a)),find(await request(second,'state',b)))
 if(process.env.CENTRAL_PASSWORD){
 const root=await request(base,'login','',{email:'central',password:process.env.CENTRAL_PASSWORD})
 const current=async()=> (await request(base,'central',root)).find(x=>x.key==='isolated-test')
 const target=await current()
 assert(target.available)
 const change={kind:'Plano',key:target.key,version:target.version,reason:'Teste isolado',title:'Teste',amount:14990,date:'2027-06-30'}
 await request(base,'central',root,change)
 await request(base,'central',root,change,409)
 assert.equal((await current()).amount,'14990')
 try{
 await request(base,'central',root,{...change,kind:'Licença',version:(await current()).version,status:'Suspensa'})
 assert((await request(second,'state',b)).suspended)
 await request(second,'save',b,test,403)
 }finally{await request(base,'central',root,{...change,kind:'Licença',version:(await current()).version,status:'Ativa'})}
 assert(!(await request(second,'state',b)).suspended)
 console.log('PASS plano, conflito de versão e suspensão/reativação controlada')
 }
 console.log('PASS dois escritórios · sessões, cadastros, consulta, alteração e anexos')
 }finally{worker.kill()}
})().catch(err=>{console.error(err);process.exitCode=1})
