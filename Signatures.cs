using System.Buffers.Binary;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

static class FilesGuard{
 public static async Task<bool> Clean(byte[] data,IConfiguration cfg,bool development){
 if(string.IsNullOrWhiteSpace(cfg["CLAM_HOST"]))return development;
 try{
 using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
 var token=timeout.Token;
 using var tcp=new TcpClient();
 await tcp.ConnectAsync(cfg["CLAM_HOST"]!,cfg.GetValue("CLAM_PORT",3310),token);
 await using var stream=tcp.GetStream();
 await stream.WriteAsync("zINSTREAM\0"u8.ToArray(),token);
 var size=new byte[4];
 for(int pos=0;pos<data.Length;pos+=65536){
 var length=Math.Min(65536,data.Length-pos);
 BinaryPrimitives.WriteInt32BigEndian(size,length);
 await stream.WriteAsync(size,token);
 await stream.WriteAsync(data.AsMemory(pos,length),token);
 }
 await stream.WriteAsync(new byte[4],token);
 byte[] reply=new byte[11];
 await stream.ReadExactlyAsync(reply,token);
 return reply.AsSpan().SequenceEqual("stream: OK\0"u8);
 }catch{return false;}
 }
}

static class Signatures{
 public static byte[] Original(Item contract)=>Encoding.UTF8.GetBytes($"Contrato {contract.Id:D}\nEscritório {contract.Site}\nCliente {contract.Owner}\n{contract.Title}\n\n{contract.Body}\n");
 internal static bool Verify(byte[] content,byte[] signature,string thumb,X509Certificate2? testRoot=null){
 try{
 var cms=new SignedCms(new ContentInfo(content),true);
 cms.Decode(signature);
 if(!cms.Detached||cms.SignerInfos.Count!=1)return false;
 var signer=cms.SignerInfos[0];var cert=signer.Certificate;
 if(cert==null||signer.DigestAlgorithm.Value is not ("2.16.840.1.101.3.4.2.1" or "2.16.840.1.101.3.4.2.2" or "2.16.840.1.101.3.4.2.3")
 ||cert.GetCertHashString(HashAlgorithmName.SHA256)!=thumb)return false;
 if(cert.Extensions.OfType<X509BasicConstraintsExtension>().Any(x=>x.CertificateAuthority))return false;
 if(!cert.Extensions.OfType<X509KeyUsageExtension>().Any(x=>(x.KeyUsages&(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.NonRepudiation))!=0))return false;
 cms.CheckSignature(true);
 using var chain=new X509Chain();
 chain.ChainPolicy.ExtraStore.AddRange(cms.Certificates);
 chain.ChainPolicy.RevocationMode=X509RevocationMode.Online;
 chain.ChainPolicy.RevocationFlag=X509RevocationFlag.ExcludeRoot;
 chain.ChainPolicy.UrlRetrievalTimeout=TimeSpan.FromSeconds(8);
 chain.ChainPolicy.DisableCertificateDownloads=true;
 if(testRoot!=null){
 chain.ChainPolicy.TrustMode=X509ChainTrustMode.CustomRootTrust;
 chain.ChainPolicy.CustomTrustStore.Add(testRoot);
 chain.ChainPolicy.RevocationMode=X509RevocationMode.NoCheck;
 }
 return chain.Build(cert);
 }catch{return false;}
 }
 public static void Map(WebApplication app,string site){
 app.MapGet("/contract/{id:guid}/{format}",async Task<IResult>(Guid id,string format,HttpContext c,Office db)=>{
 var name=c.User.Identity?.Name;
 if(!c.User.HasClaim("site",site)||name==null)return Results.Unauthorized();
 var item=db.Rows.SingleOrDefault(x=>x.Site==site&&x.Id==id&&x.Kind=="Contratos");
 if(item==null||!c.User.IsInRole("admin")&&(!c.User.IsInRole("cliente")||item.Owner!=name||item.Status is not ("Compartilhado" or "Leitura confirmada" or "Assinado")))return Results.NotFound();
 if(format!="original"&&(format!="p7s"||item.Bytes==null))return Results.NotFound();
 db.Add(new Item{Site=site,Kind="Auditoria",Title="Download de contrato · "+format,Body=name+" · "+id});
 await db.Commit();
 return format=="original"?Results.File(Original(item),"application/octet-stream",id+".txt"):Results.File(item.Bytes!,"application/pkcs7-signature",id+".p7s");
 });
 app.MapPost("/signature",async Task<IResult>(HttpContext c,Office db,IConfiguration cfg)=>{
 if(!c.User.HasClaim("site",site))return Results.Unauthorized();
 var f=await c.Request.ReadFormAsync();
 if(!Guid.TryParse(f["id"],out var id))return Results.BadRequest();
 var item=db.Rows.SingleOrDefault(x=>x.Site==site&&x.Kind=="Contratos"&&x.Id==id);
 if(item==null||item.Bytes!=null)return Results.NotFound();
 if(c.User.IsInRole("admin")){
 var fingerprint=f["fingerprint"].ToString().Replace(":","").Replace(" ","").ToUpperInvariant();
 if(!Regex.IsMatch(fingerprint,"^[A-F0-9]{64}$"))return Results.BadRequest("Informe a impressão SHA-256 do certificado verificado.");
 item.Secret=fingerprint;
 }else{
 if(!c.User.IsInRole("cliente")||item.Owner!=c.User.Identity?.Name||item.Status is not ("Compartilhado" or "Leitura confirmada"))return Results.NotFound();
 var file=f.Files.GetFile("signature");
 if(file==null||file.Length is 0 or >1000000)return Results.BadRequest("Envie a assinatura destacada de até 1 MB.");
 using var ms=new MemoryStream();await file.CopyToAsync(ms);var bytes=ms.ToArray();
 if(!await FilesGuard.Clean(bytes,cfg,app.Environment.IsDevelopment()))return Results.BadRequest("Arquivo bloqueado ou antivírus indisponível.");
 if(!Verify(Original(item),bytes,item.Secret))return Results.BadRequest("Assinatura, certificado ou cadeia de confiança inválida ou indisponível.");
 item.Bytes=bytes;item.Status="Assinado";item.Settled=DateTime.UtcNow.ToString("O");
 }
 db.Add(new Item{Site=site,Kind="Auditoria",Title=item.Bytes==null?"Vínculo de certificado":"Contrato assinado",Body=c.User.Identity!.Name+" · "+id+" · "+item.Secret});
 await db.Commit();return Results.Ok();
 }).RequireRateLimiting("form");
 }
}
