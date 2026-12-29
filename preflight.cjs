// Node 24. Leitura local, sem transmissão de credenciais.
const fs = require('node:fs')
const {parseEnv} = require('node:util')
const {spawnSync} = require('node:child_process')
const path = require('node:path')
const assert = require('node:assert/strict')

function inspect(env, office) {
  const errors = []
  const has = key => Boolean(env[key]?.trim())
  const requireKeys = keys => keys.filter(k=>!has(k)).forEach(k=>errors.push(k+' ausente'))
  const group = (keys, enabled=false) => {
    if (enabled || keys.some(has)) requireKeys(keys)
  }
  requireKeys(['ADMIN_PASSWORD','PG_PASSWORD'])
  if (env.OFFICE !== office) errors.push('OFFICE divergente')
  if (has('ADMIN_PASSWORD') && (env.ADMIN_PASSWORD.length<12 || env.ADMIN_PASSWORD==='Aurora!Demo2027')) errors.push('ADMIN_PASSWORD inválida')
  if (has('PG_PASSWORD') && /[;\r\n]/.test(env.PG_PASSWORD)) errors.push('PG_PASSWORD incompatível com a conexão')
  for (const key of ['SMTP_PORT','WEB_PORT','CLAM_PORT']) if(has(key)&&(!/^\d+$/.test(env[key])||+env[key]<1||+env[key]>65535))errors.push(key+' inválida')
  if(has('SYNC_MINUTES')&&!['0','30','60','360','720','1440'].includes(env.SYNC_MINUTES))errors.push('SYNC_MINUTES inválido')
  for(const key of ['AI_ENABLED','EMAIL_MFA'])if(has(key)&&!/^true$|^false$/i.test(env[key]))errors.push(key+' inválido')
  const mfa = /^true$/i.test(env.EMAIL_MFA)
  if(mfa)requireKeys(['ADMIN_EMAIL'])
  group(['SMTP_HOST','SMTP_USER','SMTP_PASSWORD','SMTP_FROM'],mfa)
  group(['WA_TOKEN','WA_VERSION','WA_PHONE_ID','WA_TEMPLATE'])
  group(['CODILO_KEY','CODILO_URL'])
  group(['MP_ACCESS_TOKEN','MP_BACK_URL','MP_WEBHOOK_SECRET'])
  group(['CENTRAL_PASSWORD','CENTRAL_EMAIL'],has('CENTRAL_OFFICES'))
  if(has('CENTRAL_PASSWORD')&&(!mfa||env.CENTRAL_PASSWORD.length<16||env.CENTRAL_PASSWORD===env.ADMIN_PASSWORD))errors.push('Central exige MFA e senha exclusiva de no mínimo 16 caracteres')
  if(has('CENTRAL_OFFICES')){
    try{
      const offices=JSON.parse(env.CENTRAL_OFFICES)
      if(!offices||typeof offices!=='object'||Array.isArray(offices)||Object.entries(offices).some(([name,connection])=>name===office||!/^[a-z][a-z0-9-]{1,40}$/.test(name)||typeof connection!=='string'||!connection))throw Error()
    }catch{errors.push('CENTRAL_OFFICES inválido')}
  }
  if(/^true$/i.test(env.AI_ENABLED))requireKeys(['OPENAI_API_KEY'])
  for(const key of ['MP_BACK_URL','CODILO_URL'])if(has(key)&&(!URL.canParse(env[key])||new URL(env[key]).protocol!=='https:'))errors.push(key+' exige HTTPS')
  if(has('CODILO_URL')&&!env.CODILO_URL.includes('{cnj}'))errors.push('CODILO_URL sem marcador {cnj}')
  return errors
}
const office = process.argv[2]
if(office==='--test'){
  const sample={OFFICE:'demo',PG_PASSWORD:'teste',ADMIN_PASSWORD:'teste-apenas-local'}
  assert.deepEqual(inspect(sample,'demo'),[])
  for(const [input,missing] of [[{EMAIL_MFA:'true'},'ADMIN_EMAIL'],[{MP_ACCESS_TOKEN:'teste'},'MP_BACK_URL'],[{WA_TOKEN:'teste'},'WA_VERSION'],[{AI_ENABLED:'true'},'OPENAI_API_KEY'],[{WEB_PORT:'65536'},'WEB_PORT'],[{OFFICE:'outra'},'OFFICE'],[{CENTRAL_PASSWORD:'teste'},'Central'],[{CENTRAL_OFFICES:'[]'},'CENTRAL_OFFICES'],[{MP_ACCESS_TOKEN:'x',MP_BACK_URL:'https://example.org'},'MP_WEBHOOK_SECRET']]){
    assert(inspect({...sample,...input},'demo').some(m=>m.startsWith(missing)))
  }
  console.log('PASS configuração básica e nove cenários inválidos')
}else{
  if(!/^[a-z][a-z0-9-]{1,40}$/.test(office||'')||office==='example')throw Error('Use node preflight.cjs nome-do-escritorio')
  const filename=path.join(__dirname,'.env.'+office)
  const errors=[]
  if(!fs.existsSync(filename))errors.push('Arquivo .env do escritório ausente')
  else{
    try{
      const env=parseEnv(fs.readFileSync(filename,'utf8'))
      errors.push(...inspect(env,office))
      for(const key of ['DATAJUD_KEY','ESCAVADOR_KEY','CODILO_KEY','SMTP_HOST','WA_TOKEN','OPENAI_API_KEY','MP_ACCESS_TOKEN','TUNNEL_TOKEN']){
        console.log(key,env[key]?.trim()?'presente':'não configurado')
      }
    }catch{errors.push('Não foi possível ler a configuração')}
  }
  const docker=(...args)=>spawnSync('docker',args,{cwd:__dirname,timeout:20000,stdio:'ignore',windowsHide:true}).status===0
  if(!docker('info'))errors.push('Docker indisponível ou sem acesso')
  if(fs.existsSync(filename)&&!docker('compose','--env-file',filename,'config','-q'))errors.push('Compose indisponível ou configuração inválida')
  for(const message of errors)console.error(message)
  if(errors.length)process.exitCode=1
  else console.log('Pré-requisitos locais verificados. Integrações e implantação ainda exigem homologação.')
}
