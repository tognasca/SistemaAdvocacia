using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;

static class WorkBoard{
 public static readonly string[] Kinds=["Colaboradores","Tarefas","Mover","Horas","Despesas","Baixa","Delegar","Gerar prazo"];
 static readonly string[] Stages=["Pendente","Em andamento","Em revisão","Concluída"];
 static readonly string[] Priorities=["Normal","Alta","Urgente"];
 static bool DateTimeLocal(string value)=>DateTime.TryParseExact(value,"yyyy-MM-ddTHH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out _);
 static bool Day(string value)=>DateOnly.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _);

 public static async Task<IResult> Save(Office db,string site,string actor,bool manager,IFormCollection form){
 string V(string k)=>form[k].ToString().Trim();
 var kind=V("kind");
 if(!manager&&kind is not ("Mover" or "Horas"))return Results.Unauthorized();
 var scope=db.Rows.Where(x=>x.Site==site);
 Item? Lookup(string field){
 if(!Guid.TryParse(V(field),out var id))return null;
 return scope.SingleOrDefault(x=>x.Id==id);
 }
 bool IsActive(string name)=>name=="admin"||scope.Any(x=>x.Kind=="Colaboradores"&&x.Key==name&&x.Status=="Ativo");
 var row=new Item{Site=site,Kind=kind,Title=V("title"),Body=V("body"),Date=V("date"),Owner=V("owner")};
 var note=kind;
 if(kind is "Colaboradores" or "Tarefas" or "Despesas" or "Gerar prazo" &&row.Title.Length is 0 or >200)
 return Results.BadRequest("Informe um título com até 200 caracteres.");
 switch(kind){
 case "Colaboradores":{
 var email=V("email").ToLowerInvariant();
 if(!System.Net.Mail.MailAddress.TryCreate(email,out var addr)||addr.Address!=email||V("password").Length<12)
 return Results.BadRequest("Confira o e-mail e use ao menos 12 caracteres na senha.");
 if(scope.Any(x=>(x.Kind=="Clientes"||x.Kind=="Colaboradores")&&x.Key==email))return Results.Conflict("E-mail já utilizado.");
 row.Key=email;row.Status="Ativo";row.Secret=new PasswordHasher<string>().HashPassword(email,V("password"));
 row.Owner="";row.Date="";db.Add(row);break;
 }
 case "Tarefas":
 case "Gerar prazo":{
 if(!DateTimeLocal(row.Date))return Results.BadRequest("Informe data e hora.");
 var proc=Lookup("parent");
 var source=Lookup("source");
 if(V("source")!=""){
 if(source==null||source.Kind is not ("Publicações" or "Movimentos" or "Prazos"))return Results.BadRequest("Origem inválida.");
 row.Source=source.Id;row.Parent=source.Parent;
 if(source.Kind=="Publicações"&&source.Status!="Tratada")source.Status="Em análise";
 }else{
 if(V("parent")!=""&&proc?.Kind!="Processos")return Results.BadRequest("Processo inválido.");
 row.Parent=proc?.Id;
 }
 if(kind=="Gerar prazo"){
 if(source==null||source.Kind=="Prazos")return Results.BadRequest("Selecione uma publicação ou movimento.");
 row.Kind="Prazos";row.Owner=source.Owner;row.Status="Em revisão";
 row.Key=source.Id+"/"+row.Date+"/"+row.Title;
 }else{
 if(!IsActive(row.Owner)||!Priorities.Contains(V("priority")))return Results.BadRequest("Verifique o responsável e a prioridade.");
 row.Priority=V("priority");row.Status=Stages[0];
 if(source!=null)row.Key=source.Id+"/"+row.Title+"/"+row.Date;
 }
 db.Add(row);break;
 }
 case "Mover":
 case "Delegar":
 case "Horas":{
 var task=Lookup("id");
 if(task?.Kind!="Tarefas"||!manager&&task.Owner!=actor)return Results.NotFound();
 if(!int.TryParse(V("version"),out var version)||task.Version!=version)return Results.Conflict("Tarefa alterada. Atualize o quadro.");
 if(kind=="Mover"){
 var stage=V("status");
 if(!Stages.Contains(stage)||!manager&&(stage==Stages[3]||task.Status==Stages[3]))return Results.BadRequest("Somente a gestão pode concluir ou reabrir.");
 note+=" "+task.Status+" → "+stage;
 task.Status=stage;
 }else if(kind=="Delegar"){
 if(!IsActive(row.Owner)||!DateTimeLocal(row.Date)||!Priorities.Contains(V("priority")))return Results.BadRequest("Revise a atribuição.");
 note+=$" {task.Owner} → {row.Owner} · {task.Date} → {row.Date}";
 task.Owner=row.Owner;task.Priority=V("priority");task.Date=row.Date;
 }else{
 if(!int.TryParse(V("minutes"),out var minutes)||minutes is <1 or >1440||!Day(row.Date)||string.IsNullOrEmpty(row.Body))return Results.BadRequest("Informe o serviço, data e minutos entre 1 e 1440.");
 row.Owner=actor;row.Title=task.Title;row.Source=task.Id;row.Minutes=minutes;row.Parent=task.Parent;row.Status="Registrado";
 db.Add(row);
 }
 if(kind!="Horas"){row=task;if(Office.Local)task.Version++;}
 break;
 }
 case "Despesas":{
 if(!long.TryParse(V("amount"),out var amount)||amount is <=0 or >100000000000||!Day(row.Date))return Results.BadRequest("Confira valor e vencimento.");
 if(V("parent")!=""){
 var proc=Lookup("parent");
 if(proc?.Kind!="Processos")return Results.BadRequest("Processo inválido.");
 row.Parent=proc.Id;
 }
 row.Owner=actor;row.Secret=amount.ToString();row.Status="Em aberto";db.Add(row);break;
 }
 case "Baixa":{
 var cost=Lookup("id");
 if(cost?.Kind!="Despesas"||cost.Status!="Em aberto"||V("status") is not ("Paga" or "Cancelada")||!Day(row.Date))return Results.BadRequest("Confira o lançamento.");
 cost.Status=V("status");cost.Settled=row.Date;row=cost;note+=" "+cost.Status;break;
 }
 default:return Results.BadRequest();
 }
 db.Add(new Item{Site=site,Kind="Auditoria",Title=note,Body=actor+" · "+row.Id});
 try{await db.Commit();return Results.Ok();}
 catch(DbUpdateException){return Results.Conflict("Registro duplicado ou alterado. Atualize a tela.");}
 }
}
