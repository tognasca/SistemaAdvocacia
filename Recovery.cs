using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

sealed class Recovery(IConfiguration config, ILogger<Recovery> logger){
 readonly Dictionary<Guid,(string stamp,string code,DateTime expiry,int failures)> records=new();
 public static bool Enabled(IConfiguration cfg)=>!string.IsNullOrWhiteSpace(cfg["SMTP_HOST"])&&System.Net.Mail.MailAddress.TryCreate(cfg["SMTP_FROM"],out _);
 public static bool Eligible(Item x)=>x.Kind is "Clientes" or "Colaboradores"&&x.Status!="Bloqueado";
 public async Task Issue(Item account,Func<string,string,Task>? send=null){
 if(!Eligible(account))return;
 var code=RandomNumberGenerator.GetInt32(10000000,100000000).ToString();
 var now=DateTime.UtcNow;
 lock(records){
 foreach(var key in records.Where(x=>x.Value.expiry<now).Select(x=>x.Key).ToArray())records.Remove(key);
 if(records.TryGetValue(account.Id,out var current)&&current.expiry>now.AddMinutes(9))return;
 records[account.Id]=(account.Date,code,now.AddMinutes(10),0);
 }
 try{
 if(send==null)await Challenge.Mail(config,account.Key,"Recuperação de acesso",$"O código para trocar sua senha é {code}. Ele vale por dez minutos e só pode ser usado uma vez. Se não solicitou, ignore este e-mail.");
 else await send(account.Key,code);
 }catch{
 lock(records){if(records.TryGetValue(account.Id,out var current)&&current.code==code)records.Remove(account.Id);}
 logger.LogWarning("Não foi possível enviar o código de recuperação.");
 }
 }
 public bool Consume(Item account,string code){
 lock(records){
 if(!records.Remove(account.Id,out var current)||current.expiry<DateTime.UtcNow||current.stamp!=account.Date||!Eligible(account))return false;
 if(current.code==code)return true;
 if(current.failures<4)records[account.Id]=(current.stamp,current.code,current.expiry,current.failures+1);
 return false;
 }
 }
 public static async Task<IResult> Handle(HttpContext context,Office db,Recovery recovery,IConfiguration cfg,PasswordHasher<string> hash){
 if(!Enabled(cfg))return Results.BadRequest("Recuperação indisponível. Contate o escritório.");
 var f=await context.Request.ReadFormAsync();
 var site=cfg["OFFICE"]??"aurora";
 var email=f["email"].ToString().ToLowerInvariant().Trim();
 if(email.Length>254)return Results.BadRequest("Endereço inválido.");
 var account=db.Rows.SingleOrDefault(x=>x.Site==site&&(x.Kind=="Clientes"||x.Kind=="Colaboradores")&&x.Key==email);
 if(f["kind"]=="Recuperar"){
 if(account!=null&&Eligible(account))_ = recovery.Issue(account);
 return Results.Ok();
 }
 var password=f["password"].ToString();
 if(password.Length is <12 or >256)return Results.BadRequest("Use de 12 a 256 caracteres.");
 if(account==null||!recovery.Consume(account,f["code"].ToString().Trim()))return Results.BadRequest("Código inválido ou expirado.");
 account.Date=Guid.NewGuid().ToString();account.Secret=hash.HashPassword(email,password);
 db.Add(new Item{Site=site,Kind="Auditoria",Title="Senha recuperada",Body=email});
 await db.Commit();
 return Results.Ok();
 }
 public static async Task Verify(){
 var recovery=new Recovery(new ConfigurationBuilder().Build(),Microsoft.Extensions.Logging.Abstractions.NullLogger<Recovery>.Instance);
 var account=new Item{Kind="Clientes",Key="teste@example.org"};
 string received="";
 async Task Send(string address,string code){received=code;await Task.CompletedTask;}
 await recovery.Issue(account,Send);
 if(received.Length!=8||recovery.Consume(account,"x")||!recovery.Consume(account,received)||recovery.Consume(account,received))throw new Exception("Código de uso único");
 await recovery.Issue(account,Send);
 for(int i=0;i<5;i++)recovery.Consume(account,"x");
 if(recovery.Consume(account,received))throw new Exception("Número de tentativas");
 await recovery.Issue(account,Send);account.Date="revogado";
 if(recovery.Consume(account,received))throw new Exception("Código obsoleto");
 Console.WriteLine("PASS recuperação simulada, uso único, limite de tentativas e revogação");
 }
}
