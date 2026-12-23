using Microsoft.EntityFrameworkCore;

static class JudicialChecks{
 const string Start="0000001",End="20268260100";
 static readonly string Number=Start+(98-decimal.Parse(Start+End+"00")%97).ToString("00")+End;
 sealed class Mock:HttpMessageHandler{
 public int Calls;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken){
 Calls++;
 var uri=request.RequestUri!;
 var movement=new{nome="Juntada",codigo=1,dataHora="2026-12-21T12:00:00Z"};
 bool second=uri.Query.Contains("pagina=2");
 var entry=new{id=second?2:1,numero_processo=Number,texto="Entrada",data="2026-12-21",tipo="Aviso"};
 object payload=uri.Host switch{
 "api-publica.datajud.cnj.jus.br"=>new{hits=new{hits=new[]{new{_source=new{numeroProcesso=Number,movimentos=new[]{movement,movement}}}}}},
 "comunicaapi.pje.jus.br"=>new{count=101,items=new[]{entry,entry with{id=99,numero_processo="999999"}}},
 "api.escavador.com" or "example.org"=>new{items=new[]{entry,entry}},
 _=>throw new InvalidOperationException("Origem não esperada")};
 return Task.FromResult(new HttpResponseMessage{Content=JsonContent.Create(payload)});
 }
 }
 public static async Task Run(){
 var mock=new Mock();
 using var client=new HttpClient(mock);
 var cfg=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"DATAJUD_KEY","offline"},{"ESCAVADOR_KEY","offline"},{"CODILO_KEY","offline"},{"CODILO_URL","https://example.org/{cnj}"}}).Build();
 Office.Local=true;
 using var d=Office.ForChecks();
 var p=new Item{Site="test",Kind="Processos",Body="TJSP",Owner="teste@example.org",Key=Number};
 var data=new Judicial(client,cfg);
 var external=new External(client,cfg);
 for(int i=0;i<2;i++){
 await data.Pull(p,d);
 foreach(var name in new[]{"DJEN","Escavador","Codilo"})await external.Import(p,d,name);
 }
 if(d.Rows.Count()!=5||d.Rows.Count(x=>x.Kind=="Publicações")!=2||d.Rows.Any(x=>x.Status!="Em revisão"||x.Parent!=p.Id||x.Owner!=p.Owner))throw new Exception("Importação inconsistente");
 p.Status="Sigiloso";var calls=mock.Calls;
 foreach(var name in new[]{"DJEN","Escavador","Codilo","DataJud"}){
 try{if(name=="DataJud")await data.Pull(p,d);else await external.Import(p,d,name);throw new Exception("Sigilo ignorado");}
 catch(InvalidOperationException){}
 }
 if(calls!=mock.Calls)throw new Exception("Consulta externa de processo sigiloso");
 Console.WriteLine("PASS quatro fontes simuladas, paginação DJEN, CNJ, revisão, deduplicação e sigilo");
 }
}
