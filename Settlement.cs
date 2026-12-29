using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

sealed class Settlement(HttpClient http, IConfiguration config){
 internal static bool Authentic(string secret,string id,string requestId,string header,long now){
 if(string.IsNullOrWhiteSpace(secret)||!Regex.IsMatch(id,"^[a-zA-Z0-9_-]{1,128}$")||!Regex.IsMatch(requestId,"^[a-zA-Z0-9_-]{1,128}$"))return false;
 var fields=header.Split(',',StringSplitOptions.TrimEntries);
 if(fields.Length!=2)return false;
 var ts=fields.FirstOrDefault(x=>x.StartsWith("ts="))?[3..];
 var digest=fields.FirstOrDefault(x=>x.StartsWith("v1="))?[3..];
 if(!long.TryParse(ts,out long stamp)||digest==null||!Regex.IsMatch(digest,"^[a-fA-F0-9]{64}$"))return false;
 if(stamp>9999999999)stamp/=1000;
 if(stamp<now-300||stamp>now+300)return false;
 var input=$"id:{id.ToLowerInvariant()};request-id:{requestId};ts:{ts};";
 var expected=HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret),Encoding.UTF8.GetBytes(input));
 return CryptographicOperations.FixedTimeEquals(expected,Convert.FromHexString(digest));
 }
 public static async Task<IResult> Notify(HttpRequest request,Office db,IConfiguration cfg){
 var id=request.Query["data.id"].ToString();
 var rid=request.Headers["x-request-id"].ToString();
 if(Office.Local||!Billing.Ready(cfg)||!Authentic(cfg["MP_WEBHOOK_SECRET"]??"",id,rid,request.Headers["x-signature"].ToString(),DateTimeOffset.UtcNow.ToUnixTimeSeconds()))return Results.Unauthorized();
 var site=cfg["OFFICE"]??"aurora";
 if(db.Rows.Any(x=>x.Site==site&&x.Kind=="Evento MP"&&x.Key==rid))return Results.Ok();
 db.Add(new Item{Kind="Evento MP",Site=site,Key=rid,Status="Pendente",Title="Atualização de assinatura"});
 try{await db.Commit();}catch(DbUpdateException){if(!db.Rows.Any(x=>x.Site==site&&x.Kind=="Evento MP"&&x.Key==rid))throw;}
 return Results.Ok();
 }
 static string Value(JsonElement e,string key)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(key,out var x)?x.ToString():"";
 public async Task Refresh(Office db,Item plan,Item link,CancellationToken stop){
 if(link.Secret.Length==0||link.Parent!=plan.Id||link.Site!=plan.Site)throw new InvalidOperationException();
 var known=db.Rows.Where(x=>x.Site==plan.Site&&x.Kind=="Parcelas"&&x.Parent==plan.Id).ToDictionary(x=>x.Key);
 var received=new HashSet<string>();
 for(int offset=0;offset<1500;offset+=15){
 var url="https://api.mercadopago.com/authorized_payments/search?preapproval_id="+Uri.EscapeDataString(link.Secret)+"&limit=15&offset="+offset;
 using var request=new HttpRequestMessage(HttpMethod.Get,url);
 request.Headers.Authorization=new("Bearer",config["MP_ACCESS_TOKEN"]);
 using var res=await http.SendAsync(request,stop);
 res.EnsureSuccessStatusCode();
 using var doc=JsonDocument.Parse(await res.Content.ReadAsStreamAsync(stop));
 var rows=doc.RootElement.GetProperty("results");
 foreach(var r in rows.EnumerateArray()){
 var id=Value(r,"id");
 if(Value(r,"preapproval_id")!=link.Secret||!Regex.IsMatch(id,"^[0-9]+$")||Value(r,"currency_id")!="BRL"||
 !decimal.TryParse(Value(r,"transaction_amount"),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount)||amount<=0||amount*100!=decimal.Truncate(amount*100))throw new InvalidDataException();
 if(!received.Add(id))continue;
 var cents=checked((long)(amount*100)).ToString(CultureInfo.InvariantCulture);
 r.TryGetProperty("payment",out var payment);
 var paid=Value(payment,"status");
 var status=cents!=plan.Secret?"Valor divergente":paid switch{
 "approved" when Value(payment,"id")!=""=>"Paga",
 "refunded" or "charged_back"=>"Estornada","rejected"=>"Recusada","cancelled"=>"Cancelada",
 _=>Value(r,"status") is "cancelled" or "recycled"?"Conferir":"Pendente"};
 if(!known.TryGetValue(id,out var row)){
 row=new Item{Site=plan.Site,Kind="Parcelas",Parent=plan.Id,Key=id,Title="Parcela "+id};db.Add(row);
 }
 if(row.Status!=status)db.Add(new Item{Site=plan.Site,Kind="Auditoria",Title="Conciliação · "+status,Body=id});
 row.Status=status;row.Secret=cents;row.Date=Value(r,"debit_date");
 row.Body="Pagamento · "+(Value(payment,"id") is string p&&p!=""?p:"sem identificação");
 }
 if(rows.GetArrayLength()<15||doc.RootElement.TryGetProperty("paging",out var paging)&&int.TryParse(Value(paging,"total"),out var total)&&offset+15>=total)return;
 }
 throw new InvalidDataException("Paginação excedida");
 }
}

sealed class SettlementJob(IServiceScopeFactory factory,IConfiguration cfg,ILogger<SettlementJob> log):BackgroundService{
 protected override async Task ExecuteAsync(CancellationToken stop){
 if(Office.Local||!Billing.Ready(cfg))return;
 var site=cfg["OFFICE"]??"aurora";
 var next=DateTime.MinValue;
 using var timer=new PeriodicTimer(TimeSpan.FromSeconds(30));
 while(await timer.WaitForNextTickAsync(stop)){
 try{
 using var scope=factory.CreateScope();
 var sp=scope.ServiceProvider;
 var db=sp.GetRequiredService<Office>();
 var events=db.Rows.Where(x=>x.Site==site&&x.Kind=="Evento MP"&&x.Status=="Pendente").Take(100).ToList();
 if(events.Count==0&&DateTime.UtcNow<next)continue;
 var link=db.Rows.SingleOrDefault(x=>x.Site==site&&x.Kind=="Recorrência"&&x.Secret!="");
 if(link==null)continue;
 var plan=db.Rows.Single(x=>x.Site==site&&x.Id==link.Parent&&x.Kind=="Assinatura");
 await sp.GetRequiredService<Billing>().Apply(plan,link,null);
 await sp.GetRequiredService<Settlement>().Refresh(db,plan,link,stop);
 foreach(var e in events)e.Status="Processado";
 await db.Commit();
 next=DateTime.UtcNow.AddMinutes(15);
 }catch(Exception e)when(!stop.IsCancellationRequested){
 log.LogWarning("Falha na conciliação {Tipo}",e.GetType().Name);
 await Task.Delay(TimeSpan.FromMinutes(2),stop);
 }
 }
 }
}
