using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Nowcast {
 // Reserve the asset's declared overflow outside the card, not over its text.
 internal sealed class ProfileFrameHost {
  readonly Border outer,card;readonly CosmeticsPresenter cosmetics;
  internal Border Card { get { return card; } }
  internal ProfileFrameHost(Border outer,Grid content,CosmeticsPresenter cosmetics) {
   this.outer=outer;this.cosmetics=cosmetics;
   content.Children.Remove(cosmetics.ProfileFrameLayer);
   card=new Border {Background=outer.Background,BorderBrush=outer.BorderBrush,BorderThickness=outer.BorderThickness,CornerRadius=outer.CornerRadius};
   outer.Child=null;card.Child=content;
   var host=new Grid {Tag="ProfileFrameHost"};host.Children.Add(card);host.Children.Add(cosmetics.ProfileFrameLayer);
   outer.Background=null;outer.BorderBrush=null;outer.BorderThickness=new Thickness(0);outer.Child=host;
   outer.SizeChanged+=delegate {Reflow();};cosmetics.FrameChanged+=Reflow;Reflow();
  }
  void Reflow() {
   var item=cosmetics.FrameItem;double width=outer.ActualWidth;
   if(item==null||item.Kind!="frame"||width<1) {
    card.Margin=cosmetics.ProfileFrameLayer.Margin=new Thickness(0);card.Padding=new Thickness(0);return;
   }
   double scale=width/(item.FrameWidth+item.OverflowX*2.0);
   var margin=new Thickness(item.OverflowX*scale,item.OverflowTop*scale,item.OverflowX*scale,item.OverflowBottom*scale);
   card.Margin=margin;cosmetics.ProfileFrameLayer.Margin=margin;
   double bottom=item.Layers.Where(l=>l.Anchor=="bottom").Select(l=>Math.Max(0,l.Height-item.OverflowBottom)*scale).DefaultIfEmpty(0).Max();
   card.Padding=new Thickness(0,0,0,bottom>0?Math.Ceiling(bottom)+8:0);
  }
 }
}
