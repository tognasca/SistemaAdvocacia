using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

var b=WebApplication.CreateBuilder(args);
var demo=b.Environment.IsDevelopment();
if(demo)b.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
var cfg=b.Configuration;
var site=cfg["OFFICE"]??"aurora";
var admin=cfg["ADMIN_PASSWORD"]??(demo?"Aurora!Demo2027":throw new Exception("ADMIN_PASSWORD"));
if(admin.Length<12)throw new Exception("Senha curta");
Office.Local=demo&&cfg["DB"]==null;
b.Services.AddDbContext<Office>(o=>o.UseNpgsql(cfg["DB"]??(Office.Local?"Host=localhost":throw new Exception("DB"))));
b.Services.AddAuthentication("portal").AddCookie("portal",o=>{
 o.Cookie.Name="adv_"+site;o.Cookie.SameSite=SameSiteMode.Strict;
 o.Cookie.SecurePolicy=demo?CookieSecurePolicy.SameAsRequest:CookieSecurePolicy.Always;
 o.ExpireTimeSpan=TimeSpan.FromHours(2);
 o.Events.OnRedirectToLogin=c=>{c.Response.StatusCode=401;return Task.CompletedTask;};
});
b.Services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.AddPolicy("form",c=>RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"-",_=>new(){PermitLimit=30,Window=TimeSpan.FromMinutes(1)}));});
b.Services.AddHttpClient<Judicial>(c=>c.Timeout=TimeSpan.FromSeconds(20));
b.Services.AddHostedService<MonitorJud>();
b.WebHost.ConfigureKestrel(k=>k.Limits.MaxRequestBodySize=6500000);
var app=b.Build();
var hash=new PasswordHasher<string>();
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
 if(c.Request.Method=="POST"&&c.Request.Headers["X-Portal"]!="1"){c.Response.StatusCode=403;return;}
 await next();
});
var gate=new SemaphoreSlim(1);
if(Office.Local)app.Use(async(c,next)=>{await gate.WaitAsync();try{await next();}finally{gate.Release();}});
app.UseDefaultFiles();app.UseStaticFiles();app.UseAuthentication();app.UseRateLimiter();
IQueryable<Item> Rows(Office d)=>d.Rows.Where(x=>x.Site==site);
bool Staff(HttpContext c)=>c.User.IsInRole("admin")&&c.User.HasClaim("site",site);
string? Who(HttpContext c)=>c.User.HasClaim("site",site)?c.User.Identity?.Name:null;
void Audit(Office d,string actor,string action)=>d.Add(new Item{Site=site,Kind="Auditoria",Title=action,Body=actor});
app.MapGet("/health",(Office d)=>Office.Local||d.Database.CanConnect()?Results.Ok():Results.StatusCode(503));
app.MapPost("/login",async Task<IResult>(HttpContext c,Office d)=>{
 var f=await c.Request.ReadFormAsync();var name=f["email"].ToString().Trim().ToLowerInvariant();
 var pass=name=="admin"?adminHash:Rows(d).Where(x=>x.Kind=="Clientes"&&x.Key==name&&x.Status!="Bloqueado").Select(x=>x.Secret).FirstOrDefault();
 if(hash.VerifyHashedPassword(name,pass??adminHash,f["password"].ToString())==PasswordVerificationResult.Failed||pass==null)return Results.Unauthorized();
 Audit(d,name,"Entrada");await d.Commit();
 await c.SignInAsync("portal",new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.Name,name),new(ClaimTypes.Role,name=="admin"?"admin":"cliente"),new("site",site)],"portal")));
 return Results.Ok();
}).RequireRateLimiting("form");
app.MapPost("/logout",(HttpContext c)=>c.SignOutAsync("portal"));
app.MapGet("/state",(HttpContext c,Office d)=>{
 var user=Who(c);var staff=Staff(c);
 var rows=Rows(d).Where(x=>staff||x.Kind=="Site"||x.Kind=="Artigos"&&x.Status=="Publicado"||
 user!=null&&x.Owner==user&&(x.Kind=="Processos"||x.Kind=="Documentos"||x.Kind=="Agenda"||x.Kind=="Mensagens"||x.Kind=="Movimentos"&&x.Status=="Publicado"))
 .OrderByDescending(x=>x.Created).Select(x=>new{x.Id,x.Kind,x.Title,x.Body,x.Status,x.Date,x.Owner,x.Parent,x.Created,key=x.Kind=="Processos"||x.Kind=="Clientes"?x.Key:""}).ToList();
 return new{user,staff,rows,demo,jud=staff&&!string.IsNullOrWhiteSpace(cfg["DATAJUD_KEY"]),interval=MonitorJud.Interval(cfg)};
});
app.MapGet("/file/{id:guid}",async Task<IResult>(Guid id,HttpContext c,Office d)=>{
 var user=Who(c);var staff=Staff(c);
 if(user==null)return Results.Unauthorized();
 var doc=Rows(d).SingleOrDefault(x=>x.Id==id&&x.Kind=="Documentos"&&(staff||x.Owner==user));
 if(doc?.Bytes==null)return Results.NotFound();
 Audit(d,user,"Download "+id);await d.Commit();
 return Results.File(doc.Bytes,"application/octet-stream",doc.Title);
});

app.MapPost("/save",async Task<IResult>(HttpContext c,Office d,Judicial jud)=>{
 var f=await c.Request.ReadFormAsync();
 string V(string k)=>f[k].ToString().Trim();
 var kind=V("kind");var user=Who(c);var staff=Staff(c);
 if(!staff&&kind!="Contato"&&!(user!=null&&kind is "Mensagens" or "Documentos"))return Results.Unauthorized();
 if(f.Any(k=>k.Value.ToString().Length>6000))return Results.BadRequest("Texto longo demais.");
 var row=new Item{Site=site,Kind=kind,Title=V("title"),Body=V("body"),Owner=staff?V("owner"):user??"",Date=V("date"),Status="Novo"};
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
 if(old.Kind is "Auditoria" or "Site" or "Clientes"||V("status").Length is 0 or >50)return Results.BadRequest();
 if(old.Kind=="Agenda")old.Key=V("status")=="Cancelado"?old.Id.ToString():old.Date;
 old.Status=V("status");
 }
 Audit(d,user!,kind+" "+old.Id);try{await d.Commit();}catch(DbUpdateException){return Results.Conflict("Conflito de horário ou atualização simultânea.");}return Results.Ok();
 }
 if(kind=="Contato"){
 if(V("consent")!="on"||!System.Net.Mail.MailAddress.TryCreate(V("email"),out _)||V("phone").Length<8||V("trap")!="")return Results.BadRequest("Confira os dados de contato e o consentimento.");
 row.Owner=V("email");row.Body=V("phone")+" · "+V("area")+"\n"+row.Body+"\nConsentimento registrado";
 if(row.Date!="")row.Status="Solicitado";
 if(row.Date!=""&&!DateTime.TryParse(row.Date,out _))return Results.BadRequest("Data inválida.");
 }
 else if(kind=="Clientes"){
 row.Key=V("email").ToLowerInvariant();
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
 row.Title=Path.GetFileNameWithoutExtension(file.FileName)+".pdf";
 }
 if(kind is "Prazos" or "Agenda"&&!DateTime.TryParse(row.Date,out _))return Results.BadRequest("Informe a data.");
 if(kind=="Agenda")row.Key=row.Date;
 if(kind=="Movimentos")row.Status="Em revisão";
 }else return Results.BadRequest();
 if(row.Title.Length is 0 or >200)return Results.BadRequest("Confira o título.");
 d.Add(row);Audit(d,user??"Visitante",kind+" "+row.Id);
 try{await d.Commit();}catch(DbUpdateException){return Results.Conflict("Verifique duplicidade de e-mail, horário ou processo.");}
 return Results.Ok();
}).RequireRateLimiting("form");
app.Run();
