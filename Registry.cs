using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.RegularExpressions;

sealed class Registry{
 readonly Dictionary<string,string> databases=new();
 public bool Enabled=>databases.Count!=0;
 public Registry(IConfiguration cfg,string site,bool demo){
 var pass=cfg["CENTRAL_PASSWORD"];
 if(string.IsNullOrEmpty(pass))return;
 if(pass.Length<16||pass==cfg["ADMIN_PASSWORD"]||Office.Local||!demo&&(!cfg.GetValue<bool>("EMAIL_MFA")||!System.Net.Mail.MailAddress.TryCreate(cfg["CENTRAL_EMAIL"],out _)))throw new InvalidOperationException("Central exige PostgreSQL, senha exclusiva de 16 caracteres e MFA em produção.");
 databases.Add(site,cfg["DB"]!);
 if(!string.IsNullOrWhiteSpace(cfg["CENTRAL_OFFICES"])){
 foreach(var pair in JsonSerializer.Deserialize<Dictionary<string,string>>(cfg["CENTRAL_OFFICES"]!)!){
 if(!Regex.IsMatch(pair.Key,"^[a-z][a-z0-9-]{1,40}$"))throw new InvalidOperationException("Identificador de escritório inválido.");
 databases.Add(pair.Key,pair.Value=="shared"?cfg["DB"]!:pair.Value);
 }}
 }
 Office Connect(string key)=>new(new DbContextOptionsBuilder<Office>().UseNpgsql(databases[key],o=>o.CommandTimeout(8)).Options);
 public void Map(WebApplication app,string site){
 bool Allowed(HttpContext c)=>Enabled&&c.User.IsInRole("central")&&c.User.HasClaim("site",site);
 app.MapGet("/central",async Task<IResult>(HttpContext c)=>{
 if(!Allowed(c))return Results.Unauthorized();
 var offices=new List<object>();
 foreach(var key in databases.Keys){
 try{
 await using var db=Connect(key);
 var rows=db.Items.Where(x=>x.Site==key);
 var plan=await rows.Where(x=>x.Kind=="Assinatura").Select(x=>new{x.Title,x.Status,x.Date,x.Secret}).SingleOrDefaultAsync();
 var license=await rows.Where(x=>x.Kind=="Licença").Select(x=>new{x.Status,x.Version}).SingleOrDefaultAsync();
 var billing=await rows.Where(x=>x.Kind=="Recorrência").Select(x=>x.Status).SingleOrDefaultAsync();
 offices.Add(new{key,available=true,plan=plan?.Title,amount=plan?.Secret,date=plan?.Date,status=license?.Status??"Ativa",version=license?.Version??-1,billing,clients=await rows.CountAsync(x=>x.Kind=="Clientes"),staff=await rows.CountAsync(x=>x.Kind=="Colaboradores"&&x.Status=="Ativo")});
 }catch{offices.Add(new{key,available=false});}
 }
 return Results.Ok(offices);
 });
 app.MapPost("/central",async Task<IResult>(HttpContext c)=>{
 if(!Allowed(c))return Results.Unauthorized();
 var form=await c.Request.ReadFormAsync();
 string V(string k)=>form[k].ToString().Trim();
 var key=V("key");
 if(!databases.ContainsKey(key)||V("reason").Length is <5 or >350||!int.TryParse(V("version"),out var version))return Results.BadRequest("Confira escritório, versão e justificativa.");
 await using var db=Connect(key);
 var rows=db.Items.Where(x=>x.Site==key);
 var license=await rows.SingleOrDefaultAsync(x=>x.Kind=="Licença");
 if((license?.Version??-1)!=version)return Results.Conflict("Recarregue os dados.");
 if(license==null){
 license=new Item{Site=key,Kind="Licença",Key="access",Title="Licença do escritório",Status="Ativa"};
 db.Add(license);
 }
 if(V("kind")=="Plano"){
 if(await rows.AnyAsync(x=>x.Kind=="Recorrência"))return Results.Conflict("Concilie a assinatura externa antes de alterações.");
 if(V("title").Length is <1 or >120||!long.TryParse(V("amount"),out var value)||value is <1 or >100000000000||!DateOnly.TryParseExact(V("date"),"yyyy-MM-dd",out _))return Results.BadRequest("Confira o nome do plano, mensalidade e data.");
 var plan=await rows.SingleOrDefaultAsync(x=>x.Kind=="Assinatura");
 if(plan==null){plan=new Item{Site=key,Kind="Assinatura",Key="plano",Status="Ativa"};db.Add(plan);}
 plan.Title=V("title");plan.Secret=value.ToString();plan.Date=V("date");
 }else if(V("kind")=="Licença"&&V("status") is "Ativa" or "Suspensa"){
 license.Status=V("status");
 }else return Results.BadRequest();
 license.Date=DateTime.UtcNow.ToString("O");
 db.Add(new Item{Site=key,Kind="Auditoria",Title="Central · "+V("kind")+" · "+license.Status,Body=V("reason")});
 try{await db.Commit();}catch(DbUpdateException){return Results.Conflict("Alteração simultânea. Recarregue.");}
 return Results.Ok();
 }).RequireRateLimiting("form");
 }
}
