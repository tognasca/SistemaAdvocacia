using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

if(args is ["--test-release"]){await ReleaseChecks.Run();return;}
if(args is ["--test-judicial"]){await JudicialChecks.Run();return;}
if(args is ["--test-recovery"]){await Recovery.Verify();return;}
if(args is ["--test-billing"]){await BillingChecks.Run();return;}
if(args is ["--check"]){
 using var probe=new HttpClient{Timeout=TimeSpan.FromSeconds(8)};
 try{using var result=await probe.GetAsync("http://127.0.0.1:8080/health");Environment.ExitCode=result.IsSuccessStatusCode?0:1;}
 catch{Environment.ExitCode=1;}
 return;
}
var b=WebApplication.CreateBuilder(args);
var demo=b.Environment.IsDevelopment();
if(demo)b.Logging.ClearProviders().AddSimpleConsole();
if(demo)b.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
var cfg=b.Configuration;
var site=cfg["OFFICE"]??"aurora";
var admin=cfg["ADMIN_PASSWORD"]??(demo?"Aurora!Demo2027":throw new Exception("ADMIN_PASSWORD"));
if(!demo&&admin=="Aurora!Demo2027")throw new InvalidOperationException("Substitua a senha de demonstração.");
if(cfg.GetValue<bool>("EMAIL_MFA")&&(!System.Net.Mail.MailAddress.TryCreate(cfg["ADMIN_EMAIL"],out _)||string.IsNullOrWhiteSpace(cfg["SMTP_HOST"])||!System.Net.Mail.MailAddress.TryCreate(cfg["SMTP_FROM"],out _)))throw new InvalidOperationException("Configure SMTP_HOST, SMTP_FROM e ADMIN_EMAIL antes de ativar EMAIL_MFA.");
if(admin.Length<12)throw new Exception("Senha curta");
Office.Local=demo&&cfg["DB"]==null;
b.Services.AddDbContext<Office>(o=>o.UseNpgsql(cfg["DB"]??(Office.Local?"Host=localhost":throw new Exception("DB"))));
b.Services.AddAuthentication("portal").AddCookie("portal",o=>{
 o.Cookie.Name="adv_"+site;o.Cookie.SameSite=SameSiteMode.Strict;
 o.Cookie.SecurePolicy=demo?CookieSecurePolicy.SameAsRequest:CookieSecurePolicy.Always;
 o.ExpireTimeSpan=TimeSpan.FromHours(2);
 o.Events.OnRedirectToLogin=c=>{c.Response.StatusCode=401;return Task.CompletedTask;};
});
b.Services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.AddPolicy("form",c=>RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"-",_=>new(){PermitLimit=demo?120:30,Window=TimeSpan.FromMinutes(1)}));});
b.Services.AddHttpClient<Judicial>(c=>c.Timeout=TimeSpan.FromSeconds(20));
b.Services.AddHostedService<MonitorJud>();
b.Services.AddSingleton<Challenge>();
b.Services.AddSingleton<Recovery>();
b.Services.AddHttpClient("meta",h=>h.Timeout=TimeSpan.FromSeconds(20)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
b.Services.AddHostedService<Delivery>();
b.Services.AddHttpClient<Settlement>(h=>h.Timeout=TimeSpan.FromSeconds(20)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
b.Services.AddHostedService<SettlementJob>();
b.Services.AddHttpClient<Billing>(h=>h.Timeout=TimeSpan.FromSeconds(20)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
b.Services.AddHttpClient<External>(h=>{h.Timeout=TimeSpan.FromSeconds(35);h.MaxResponseContentBufferSize=8000000;}).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
b.WebHost.ConfigureKestrel(k=>k.Limits.MaxRequestBodySize=6500000);
var app=b.Build();
var hash=new PasswordHasher<string>();
var registry=new Registry(cfg,site,demo);
var centralHash=registry.Enabled?hash.HashPassword("central",cfg["CENTRAL_PASSWORD"]!):null;
var adminHash=hash.HashPassword("admin",admin);
using(var scope=app.Services.CreateScope()){
 var db=scope.ServiceProvider.GetRequiredService<Office>();
 if(!Office.Local)db.Database.Migrate();
 if(demo&&!db.Rows.Any(x=>x.Site==site)){
 var proc=new Item{Site=site,Kind="Processos",Owner="cliente@demo.test",Title="Revisão de contrato",Key="0000001"+(98-decimal.Parse("00000012026826010000")%97).ToString("00")+"20268260100",Body="TJSP",Status="Em análise"};
 db.Seed(proc,new Item{Site=site,Kind="Clientes",Key=proc.Owner,Title="Marina Alves",Secret=hash.HashPassword(proc.Owner,"Cliente!Demo2027")},
 new Item{Site=site,Kind="Movimentos",Parent=proc.Id,Owner=proc.Owner,Title="Documentos recebidos",Body="A equipe vai revisar o contrato e entrar em contato.",Status="Publicado"},
 new Item{Site=site,Kind="Agenda",Owner=proc.Owner,Title="Reunião de acompanhamento",Date=DateTime.Today.AddDays(4).ToString("yyyy-MM-dd")+"T14:00",Status="Confirmado"});
 await db.Commit();
 }
}
app.Use(async(c,next)=>{
 var h=c.Response.Headers;
 h["Content-Security-Policy"]="default-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
 h["X-Content-Type-Options"]="nosniff";h["Cache-Control"]="no-store";h["Referrer-Policy"]="no-referrer";
 if(c.Request.Method=="POST"&&c.Request.Path!="/hooks/mercadopago"&&c.Request.Headers["X-Portal"]!="1"){c.Response.StatusCode=403;return;}
 try{await next();}catch(DbUpdateConcurrencyException)when(!c.Response.HasStarted){c.Response.StatusCode=409;await c.Response.WriteAsJsonAsync("Registro alterado. Recarregue.");}
});
var gate=new SemaphoreSlim(1);
if(Office.Local)app.Use(async(c,next)=>{await gate.WaitAsync();try{await next();}finally{gate.Release();}});
app.UseDefaultFiles();app.UseStaticFiles();app.UseAuthentication();app.UseRateLimiter();
app.Use(async(c,next)=>{
 if(c.User.IsInRole("central")&&(!registry.Enabled||!c.User.HasClaim("site",site)||c.Request.Path.Value is not ("/state" or "/central" or "/logout"))){
 c.Response.StatusCode=403;return;
 }
 if(c.Request.Path.Value is "/state" or "/save" or "/signature" or "/recover"||c.Request.Path.StartsWithSegments("/file")||c.Request.Path.StartsWithSegments("/contract")){
 var check=c.RequestServices.GetRequiredService<Office>();
 if(!c.User.IsInRole("central")&&check.Rows.Any(x=>x.Site==site&&x.Kind=="Licença"&&x.Status=="Suspensa")){
 if(c.Request.Path=="/state"){c.User=new ClaimsPrincipal();c.Items["suspended"]=true;}
 else{c.Response.StatusCode=403;return;}
 }}
 if(c.User.IsInRole("cliente")||c.User.IsInRole("operador")){
 var roleKind=c.User.IsInRole("operador")?"Colaboradores":"Clientes";
 var db=c.RequestServices.GetRequiredService<Office>();
 var key=c.User.Identity!.Name;var stamp=c.User.FindFirst("stamp")?.Value??"";
 if(!db.Rows.Any(x=>x.Site==site&&x.Kind==roleKind&&x.Key==key&&x.Status!="Bloqueado"&&x.Date==stamp)){
 await c.SignOutAsync("portal");c.User=new ClaimsPrincipal();
 }}
 await next();
});
IQueryable<Item> Rows(Office d)=>d.Rows.Where(x=>x.Site==site);
Guid[] Granted(Office d,string? user){
 var now=DateTime.UtcNow;
 var ids=Rows(d).Where(x=>x.Kind=="Permissões"&&x.Owner==user&&x.Status=="Ativa"&&x.Parent!=null).Select(x=>new{x.Parent,x.Date}).ToList()
 .Where(x=>DateTimeOffset.TryParse(x.Date,out var limit)&&limit.UtcDateTime>now).Select(x=>x.Parent!.Value).ToArray();
 return Rows(d).Where(x=>x.Kind=="Processos"&&ids.Contains(x.Id)&&x.Status!="Sigiloso").Select(x=>x.Id).ToArray();
}
bool Staff(HttpContext c)=>c.User.IsInRole("admin")&&c.User.HasClaim("site",site);
string? Who(HttpContext c)=>c.User.HasClaim("site",site)?c.User.Identity?.Name:null;
void Audit(Office d,string actor,string action)=>d.Add(new Item{Site=site,Kind="Auditoria",Title=action,Body=actor});
registry.Map(app,site);
Signatures.Map(app,site);
app.MapPost("/hooks/mercadopago",Settlement.Notify);
app.MapGet("/health",(Office d)=>Office.Local||d.Database.CanConnect()?Results.Ok():Results.StatusCode(503));
app.MapPost("/recover",(HttpContext c,Office db,Recovery recovery)=>Recovery.Handle(c,db,recovery,cfg,hash)).RequireRateLimiting("form");
app.MapPost("/login",async Task<IResult>(HttpContext c,Office d,Challenge challenge)=>{
 var f=await c.Request.ReadFormAsync();var name=f["email"].ToString().Trim().ToLowerInvariant();
 var credential=name=="admin"?null:Rows(d).SingleOrDefault(x=>(x.Kind=="Clientes"||x.Kind=="Colaboradores")&&x.Key==name&&x.Status!="Bloqueado");
 var pass=name=="central"?centralHash:name=="admin"?adminHash:credential?.Secret;
 if(hash.VerifyHashedPassword(name,pass??adminHash,f["password"].ToString())==PasswordVerificationResult.Failed||pass==null)return Results.Unauthorized();
 if(cfg.GetValue<bool>("EMAIL_MFA")){
 try{if(!await challenge.Check(name=="central"?cfg["CENTRAL_EMAIL"]!:name=="admin"?cfg["ADMIN_EMAIL"]!:name,f["code"].ToString()))return Results.BadRequest("Confira o código enviado por e-mail. Validade de cinco minutos.");}
 catch{return Results.BadRequest("Falha no envio do código. Verifique o SMTP.");}}
 var stamp=credential?.Date??"";
 Audit(d,name,"Entrada");await d.Commit();
 await c.SignInAsync("portal",new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.Name,name),new(ClaimTypes.Role,name=="central"?"central":name=="admin"?"admin":credential?.Kind=="Colaboradores"?"operador":"cliente"),new("site",site),new("stamp",stamp)],"portal")));
 return Results.Ok();
}).RequireRateLimiting("form");
app.MapPost("/logout",(HttpContext c)=>c.SignOutAsync("portal"));
app.MapGet("/state",(HttpContext c,Office d)=>{
 var user=Who(c);var staff=Staff(c);
 var worker=c.User.IsInRole("operador")&&user!=null;
 var grants=worker?Granted(d,user):Array.Empty<Guid>();
 var rows=Rows(d).Where(x=>staff||worker&&x.Kind=="Documentos"&&x.Parent.HasValue&&grants.Contains(x.Parent.Value)||worker&&x.Owner==user&&(x.Kind=="Tarefas"||x.Kind=="Horas")||x.Kind=="Site"||(x.Kind=="Artigos"||x.Kind=="Equipe")&&x.Status=="Publicado"||
 !worker&&user!=null&&x.Owner==user&&(x.Kind=="Privacidade"||x.Kind=="Avisos"||x.Kind=="Contratos"&&(x.Status=="Compartilhado"||x.Status=="Leitura confirmada"||x.Status=="Assinado")||x.Kind=="Financeiro"||x.Kind=="Pagamentos"||x.Kind=="Processos"||x.Kind=="Documentos"||x.Kind=="Agenda"||x.Kind=="Mensagens"||x.Kind=="Movimentos"&&x.Status=="Publicado"))
 .OrderByDescending(x=>x.Created).Select(x=>new{x.Id,x.Kind,x.Title,x.Body,x.Status,x.Date,x.Owner,x.Parent,x.Created,x.Priority,x.Version,x.Minutes,x.Source,x.Settled,certificate=x.Kind=="Contratos"&&x.Secret!="",amount=x.Kind=="Parcelas"||x.Kind=="Despesas"||x.Kind=="Financeiro"||x.Kind=="Pagamentos"||x.Kind=="Assinatura"?x.Secret:"",key=x.Kind=="Processos"||x.Kind=="Clientes"||x.Kind=="Colaboradores"?x.Key:""}).ToList();
 return new{central=c.User.IsInRole("central"),suspended=c.Items.ContainsKey("suspended"),user,staff,worker,rows,demo,recovery=Recovery.Enabled(cfg),mfa=cfg.GetValue<bool>("EMAIL_MFA"),office=staff?site:null,integrations=staff?new Dictionary<string,bool>{
 ["ClamAV"]=!string.IsNullOrWhiteSpace(cfg["CLAM_HOST"]),["Webhook MP"]=!string.IsNullOrWhiteSpace(cfg["MP_WEBHOOK_SECRET"]),["Mercado Pago"]=Billing.Ready(cfg),["WhatsApp"]=Delivery.Meta(cfg),["DataJud"]=!string.IsNullOrWhiteSpace(cfg["DATAJUD_KEY"]),["DJEN"]=true,["Escavador"]=!string.IsNullOrEmpty(cfg["ESCAVADOR_KEY"]),["Codilo"]=!string.IsNullOrEmpty(cfg["CODILO_KEY"])&&!string.IsNullOrEmpty(cfg["CODILO_URL"]),
 ["OpenAI"]=cfg.GetValue<bool>("AI_ENABLED")&&!string.IsNullOrEmpty(cfg["OPENAI_API_KEY"]),["SMTP"]=!string.IsNullOrEmpty(cfg["SMTP_HOST"]),["PostgreSQL"]=!Office.Local}:null,jud=staff&&!string.IsNullOrWhiteSpace(cfg["DATAJUD_KEY"]),interval=MonitorJud.Interval(cfg)};
});
app.MapGet("/file/{id:guid}",async Task<IResult>(Guid id,HttpContext c,Office d)=>{
 var user=Who(c);var staff=Staff(c);
 if(user==null)return Results.Unauthorized();
 var isWorker=c.User.IsInRole("operador");
 var grants=isWorker?Granted(d,user):Array.Empty<Guid>();
 if(isWorker&&grants.Length==0)return Results.Unauthorized();
 var doc=Rows(d).SingleOrDefault(x=>x.Id==id&&x.Kind=="Documentos"&&(staff||!isWorker&&x.Owner==user||isWorker&&x.Parent.HasValue&&grants.Contains(x.Parent.Value)));
 if(doc?.Bytes==null)return Results.NotFound();
 if(!await FilesGuard.Clean(doc.Bytes,cfg,demo))return Results.StatusCode(503);
 Audit(d,user,"Download "+id);await d.Commit();
 return Results.File(doc.Bytes,"application/octet-stream",doc.Title);
});

app.MapPost("/save",async Task<IResult>(HttpContext c,Office d,Judicial jud,External external)=>{
 var f=await c.Request.ReadFormAsync();
 string V(string k)=>f[k].ToString().Trim();
 var kind=V("kind");var user=Who(c);var staff=Staff(c);
 var worker=c.User.IsInRole("operador")&&user!=null;
 if(kind is "Permissões" or "Revogar" or "Privacidade"){
 if(kind=="Privacidade"){
 if(user==null||staff||worker)return Results.Unauthorized();
 if(V("title") is not ("Acesso" or "Correção" or "Exclusão" or "Revogação")||V("body").Length is <1 or >1500)return Results.BadRequest("Confira o pedido.");
 var ticket=new Item{Site=site,Kind=kind,Title=V("title"),Body=V("body"),Owner=user,Status="Recebida"};
 d.Add(ticket);Audit(d,user,"Solicitação de privacidade "+ticket.Id);
 }else{
 if(!staff)return Results.Unauthorized();
 if(!Guid.TryParse(V("id"),out var targetId))return Results.BadRequest();
 if(kind=="Revogar"){
 var grant=Rows(d).SingleOrDefault(x=>x.Id==targetId&&x.Kind=="Permissões");
 if(grant==null)return Results.NotFound();
 grant.Status="Revogada";Audit(d,user!,"Revogação "+targetId);
 }else{
 var recipient=V("owner");
 var proc=Rows(d).SingleOrDefault(x=>x.Kind=="Processos"&&x.Id==targetId&&x.Status!="Sigiloso");
 if(proc==null||!Rows(d).Any(x=>x.Kind=="Colaboradores"&&x.Status=="Ativo"&&x.Key==recipient))return Results.BadRequest("Processo ou colaborador indisponível.");
 if(!int.TryParse(V("days"),out int days)||days is <1 or >30||V("body").Length is <5 or >350)return Results.BadRequest("Informe a duração e o motivo.");
 var key=targetId+"/"+recipient;
 var grant=Rows(d).SingleOrDefault(x=>x.Kind=="Permissões"&&x.Key==key);
 if(grant==null){grant=new Item{Site=site,Kind=kind,Key=key,Parent=targetId,Owner=recipient,Title="Documentos · "+proc.Title};d.Add(grant);}
 grant.Date=DateTime.UtcNow.AddDays(days).ToString("O");grant.Body=V("body");grant.Status="Ativa";
 Audit(d,user!,"Acesso a documentos "+targetId+" · "+recipient+" · "+days+" dias");
 }}
 await d.Commit();return Results.Ok();
 }
 if(kind is "Checkout" or "Conciliar"){
 if(!staff)return Results.Unauthorized();
 return await c.RequestServices.GetRequiredService<Billing>().Handle(d,site,f);
 }
 if(WorkBoard.Kinds.Contains(kind)){
 if(!worker&&!staff)return Results.Unauthorized();
 if(f.Any(pair=>pair.Value.ToString().Length>6000))return Results.BadRequest("Texto longo demais.");
 return await WorkBoard.Save(d,site,user!,staff,f);
 }
 if(worker&&kind!="Senha")return Results.Unauthorized();
 if(!staff&&kind!="Contato"&&!(user!=null&&kind is "Mensagens" or "Documentos" or "Senha" or "Aceite" or "Avisos"))return Results.Unauthorized();
 if(f.Any(k=>k.Value.ToString().Length>6000))return Results.BadRequest("Texto longo demais.");
 var row=new Item{Site=site,Kind=kind,Title=V("title"),Body=V("body"),Owner=staff?V("owner"):user??"",Date=V("date"),Status="Novo"};
 if(staff&&kind=="Monitoramento"){
 var prefs=Rows(d).SingleOrDefault(x=>x.Kind=="Monitoramento");
 if(prefs==null){prefs=new Item{Site=site,Kind="Monitoramento",Key="djen",Title="Consulta automática ao DJEN"};d.Add(prefs);}
 prefs.Status=V("djen")=="on"?"Ativo":"Pausado";
 Audit(d,user!,"DJEN "+prefs.Status);await d.Commit();return Results.Ok();
 }
 if(kind=="Avisos"&&user!=null&&!staff){
 var phone=Regex.Replace(V("phone"),"[^0-9]","");
 bool opt=V("opt")=="on";
 if(opt&&phone.Length is <10 or >15)return Results.BadRequest("Informe o telefone com DDI e DDD.");
 var pref=Rows(d).SingleOrDefault(x=>x.Kind=="Avisos"&&x.Key==user);
 if(pref==null){pref=new Item{Site=site,Kind="Avisos",Owner=user,Key=user,Title="WhatsApp"};d.Add(pref);}
 pref.Body=opt?phone:"";pref.Status=opt?"Autorizado":"Desativado";pref.Date=DateTime.UtcNow.ToString("O");
 Audit(d,user,"WhatsApp "+pref.Status);await d.Commit();return Results.Ok();
 }
 if(kind=="Senha"&&user!=null&&user!="admin"){
 var account=Rows(d).Single(x=>x.Kind==(worker?"Colaboradores":"Clientes")&&x.Key==user);
 if(V("password").Length<12||hash.VerifyHashedPassword(user,account.Secret,V("current"))==PasswordVerificationResult.Failed)return Results.BadRequest("Confira sua senha atual e use 12 ou mais caracteres.");
 account.Secret=hash.HashPassword(user,V("password"));account.Date=Guid.NewGuid().ToString();
 Audit(d,user,"Senha alterada");await d.Commit();await c.SignOutAsync("portal");return Results.Ok();
 }
 if(kind=="Aceite"&&user!=null&&Guid.TryParse(V("id"),out var contract)){
 var record=Rows(d).SingleOrDefault(x=>x.Id==contract&&x.Owner==user&&x.Kind=="Contratos"&&x.Status=="Compartilhado");
 if(record==null)return Results.NotFound();
 record.Status="Leitura confirmada";Audit(d,user,"Leitura do contrato "+contract);await d.Commit();return Results.Ok();
 }
 if(staff&&kind is "Importar" or "Resumo" or "Receber" or "Reenviar" or "Agendar"){
 if(!Guid.TryParse(V("id"),out var target))return Results.BadRequest();
 var obj=Rows(d).SingleOrDefault(x=>x.Id==target);
 if(obj==null)return Results.NotFound();
 if(kind=="Agendar"&&obj.Kind=="Contato"&&DateTime.TryParse(V("date"),out var scheduled)){
 var owner=obj.Owner.ToLowerInvariant();
 if(!Rows(d).Any(x=>x.Kind=="Clientes"&&x.Key==owner))return Results.BadRequest("Cadastre o cliente com o mesmo e-mail antes de confirmar.");
 var date=scheduled.ToString("yyyy-MM-ddTHH:mm");
 var appointment=new Item{Kind="Agenda",Site=site,Date=date,Key=date,Owner=owner,Title="Atendimento · "+obj.Title,Status="Confirmado"};
 d.Add(appointment);Delivery.Queue(d,appointment,cfg);obj.Status="Agendado";
 }
 else if(kind=="Reenviar"&&obj.Kind=="Envios"&&obj.Status=="Falha"){obj.Status="Pendente";obj.Date=DateTime.UtcNow.ToString("O");obj.Secret="";}
 else if(kind=="Receber"&&obj.Kind=="Financeiro"&&obj.Status!="Cancelado"){
 if(!long.TryParse(V("amount"),out var amount)||amount<=0||amount>100000000000||!long.TryParse(obj.Secret,out var total))return Results.BadRequest("Valor inválido.");
 var paid=Rows(d).Where(x=>x.Kind=="Pagamentos"&&x.Parent==obj.Id).Select(x=>x.Secret).ToList().Sum(long.Parse);
 if(amount>total-paid)return Results.BadRequest("O pagamento excede o saldo.");
 var next=paid+amount;
 obj.Status=next==total?"Quitado":"Parcial";
 d.Add(new Item{Site=site,Kind="Pagamentos",Key=obj.Id+"/"+paid,Owner=obj.Owner,Parent=obj.Id,Title=obj.Title,Body=V("body"),Secret=amount.ToString(),Status="Recebido"});
 }
 else if(kind=="Importar"){
 try{var count=await external.Import(obj,d,V("source"));Audit(d,user!,V("source")+" · "+count+" registros novos");}
 catch{return Results.BadRequest("Consulta indisponível. Confira configuração e cobertura do provedor.");}
 }
 else if(kind=="Resumo"){
 if(!cfg.GetValue<bool>("AI_ENABLED")||V("consent")!="on"||Rows(d).Any(x=>x.Id==obj.Parent&&x.Status=="Sigiloso"))return Results.BadRequest("Resumo indisponível ou sem autorização.");
 try{var draft=await external.Draft(obj);d.Add(new Item{Site=site,Kind="Interno",Parent=obj.Parent,Owner=obj.Owner,Title="Resumo IA para revisão · "+obj.Title,Body=draft});}
 catch{return Results.BadRequest("Não foi possível gerar o resumo.");}
 }
 else return Results.BadRequest();
 Audit(d,user!,kind+" "+obj.Id);
 try{await d.Commit();}catch(DbUpdateException){return Results.Conflict("Registro já atualizado ou horário ocupado. Recarregue.");}
 return Results.Ok();
 }
 if(staff&&kind is "Financeiro" or "Contratos" or "Equipe" or "Assinatura"){
 if(row.Title.Length is 0 or >200)return Results.BadRequest("Informe o título.");
 if(kind is "Financeiro" or "Contratos"){
 if(!Rows(d).Any(x=>x.Kind=="Clientes"&&x.Key==row.Owner))return Results.BadRequest("Cliente inválido.");
 if(Guid.TryParse(V("parent"),out var pid)){
 if(!Rows(d).Any(x=>x.Id==pid&&x.Kind=="Processos"&&x.Owner==row.Owner))return Results.BadRequest();
 row.Parent=pid;
 }
 }
 row.Status="Rascunho";
 if(kind is "Financeiro" or "Assinatura"){
 if(!long.TryParse(V("amount"),out var amount)||amount<=0||amount>100000000000||!DateOnly.TryParse(V("date"),out _))return Results.BadRequest("Informe valor e vencimento.");
 row.Secret=amount.ToString();row.Status=kind=="Financeiro"?"Em aberto":"Ativa";
 if(kind=="Assinatura")row.Key="plano";
 }
 d.Add(row);Audit(d,user!,kind+" "+row.Id);
 try{await d.Commit();}catch(DbUpdateException){return Results.Conflict("Registro duplicado.");}
 return Results.Ok();
 }
 if(kind=="Editar"&&Guid.TryParse(V("id"),out var editId)){
 var current=Rows(d).SingleOrDefault(x=>x.Id==editId);
 if(current==null||current.Kind is not ("Movimentos" or "Artigos" or "Interno" or "Prazos" or "Agenda" or "Publicações")||row.Title.Length is 0 or >200)return Results.BadRequest();
 current.Title=row.Title;current.Body=row.Body;
 if(current.Kind is "Movimentos" or "Artigos")current.Status="Em revisão";
 if(current.Kind is "Agenda" or "Prazos"){
 if(!DateTime.TryParse(row.Date,out _))return Results.BadRequest();
 current.Date=row.Date;current.Status="Reagendado";
 if(current.Kind=="Agenda")current.Key=row.Date;
 }
 Audit(d,user!,"Edição "+editId);
 try{await d.Commit();}catch(DbUpdateException){return Results.Conflict("Horário indisponível.");}
 return Results.Ok();
 }
 if(kind=="Estado"||kind=="Consultar"){
 if(!Guid.TryParse(V("id"),out var rid))return Results.BadRequest(); var old=Rows(d).SingleOrDefault(x=>x.Id==rid);
 if(old==null)return Results.NotFound();
 if(kind=="Consultar"){
 if(old.Kind!="Processos")return Results.BadRequest();
 try{await jud.Pull(old,d);}catch{return Results.BadRequest("Consulta indisponível. Confira tribunal, chave, rede e cobertura.");}
 }else{
 if(old.Kind=="Assinatura"&&Rows(d).Any(x=>x.Kind=="Recorrência"&&x.Site==site))return Results.BadRequest("Gerencie a recorrência no Mercado Pago e consulte o status.");
 if(old.Kind=="Privacidade"&&V("status") is not ("Em análise" or "Respondida" or "Concluída"))return Results.BadRequest();
 if(old.Kind is "Permissões" or "Evento MP" or "Parcelas" or "Licença" or "Recorrência" or "Tarefas" or "Horas" or "Despesas" or "Auditoria" or "Site" or "Financeiro" or "Pagamentos" or "Envios"||V("status").Length is 0 or >50)return Results.BadRequest();
 if(old.Kind is "Clientes" or "Colaboradores"){
 if(old.Kind=="Colaboradores"&&V("status")=="Bloqueado"&&Rows(d).Any(x=>x.Kind=="Tarefas"&&x.Owner==old.Key&&x.Status!="Concluída"))return Results.BadRequest("Reatribua as tarefas em aberto antes de bloquear.");
 if(V("status") is not ("Bloqueado" or "Ativo"))return Results.BadRequest();
 old.Date=Guid.NewGuid().ToString();
 }
 if(old.Kind=="Contratos"&&(old.Bytes!=null||V("status") is not ("Compartilhado" or "Arquivado")))return Results.BadRequest();
 if(old.Status!=V("status")&&(old.Kind=="Movimentos"&&V("status")=="Publicado"||old.Kind=="Contratos"&&V("status")=="Compartilhado"))Delivery.Queue(d,old,cfg);
 if(old.Kind=="Processos"&&V("status")=="Sigiloso"||old.Kind=="Colaboradores"&&V("status")=="Bloqueado"){
 foreach(var permission in Rows(d).Where(x=>x.Kind=="Permissões"&&x.Status=="Ativa"&&(x.Parent==old.Id||x.Owner==old.Key)).ToList())permission.Status="Revogada";
 }
 if(old.Kind=="Agenda")old.Key=V("status")=="Cancelado"?old.Id.ToString():old.Date;
 old.Status=V("status");
 }
 Audit(d,user!,kind+" "+old.Id);try{await d.Commit();}catch(DbUpdateException){return Results.Conflict("Conflito de horário ou atualização simultânea.");}return Results.Ok();
 }
 if(kind=="Contato"){
 if(V("consent")!="on"||!System.Net.Mail.MailAddress.TryCreate(V("email"),out _)||V("phone").Length<8||V("trap")!="")return Results.BadRequest("Confira os dados de contato e o consentimento.");
 row.Owner=V("email");row.Body=V("phone")+" · "+V("area")+"\n"+row.Body+"\nConsentimento registrado";
 if(row.Date!="")row.Status="Solicitado";
 if(row.Date!=""&&DateTime.TryParse(row.Date,out var requested)&&requested<DateTime.UtcNow.AddHours(-3))return Results.BadRequest("Escolha uma data futura.");
 if(row.Date!=""&&!DateTime.TryParse(row.Date,out _))return Results.BadRequest("Data inválida.");
 }
 else if(kind=="Clientes"){
 row.Key=V("email").ToLowerInvariant();
 if(Rows(d).Any(x=>x.Kind=="Colaboradores"&&x.Key==row.Key))return Results.Conflict("E-mail em uso.");
 if(!System.Net.Mail.MailAddress.TryCreate(row.Key,out _)||V("password").Length<12)return Results.BadRequest("Confira e-mail e senha de 12 caracteres.");
 row.Secret=hash.HashPassword(row.Key,V("password"));
 }
 else if(kind=="Site"){
 var old=Rows(d).SingleOrDefault(x=>x.Kind=="Site");
 if(old!=null)d.Remove(old);
 row.Key="home";row.Status=V("theme");row.Owner=Regex.Replace(V("phone"),@"\D","");
 }
 else if(kind=="Artigos"){row.Status="Rascunho";}
 else if(kind is "Processos" or "Agenda" or "Documentos" or "Mensagens" or "Movimentos" or "Interno" or "Prazos" or "Publicações"){
 if(Guid.TryParse(V("parent"),out var id)){
 var parent=Rows(d).SingleOrDefault(x=>x.Kind=="Processos"&&x.Id==id);
 if(parent==null||!staff&&parent.Owner!=user)return Results.Forbid();
 row.Parent=id;row.Owner=parent.Owner;
 }
 if(!Rows(d).Any(x=>x.Kind=="Clientes"&&x.Key==row.Owner))return Results.BadRequest("Selecione um cliente.");
 if(kind=="Processos"){
 row.Key=Regex.Replace(V("cnj"),@"[-. ]","");
 if(!Item.Cnj(row.Key)||!Regex.IsMatch(row.Body,"^[a-zA-Z0-9]{3,12}$"))return Results.BadRequest("Confira o número CNJ e a sigla do tribunal.");
 row.Status=V("status");
 if(row.Status is not ("Ativo" or "Pausado" or "Sigiloso" or "Arquivado"))return Results.BadRequest();
 var details=new[]{"Responsável","Auxiliares","Comarca","Vara","Instância","Classe","Área","Partes","Distribuição","Valor","Fase","Honorários","Notas"}.Where(k=>V(k)!="").Select(k=>k+" — "+V(k));
 var note=string.Join("\n",details);
 if(note.Length>0)d.Add(new Item{Site=site,Kind="Interno",Parent=row.Id,Owner=row.Owner,Title="Ficha processual",Body=note});
 }
 if(kind=="Documentos"){
 var file=f.Files.GetFile("file");
 if(file==null||file.Length>5000000)return Results.BadRequest("Limite de 5 MB.");
 using var ms=new MemoryStream();await file.CopyToAsync(ms);
 row.Bytes=ms.ToArray();
 if(!row.Bytes.AsSpan().StartsWith("%PDF-"u8))return Results.BadRequest("Envie um PDF.");
 if(!await FilesGuard.Clean(row.Bytes,cfg,demo))return Results.BadRequest("Arquivo bloqueado ou antivírus indisponível.");
 row.Title=Path.GetFileNameWithoutExtension(file.FileName)+".pdf";
 }
 if(kind is "Prazos" or "Agenda"&&!DateTime.TryParse(row.Date,out _))return Results.BadRequest("Informe a data.");
 if(kind=="Agenda")row.Key=row.Date;
 if(kind is "Movimentos" or "Prazos")row.Status="Em revisão";
 }else return Results.BadRequest();
 if(row.Title.Length is 0 or >200)return Results.BadRequest("Confira o título.");
 if(staff&&kind is "Agenda" or "Mensagens" or "Documentos")Delivery.Queue(d,row,cfg);
 d.Add(row);Audit(d,user??"Visitante",kind+" "+row.Id);
 try{await d.Commit();}catch(DbUpdateException){return Results.Conflict("Verifique duplicidade de e-mail, horário ou processo.");}
 return Results.Ok();
}).RequireRateLimiting("form");
app.Run();
