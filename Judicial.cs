using System.Text.Json;
using Microsoft.EntityFrameworkCore;

interface IJudicialProcessProvider{Task Pull(Item proc,Office d);}
class Judicial(HttpClient http,IConfiguration cfg):IJudicialProcessProvider{
 public async Task Pull(Item proc,Office d){
 var token=cfg["DATAJUD_KEY"]??throw new InvalidOperationException();
 if(proc.Status=="Sigiloso")throw new InvalidOperationException();
 async Task<HttpResponseMessage> Send(int attempt){
 using var req=new HttpRequestMessage(HttpMethod.Post,"https://api-publica.datajud.cnj.jus.br/api_publica_"+proc.Body.ToLowerInvariant()+"/_search");
 req.Headers.Authorization=new("APIKey",token);
 req.Content=JsonContent.Create(new{query=new{match=new{numeroProcesso=proc.Key}}});
 try{
 var response=await http.SendAsync(req);
 if(attempt>=2||((int)response.StatusCode<500&&(int)response.StatusCode!=429))return response;
 var wait=response.Headers.RetryAfter?.Delta??TimeSpan.FromSeconds(2<<attempt);
 response.Dispose();
 if(wait>TimeSpan.FromSeconds(30))throw new InvalidOperationException();
 await Task.Delay(wait);
 }catch(HttpRequestException)when(attempt<2){await Task.Delay(2000<<attempt);}
 return await Send(attempt+1);
 }
 using var res=await Send(0);
 res.EnsureSuccessStatusCode();
 using var json=JsonDocument.Parse(await res.Content.ReadAsStreamAsync());
 var known=d.Rows.Where(x=>x.Site==proc.Site&&x.Parent==proc.Id).Select(x=>x.Key).ToHashSet();
 bool found=false;
 foreach(var hit in json.RootElement.GetProperty("hits").GetProperty("hits").EnumerateArray()){
 var doc=hit.GetProperty("_source");
 if(doc.GetProperty("numeroProcesso").GetString()!=proc.Key)continue;
 found=true;
 if(!doc.TryGetProperty("movimentos",out var list))continue;
 foreach(var m in list.EnumerateArray()){
 var date=m.GetProperty("dataHora").GetString()!;
 var title=m.GetProperty("nome").GetString()!;
 var key=$"{proc.Id}/{date}/{m.GetProperty("codigo")}/{title}";
 if(known.Add(key))d.Add(new Item{Site=proc.Site,Kind="Movimentos",Key=key,Parent=proc.Id,Title=title,Date=date,Body="DataJud · "+proc.Body,Owner=proc.Owner,Status="Em revisão"});
 }}
 if(!found)throw new Exception();
 proc.Date=DateTime.UtcNow.ToString("O");
 }
}
class MonitorJud(IServiceScopeFactory scopes,IConfiguration cfg,ILogger<MonitorJud> log):BackgroundService{
 public static int Interval(IConfiguration config)=>int.TryParse(config["SYNC_MINUTES"],out var value)&&value is 0 or 30 or 60 or 360 or 720 or 1440?value:360;
 protected override async Task ExecuteAsync(CancellationToken stop){
 if(Office.Local)return;
 if(Interval(cfg)==0)return;
 using var timer=new PeriodicTimer(TimeSpan.FromMinutes(Interval(cfg)));
 while(await timer.WaitForNextTickAsync(stop)){
 try{
 using var scope=scopes.CreateScope();
 var d=scope.ServiceProvider.GetRequiredService<Office>();
 var site=cfg["OFFICE"]??"aurora";
 var djen=d.Rows.Any(x=>x.Site==site&&x.Kind=="Monitoramento"&&x.Status=="Ativo");
 var datajud=!string.IsNullOrWhiteSpace(cfg["DATAJUD_KEY"]);
 if(!djen&&!datajud)continue;
 foreach(var id in d.Rows.Where(x=>x.Kind=="Processos"&&x.Site==site&&x.Status=="Ativo").Select(x=>x.Id).ToList()){
 foreach(var source in new[]{"DataJud","DJEN"}){
 if(source=="DJEN"?!djen:!datajud)continue;
 using var unit=scopes.CreateScope();
 var db=unit.ServiceProvider.GetRequiredService<Office>();
 try{
 var proc=db.Rows.SingleOrDefault(x=>x.Site==site&&x.Id==id&&x.Status=="Ativo");
 if(proc==null)continue;
 if(source=="DataJud")await unit.ServiceProvider.GetRequiredService<Judicial>().Pull(proc,db);
 else await unit.ServiceProvider.GetRequiredService<External>().Import(proc,db,"DJEN");
 db.Add(new Item{Site=site,Kind="Auditoria",Title="Monitoramento · "+source,Body=id.ToString(),Status="Concluído"});
 await db.Commit();
 }catch{log.LogWarning("Falha de sincronização {Id}",id);}
 await Task.Delay(1500,stop);
 }
 }
 }catch(Exception e){log.LogError(e,"Falha no ciclo judicial");}
 }
 }
}
