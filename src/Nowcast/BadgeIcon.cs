using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Nowcast {
 public sealed class BadgeIcon:Grid {
  readonly Image image=new Image {Stretch=Stretch.Uniform};
  readonly TextBlock fallback=new TextBlock {FontSize=20,Foreground=Brushes.Silver,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  static readonly HttpClient Http=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false}) {Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=524288};
  static readonly SemaphoreSlim Gate=new SemaphoreSlim(4);
  static readonly object Sync=new object();
  static readonly Dictionary<string,BitmapSource> Memory=new Dictionary<string,BitmapSource>();
  static readonly Queue<string> Order=new Queue<string>();
  static readonly Dictionary<string,DateTime> Failures=new Dictionary<string,DateTime>();
  static DateTime retryAfter;
  CancellationTokenSource loading;
  internal static string Folder {get{return Path.Combine(Log.Folder,"badges","icons");}}
  internal static Func<string,CancellationToken,Task<byte[]>> Fetch=Download;
  static BadgeIcon(){ServicePointManager.FindServicePoint(new Uri("https://cdn.discordapp.com")).ConnectionLimit=4;}
  public BadgeIcon(){Width=Height=40;ClipToBounds=true;Background=new SolidColorBrush(Color.FromRgb(40,40,40));Children.Add(fallback);Children.Add(image);Loaded+=delegate{Bind();};DataContextChanged+=delegate{Bind();};Unloaded+=delegate{Cancel();};}
  void Cancel(){if(loading!=null){loading.Cancel();loading.Dispose();loading=null;}}
  async void Bind(){
   Cancel();image.Source=null;var game=DataContext as BadgeGame;
   fallback.Text=game==null||string.IsNullOrEmpty(game.Name)?"?":System.Globalization.StringInfo.GetNextTextElement(game.Name).ToUpperInvariant();
   if(!IsLoaded||game==null||game.IconUrl==null)return;
   var request=new CancellationTokenSource();loading=request;var token=request.Token;
   try {var bitmap=await Load(game,token);if(!token.IsCancellationRequested&&loading==request)image.Source=bitmap;}
   catch(OperationCanceledException){}catch(Exception error){Log.Write("Game icon: "+error.GetType().Name);}
  }
  internal static async Task<BitmapSource> Load(BadgeGame game,CancellationToken token){
   token.ThrowIfCancellationRequested();string key=game.Id+"-"+game.IconHash,file=Path.Combine(Folder,key+".png");BitmapSource bitmap;
   lock(Sync){if(Memory.TryGetValue(key,out bitmap))return bitmap;}
   bitmap=await Task.Run(()=>Read(file),token);if(bitmap!=null){Remember(key,bitmap);return bitmap;}
   if(Program.Offline||game.IconUrl==null)return null;
   lock(Sync){DateTime until;if(Failures.TryGetValue(key,out until)&&until>DateTime.UtcNow)return null;}
   await Task.Delay(90,token);
   for(int attempt=0;attempt<3;attempt++){
    TimeSpan delay;lock(Sync)delay=retryAfter-DateTime.UtcNow;
    if(delay>TimeSpan.Zero)await Task.Delay(delay,token);
    await Gate.WaitAsync(token);
    try {
     lock(Sync)delay=retryAfter-DateTime.UtcNow;if(delay>TimeSpan.Zero)await Task.Delay(delay,token);
     token.ThrowIfCancellationRequested();lock(Sync){if(Memory.TryGetValue(key,out bitmap))return bitmap;}
     var bytes=await Fetch(game.IconUrl,token);token.ThrowIfCancellationRequested();bitmap=Decode(bytes);
     await Task.Run(()=>{token.ThrowIfCancellationRequested();Directory.CreateDirectory(Folder);File.WriteAllBytes(file,bytes);},token);
     Remember(key,bitmap);return bitmap;
    }catch(OperationCanceledException){throw;}
    catch(MissingIconException){lock(Sync){if(Failures.Count>1024)Failures.Clear();Failures[key]=DateTime.UtcNow.AddMinutes(10);}return null;}
    catch {if(attempt==2){lock(Sync){if(Failures.Count>1024)Failures.Clear();Failures[key]=DateTime.UtcNow.AddSeconds(15);}return null;}}
    finally{Gate.Release();}
    await Task.Delay(300*(attempt+1),token);
   }
   return null;
  }
  static void Remember(string key,BitmapSource bitmap){lock(Sync){if(!Memory.ContainsKey(key)){while(Memory.Count>=512&&Order.Count>0)Memory.Remove(Order.Dequeue());Order.Enqueue(key);}Memory[key]=bitmap;Failures.Remove(key);}}
  static BitmapSource Read(string file){try{if(!File.Exists(file))return null;var info=new FileInfo(file);if(info.Length>524288||info.Length<1)throw new InvalidDataException();return Decode(File.ReadAllBytes(file));}catch{try{File.Delete(file);}catch{}return null;}}
  static BitmapSource Decode(byte[] bytes){if(bytes==null||bytes.Length==0||bytes.Length>524288)throw new InvalidDataException();var bitmap=new BitmapImage();using(var input=new MemoryStream(bytes)){bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=64;bitmap.StreamSource=input;bitmap.EndInit();bitmap.Freeze();}return bitmap;}
  sealed class MissingIconException:Exception{}
  static async Task<byte[]> Download(string url,CancellationToken token){
   using(var response=await Http.GetAsync(url,HttpCompletionOption.ResponseContentRead,token)){
    if(response.StatusCode==HttpStatusCode.NotFound||response.StatusCode==HttpStatusCode.Gone)throw new MissingIconException();
    if((int)response.StatusCode==429){var header=response.Headers.RetryAfter;double seconds=header!=null&&header.Delta.HasValue?header.Delta.Value.TotalSeconds:header!=null&&header.Date.HasValue?(header.Date.Value-DateTimeOffset.UtcNow).TotalSeconds:3;lock(Sync)retryAfter=DateTime.UtcNow.AddSeconds(Math.Max(1,Math.Min(60,seconds)));throw new HttpRequestException("CDN rate limit");}
    response.EnsureSuccessStatusCode();return await response.Content.ReadAsByteArrayAsync();
   }
  }
  internal static void ClearCache(){lock(Sync){Memory.Clear();Order.Clear();Failures.Clear();retryAfter=DateTime.MinValue;}if(!Directory.Exists(Folder))return;foreach(var path in Directory.GetFiles(Folder,"*.png"))if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path),"^[0-9]{1,24}-[a-f0-9]{32}\\.png$"))File.Delete(path);}
 }
}
