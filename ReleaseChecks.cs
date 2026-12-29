using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;

static class ReleaseChecks{
 sealed class API:HttpMessageHandler{
 public string Status="approved";
 public int Amount=150;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken){
 return Task.FromResult(new HttpResponseMessage{Content=JsonContent.Create(new{results=new[]{new{id=321,transaction_amount=Amount,preapproval_id="test",currency_id="BRL",debit_date="2026-12-01",payment=new{id="100",status=Status}}}})});
 }
 }
 public static async Task Run(){
 const string secret="test-only";
 var manifest="id:123;request-id:request;ts:1700000000;";
 var digest=Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret),Encoding.UTF8.GetBytes(manifest)));
 string header="ts=1700000000,v1="+digest;
 if(!Settlement.Authentic(secret,"123","request",header,1700000000)||Settlement.Authentic(secret,"123","request",header,1700001000)||Settlement.Authentic(secret,"999","request",header,1700000000))throw new Exception("Webhook");
 Office.Local=true;
 using var db=Office.ForChecks();
 var api=new API();
 using var http=new HttpClient(api);
 var cfg=new ConfigurationBuilder().Build();
 var service=new Settlement(http,cfg);
 var plan=new Item{Site="test",Secret="15000"};
 var link=new Item{Parent=plan.Id,Site="test",Secret="test"};
 async Task Check(string status){
 await service.Refresh(db,plan,link,default);
 if(db.Rows.Single(x=>x.Kind=="Parcelas").Status!=status)throw new Exception("Conciliação");
 }
 await Check("Paga");await Check("Paga");
 api.Status="refunded";await Check("Estornada");
 api.Amount=250;await Check("Valor divergente");
 Console.WriteLine("PASS webhook, repetição, estorno e divergência");
 if(await FilesGuard.Clean("arquivo"u8.ToArray(),cfg,false))throw new Exception("Sem antivírus");
 using var rootKey=RSA.Create(2048);
 var rootRequest=new CertificateRequest("CN=Test Root",rootKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
 rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
 rootRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign,true));
 var now=DateTimeOffset.UtcNow;
 using var root=rootRequest.CreateSelfSigned(now.AddDays(-1),now.AddDays(2));
 using var key=RSA.Create(2048);
 var req=new CertificateRequest("CN=Test User",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
 req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature,true));
 using var leaf=req.Create(root,now.AddHours(-1),now.AddHours(2),RandomNumberGenerator.GetBytes(16));
 using var signer=leaf.CopyWithPrivateKey(key);
 var original=Signatures.Original(plan);
 var cms=new SignedCms(new ContentInfo(original),true);
 cms.ComputeSignature(new CmsSigner(signer){IncludeOption=X509IncludeOption.EndCertOnly},true);
 var data=cms.Encode();
 var thumb=signer.GetCertHashString(HashAlgorithmName.SHA256);
 if(!Signatures.Verify(original,data,thumb,root)||Signatures.Verify("outro"u8.ToArray(),data,thumb,root)||Signatures.Verify(original,data,"outro",root))throw new Exception("Assinatura");
 Console.WriteLine("PASS certificado efêmero, conteúdo alterado, signatário incorreto e bloqueio sem antivírus");
 }
}
