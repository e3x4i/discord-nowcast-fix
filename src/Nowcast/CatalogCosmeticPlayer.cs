using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Nowcast {
 internal sealed class CatalogCosmeticPlayer {
  sealed class Layer {internal CosmeticCatalogLayer Spec;internal List<DiscordBannerMotion.Frame> Frames;internal Image Image;internal int Length;}
  readonly Border target;readonly Canvas canvas=new Canvas {IsHitTestVisible=false};readonly DispatcherTimer timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(33)};
  readonly Stopwatch clock=new Stopwatch();readonly List<Layer> layers=new List<Layer>();CosmeticCatalogItem item;int version;string id;
  readonly bool containFrame;
  internal CatalogCosmeticPlayer(Border target,bool containFrame=false) {
   this.containFrame=containFrame;
   this.target=target;timer.Tick+=delegate{Paint();};target.SizeChanged+=delegate{Paint();};
   target.IsVisibleChanged+=delegate{
    if(target.IsVisible&&layers.Count==0&&item!=null){var pending=item;Set(pending);}
    else if(target.IsVisible&&layers.Count>0){clock.Restart();timer.Start();}else timer.Stop();
   };
  }
  internal void Bind(string selected) {
   if(id==selected)return;id=selected;Set(string.IsNullOrEmpty(selected)?null:CosmeticCatalog.Installed(selected));
  }
  internal async void Set(CosmeticCatalogItem value) {
   int request=++version;timer.Stop();layers.Clear();canvas.Children.Clear();target.Child=null;item=value;
   if(value==null||!target.IsVisible)return;
   try {
    var decoded=await Task.Run(()=>value.Layers.Select(l=>new Layer {Spec=l,Frames=CosmeticsState.Decode(File.ReadAllBytes(CosmeticCatalog.LayerPath(value,l)),4000000)}).ToArray());
    target.Dispatcher.Invoke(new Action(delegate {
     if(request!=version)return;
     foreach(var layer in decoded.OrderBy(l=>l.Spec.Order).ThenBy(l=>l.Spec.Z)) {layer.Length=layer.Frames.Sum(f=>f.Delay);layer.Image=new Image {Stretch=Stretch.Fill,IsHitTestVisible=false};layers.Add(layer);canvas.Children.Add(layer.Image);}
     target.Child=canvas;clock.Restart();Paint();if(target.IsVisible)timer.Start();
    }));
   }catch(Exception error){Log.Write("Catalog cosmetic playback: "+error.GetType().Name);}
  }
  void Paint() {
   if(item==null||target.ActualWidth<1)return;
   double width=target.ActualWidth,height=target.ActualHeight;long elapsed=clock.ElapsedMilliseconds;
   foreach(var layer in layers) {
    long time=elapsed-layer.Spec.Start;int duration=layer.Spec.Duration>0?layer.Spec.Duration:Math.Max(100,layer.Length);
    if(time>=0&&layer.Spec.Loop)time%=duration+layer.Spec.LoopDelay;
    bool visible=time>=0&&(layer.Spec.Loop||time<duration)&&time<duration;
    layer.Image.Visibility=visible?Visibility.Visible:Visibility.Hidden;if(!visible)continue;
    int frameTime=(int)(time%Math.Max(1,layer.Length)),index=0;
    while(index+1<layer.Frames.Count&&frameTime>=layer.Frames[index].Delay){frameTime-=layer.Frames[index].Delay;index++;}
    layer.Image.Source=layer.Frames[index].Image;
    if(item.Kind=="frame") {
     double scale=width/(item.FrameWidth+(containFrame?item.OverflowX*2:0));layer.Image.Width=layer.Spec.Width*scale;layer.Image.Height=layer.Spec.Height*scale;
     Canvas.SetLeft(layer.Image,containFrame?0:-item.OverflowX*scale);Canvas.SetTop(layer.Image,layer.Spec.Anchor=="bottom"?height+(containFrame?0:item.OverflowBottom*scale)-layer.Image.Height:(containFrame?0:-item.OverflowTop*scale));
    } else {layer.Image.Width=width;layer.Image.Height=height;Canvas.SetLeft(layer.Image,0);Canvas.SetTop(layer.Image,0);}
   }
  }
 }
}
