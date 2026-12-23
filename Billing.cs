using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

sealed class Billing(HttpClient client,IConfiguration cfg){
 public static bool Ready(IConfiguration c)=>!string.IsNullOrWhiteSpace(c["MP_ACCESS_TOKEN"])&&Uri.TryCreate(c["MP_BACK_URL"],UriKind.Absolute,out var uri)&&uri.Scheme=="https";
 public async Task Apply(Item plan,Item link,string? payer){
 string reference=plan.Id.ToString("N");
 decimal amount=long.Parse(plan.Secret)/100m;
 bool create=payer!=null;
 if(!create&&!Regex.IsMatch(link.Secret,"^[a-zA-Z0-9_-]{1,128}$"))throw new InvalidOperationException();
 using var message=new HttpRequestMessage(create?HttpMethod.Post:HttpMethod.Get,"https://api.mercadopago.com/preapproval"+(create?"":"/"+link.Secret));
 message.Headers.Authorization=new AuthenticationHeaderValue("Bearer",cfg["MP_ACCESS_TOKEN"]);
 if(create){
 message.Headers.Add("X-Idempotency-Key",link.Id.ToString());
 message.Content=JsonContent.Create(new{reason=plan.Title,external_reference=reference,payer_email=payer,
 auto_recurring=new{frequency=1,frequency_type="months",transaction_amount=amount,currency_id="BRL"},
 back_url=cfg["MP_BACK_URL"],status="pending"});
 }
 using var res=await client.SendAsync(message);
 res.EnsureSuccessStatusCode();
 using var json=JsonDocument.Parse(await res.Content.ReadAsStreamAsync());
 var result=json.RootElement;
 string id=result.GetProperty("id").GetString()!;
 var terms=result.GetProperty("auto_recurring");
 if(!Regex.IsMatch(id,"^[a-zA-Z0-9_-]{1,128}$")||!create&&link.Secret!=id||result.GetProperty("external_reference").GetString()!=reference||
 terms.GetProperty("currency_id").GetString()!="BRL"||terms.GetProperty("transaction_amount").GetDecimal()!=amount||
 terms.GetProperty("frequency").GetInt32()!=1||terms.GetProperty("frequency_type").GetString()!="months")throw new InvalidOperationException();
 var status=result.GetProperty("status").GetString() switch{
 "pending"=>"Aguardando autorização","authorized"=>"Autorizada","paused"=>"Pausada","cancelled"=>"Cancelada",_=>throw new InvalidOperationException()};
 var url="";
 if(status=="Aguardando autorização"){
 var uri=new Uri(result.GetProperty("init_point").GetString()!);
 if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||uri.Host is not ("www.mercadopago.com.br" or "mercadopago.com.br" or "www.mercadopago.com" or "sandbox.mercadopago.com.br"))throw new InvalidOperationException();
 url=uri.AbsoluteUri;
 }
 link.Title="Mercado Pago · "+plan.Title;
 link.Secret=id;link.Body=url;link.Status=status;link.Date=DateTime.UtcNow.ToString("O");
 }
 public async Task<IResult> Handle(Office db,string site,IFormCollection f){
 if(!Ready(cfg))return Results.BadRequest("Configure o Mercado Pago no servidor.");
 var plan=db.Rows.SingleOrDefault(x=>x.Site==site&&x.Kind=="Assinatura");
 if(plan==null)return Results.BadRequest("Cadastre a assinatura.");
 var link=db.Rows.SingleOrDefault(x=>x.Site==site&&x.Kind=="Recorrência"&&x.Parent==plan.Id);
 string? email=null;
 if(f["kind"]=="Checkout"){
 if(link!=null||plan.Status!="Ativa")return Results.Conflict("Plano inativo ou solicitação existente.");
 email=f["email"].ToString().Trim();
 if(f["confirm"]!="on"||!System.Net.Mail.MailAddress.TryCreate(email,out var addr)||addr.Address!=email)return Results.BadRequest("Confira o e-mail e a autorização.");
 link=new Item{Site=site,Kind="Recorrência",Key=plan.Id.ToString(),Parent=plan.Id,Title="Mercado Pago",Status="A conferir"};
 db.Add(link);
 try{await db.Commit();}catch(DbUpdateException){return Results.Conflict("Solicitação já registrada.");}
 }else if(link==null)return Results.NotFound();
 else if(link.Secret=="")link.Secret=f["providerId"].ToString().Trim();
 try{await Apply(plan,link,email);}
 catch{return Results.BadRequest("Confira a assinatura no Mercado Pago antes de prosseguir. Atualize a página para conciliar pelo ID.");}
 db.Add(new Item{Site=site,Kind="Auditoria",Title="Assinatura · "+link.Status,Body="admin · "+plan.Id});
 await db.Commit();
 return Results.Ok();
 }
}

static class BillingChecks{
 sealed class Provider:HttpMessageHandler{
 public int Calls;
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken){
 Calls++;
 if(request.Method==HttpMethod.Post){
 using var payload=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
 if(payload.RootElement.GetProperty("status").GetString()!="pending"||payload.RootElement.GetProperty("auto_recurring").GetProperty("transaction_amount").GetDecimal()!=129.90m)throw new Exception("Contrato inválido");
 }
 return new HttpResponseMessage{Content=JsonContent.Create(new{id="demo",external_reference=Guid.Empty.ToString("N"),
 auto_recurring=new{currency_id="BRL",transaction_amount=Calls==3?100m:129.90m,frequency=1,frequency_type="months"},
 status=Calls==1?"pending":"authorized",init_point="https://www.mercadopago.com.br/subscriptions/checkout"})};
 }
 }
 public static async Task Run(){
 using var client=new HttpClient(new Provider());
 var api=new Billing(client,new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"MP_ACCESS_TOKEN","offline"},{"MP_BACK_URL","https://example.org"}}).Build());
 var plan=new Item{Id=Guid.Empty,Secret="12990",Title="Mensal"};var link=new Item();
 await api.Apply(plan,link,"demo@example.org");
 if(link.Body==""||link.Status!="Aguardando autorização")throw new Exception();
 await api.Apply(plan,link,null);
 if(link.Body!=""||link.Status!="Autorizada")throw new Exception();
 try{await api.Apply(plan,link,null);}catch(InvalidOperationException){Console.WriteLine("PASS checkout simulado, autorização e rejeição de valor divergente");return;}
 throw new Exception("Aceitou valor divergente");
 }
}
