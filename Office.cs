using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Text.RegularExpressions;

class Office(DbContextOptions<Office> options):DbContext(options){
 public static bool Local;
 internal static Office ForChecks()=>new Office(new DbContextOptionsBuilder<Office>().UseNpgsql("Host=localhost").Options){memory=new()};
 List<Item>? memory;
 public IQueryable<Item> Rows=>Local?(memory??=File.Exists("data/demo.json")?System.Text.Json.JsonSerializer.Deserialize<List<Item>>(File.ReadAllText("data/demo.json"))!:new()).AsQueryable():Items;
 public void Add(Item x){if(Local){_=Rows;memory!.Add(x);}else Items.Add(x);}
 public void Remove(Item x){if(Local)memory!.Remove(x);else Items.Remove(x);}
 public void Seed(params Item[] items){foreach(var x in items)Add(x);}
 public async Task Commit(){
 if(!Local){
 foreach(var e in ChangeTracker.Entries<Item>().Where(e=>e.State==EntityState.Modified).ToArray())e.Entity.Version++;
 await SaveChangesAsync();return;
 }
 if(memory!.GroupBy(x=>(x.Site,x.Kind,x.Key)).Any(g=>g.Count()>1))throw new DbUpdateException();
 Directory.CreateDirectory("data");
 await File.WriteAllTextAsync("data/demo.tmp",System.Text.Json.JsonSerializer.Serialize(memory));
 File.Move("data/demo.tmp","data/demo.json",true);
 }
 public DbSet<Item> Items=>Set<Item>();
 protected override void OnModelCreating(ModelBuilder m){
 m.Entity<Item>().HasIndex(x=>new{x.Site,x.Kind,x.Key}).IsUnique();
 }
}
[DbContext(typeof(Office)),Migration("20261223000100_Initial")]
class Initial:Migration{
 protected override void Up(MigrationBuilder m)=>m.Sql("""
 CREATE TABLE "Items" ("Id" uuid PRIMARY KEY,"Site" text NOT NULL,"Kind" text NOT NULL,"Key" text NOT NULL,"Title" text NOT NULL,"Body" text NOT NULL,"Owner" text NOT NULL,"Status" text NOT NULL,"Parent" uuid,"Date" text NOT NULL,"Created" timestamptz NOT NULL,"Secret" text NOT NULL,"Bytes" bytea);
 CREATE UNIQUE INDEX "IX_Items_Site_Kind_Key" ON "Items" ("Site","Kind","Key");
 CREATE INDEX scope ON "Items" ("Site","Owner","Parent");
 """);
 protected override void Down(MigrationBuilder m)=>m.Sql("DROP TABLE \"Items\"");
}
[DbContext(typeof(Office)),Migration("20261223000200_Operations")]
class Operations:Migration{
 protected override void Up(MigrationBuilder m)=>m.Sql("""
 ALTER TABLE "Items" ADD COLUMN "Settled" text NOT NULL DEFAULT '', ADD COLUMN "Source" uuid, ADD COLUMN "Priority" text NOT NULL DEFAULT '',
 ADD COLUMN "Minutes" integer NOT NULL DEFAULT 0, ADD COLUMN "Version" integer NOT NULL DEFAULT 0;
 CREATE INDEX tasks_by_date ON "Items" ("Site","Kind","Date");
 CREATE UNIQUE INDEX account_email ON "Items" ("Site","Key") WHERE "Kind" IN ('Clientes','Colaboradores');
 """);
 protected override void Down(MigrationBuilder m)=>m.Sql("""
 DROP INDEX account_email;
 DROP INDEX tasks_by_date;
 ALTER TABLE "Items" DROP COLUMN "Settled", DROP COLUMN "Source", DROP COLUMN "Priority", DROP COLUMN "Minutes", DROP COLUMN "Version";
 """);
}
class Item{
 public string Settled{get;set;}="";
 public Guid? Source{get;set;}
 public string Priority{get;set;}="";
 public int Minutes{get;set;}
 [System.ComponentModel.DataAnnotations.ConcurrencyCheck]
 public int Version{get;set;}
 public Guid Id{get;set;}=Guid.NewGuid();
 public string Site{get;set;}="";
 public string Kind{get;set;}="";
 public string Key{get;set;}=Guid.NewGuid().ToString();
 public string Title{get;set;}="";
 public string Body{get;set;}="";
 public string Owner{get;set;}="";
 public string Status{get;set;}="";
 public Guid? Parent{get;set;}
 public string Date{get;set;}="";
 public DateTime Created{get;set;}=DateTime.UtcNow;
 public string Secret{get;set;}="";
 public byte[]? Bytes{get;set;}
 public static bool Cnj(string s)=>Regex.IsMatch(s,"^[0-9]{20}$") && decimal.Parse(s[..7]+s[9..]+s[7..9])%97==1;
}
