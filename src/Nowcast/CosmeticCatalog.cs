using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Nowcast {
 public sealed class CosmeticCatalogLayer {
  public string Url {get;set;} public string File {get;set;} public string Anchor {get;set;}
  public int Order {get;set;} public int Start {get;set;} public int Duration {get;set;}
  public bool Loop {get;set;} public int LoopDelay {get;set;} public int Z {get;set;}
  public int Width {get;set;} public int Height {get;set;}
 }
 public sealed class CosmeticCatalogItem {
  public string Id {get;set;} public string Name {get;set;} public string Kind {get;set;} public string Collection {get;set;} public string Description {get;set;}
  public int FrameWidth {get;set;} public int OverflowTop {get;set;} public int OverflowBottom {get;set;} public int OverflowX {get;set;}
  public List<CosmeticCatalogLayer> Layers {get;set;}
 }
 public sealed class CosmeticCatalogData {public string Source {get;set;}public string Updated {get;set;}public List<CosmeticCatalogItem> Items {get;set;}}
 internal static class CosmeticCatalog {
  static readonly HttpClient Http=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false}) {Timeout=TimeSpan.FromSeconds(35),MaxResponseContentBufferSize=8388608};
  static readonly JavaScriptSerializer Json=new JavaScriptSerializer {MaxJsonLength=4000000};
  internal static readonly string Root=Path.Combine(Log.Folder,"collectibles");
  internal static List<CosmeticCatalogItem> All() {
   var data=Json.Deserialize<CosmeticCatalogData>(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","cosmetics-catalog.json")));
   return (data.Items??new List<CosmeticCatalogItem>()).Where(Valid).ToList();
  }
  internal static bool ValidUrl(string url) {
   Uri value;if(!Uri.TryCreate(url,UriKind.Absolute,out value)||value.Scheme!="https"||!value.IsDefaultPort||value.UserInfo!=""||value.Query!=""||value.Fragment!="")return false;
   return value.Host=="decor.gg"&&Regex.IsMatch(value.AbsolutePath,"^/media/[a-f0-9]{16}\\.png$")
    || value.Host=="cdn.discordapp.com"&&Regex.IsMatch(value.AbsolutePath,"^/avatar-decoration-presets/(a_)?[a-f0-9]{32}\\.png$");
  }
  internal static bool Valid(CosmeticCatalogItem item) {
   return item!=null&&Regex.IsMatch(item.Id??"","^[-a-z0-9]{1,120}$")&&(item.Kind=="frame"||item.Kind=="effect"||item.Kind=="avatar")
    &&!string.IsNullOrWhiteSpace(item.Name)&&item.Layers!=null&&item.Layers.Count>0&&item.Layers.Count<=12
    &&item.FrameWidth>0&&item.FrameWidth<=4096&&item.Layers.All(l=>l!=null&&ValidUrl(l.Url)&&l.Start>=0&&l.Start<=120000&&l.Duration>=0&&l.Duration<=120000&&l.LoopDelay>=0&&l.LoopDelay<=120000);
  }
  internal static string Folder(string id) {if(!Regex.IsMatch(id??"","^[-a-z0-9]{1,120}$"))throw new InvalidDataException("Invalid cosmetic identifier");return Path.Combine(Root,id);}
  internal static string LayerPath(CosmeticCatalogItem item,CosmeticCatalogLayer layer) {
   if(!Regex.IsMatch(layer.File??"","^layer-[0-9]{1,2}\\.png$"))throw new InvalidDataException("Invalid asset filename");return Path.Combine(Folder(item.Id),layer.File);
  }
  internal static CosmeticCatalogItem Installed(string id) {
   if(string.IsNullOrEmpty(id))return null;
   try {
    var path=Path.Combine(Folder(id),"item.json");if(!System.IO.File.Exists(path))return null;
    var item=Json.Deserialize<CosmeticCatalogItem>(System.IO.File.ReadAllText(path));
    if(!Valid(item)||item.Id!=id||item.Layers.Any(l=>!System.IO.File.Exists(LayerPath(item,l))))return null;return item;
   }catch(Exception error){Log.Write("Cosmetic cache: "+error.GetType().Name);return null;}
  }
  internal static async Task<byte[]> Download(string url,CancellationToken cancel) {
   if(!ValidUrl(url))throw new InvalidDataException("Unsupported catalog asset URL");
   using(var response=await Http.GetAsync(url,cancel)){response.EnsureSuccessStatusCode();var bytes=await response.Content.ReadAsByteArrayAsync();
    if(bytes.Length>8388608||bytes.Length<33||bytes[0]!=137||bytes[1]!=80||bytes[2]!=78||bytes[3]!=71)throw new InvalidDataException("Invalid PNG asset");
    int width=PngAnimation.Number(bytes,16),height=PngAnimation.Number(bytes,20);if(width<1||height<1||width>4096||height>4096)throw new InvalidDataException("Asset dimensions exceed limit");return bytes;
   }
  }
  internal static async Task<CosmeticCatalogItem> Install(CosmeticCatalogItem item,IProgress<string> progress,CancellationToken cancel) {
   if(!Valid(item))throw new InvalidDataException("Invalid catalog entry");
   var cached=Installed(item.Id);if(cached!=null)return cached;
   var copy=Json.Deserialize<CosmeticCatalogItem>(Json.Serialize(item));
   Directory.CreateDirectory(Root);var stage=Folder(item.Id)+".partial-"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(stage);
   try {
    long total=0;
    for(int i=0;i<copy.Layers.Count;i++) {
     cancel.ThrowIfCancellationRequested();if(progress!=null)progress.Report("Завантаження шару "+(i+1)+" / "+copy.Layers.Count);
     var bytes=await Download(copy.Layers[i].Url,cancel);total+=bytes.Length;if(total>67108864)throw new InvalidDataException("Cosmetic exceeds download limit");
     await Task.Run(()=>CosmeticsState.Decode(bytes,4000000),cancel);
     copy.Layers[i].Width=PngAnimation.Number(bytes,16);copy.Layers[i].Height=PngAnimation.Number(bytes,20);copy.Layers[i].File="layer-"+i+".png";
     System.IO.File.WriteAllBytes(Path.Combine(stage,copy.Layers[i].File),bytes);
    }
    cancel.ThrowIfCancellationRequested();System.IO.File.WriteAllText(Path.Combine(stage,"item.json"),Json.Serialize(copy));
    var destination=Folder(copy.Id);
    if(Directory.Exists(destination))Directory.Move(destination,destination+".old-"+Guid.NewGuid().ToString("N"));
    Directory.Move(stage,destination);return copy;
   }finally {if(Directory.Exists(stage)&&Path.GetFullPath(stage).StartsWith(Path.GetFullPath(Root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))Directory.Delete(stage,true);}
  }
 }
}
