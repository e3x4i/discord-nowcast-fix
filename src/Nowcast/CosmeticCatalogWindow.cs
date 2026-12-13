using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Nowcast {
 internal sealed class CosmeticCatalogWindow:Window {
  readonly List<CosmeticCatalogItem> all;readonly TextBox search=new TextBox();readonly ComboBox kind=new ComboBox();
  readonly ListBox results=new ListBox();readonly TextBlock count=new TextBlock(),status=new TextBlock(),heading=new TextBlock(),description=new TextBlock();
  readonly Button apply=new Button {Content="Застосувати до профілю",IsEnabled=false};readonly Button more=new Button {Content="Показати ще"};
  readonly Border previewLayer=new Border {IsHitTestVisible=false};readonly CatalogCosmeticPlayer player;
  readonly Action<CosmeticCatalogItem> choose;readonly DispatcherTimer debounce=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(180)};
  CancellationTokenSource loading;CosmeticCatalogItem ready;int shown=80,version;
  internal CosmeticCatalogWindow(Shell owner,Action<CosmeticCatalogItem> choose) {
UiLanguage.Observe(this);
   this.choose=choose;Owner=owner;Title="Каталог прикрас · Nowcast";Width=1000;Height=760;MinWidth=800;MinHeight=600;WindowStartupLocation=WindowStartupLocation.CenterOwner;
   Resources.MergedDictionaries.Add(owner.Resources);Background=(Brush)Resources["Workspace"];Foreground=(Brush)Resources["Ink"];FontFamily=new FontFamily("Segoe UI");FontSize=13;
   all=CosmeticCatalog.All();player=new CatalogCosmeticPlayer(previewLayer);
   var root=new Grid {Margin=new Thickness(24)};root.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition());root.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});Content=root;
   var top=new StackPanel();top.Children.Add(new TextBlock {Text="Знайди свою прикрасу",FontSize=27,FontWeight=FontWeights.SemiBold});
   top.Children.Add(new TextBlock {Text="Обери рамку або ефект — програма завантажить шари й збереже їх локально.",Foreground=(Brush)Resources["Muted"],Margin=new Thickness(0,5,0,18)});root.Children.Add(top);
   var filters=new Grid {Margin=new Thickness(0,0,0,14)};filters.ColumnDefinitions.Add(new ColumnDefinition());filters.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(210)});
   search.MinHeight=40;search.ToolTip="Назва або колекція: Roses, Snow, Anime…";search.Margin=new Thickness(0,0,12,0);
   var searchBox=new Grid();searchBox.Children.Add(search);var placeholder=new TextBlock {Text="Пошук: назва або колекція…",IsHitTestVisible=false,Foreground=(Brush)Resources["Muted"],Margin=new Thickness(12,0,24,0),VerticalAlignment=VerticalAlignment.Center};searchBox.Children.Add(placeholder);filters.Children.Add(searchBox);
   search.TextChanged+=delegate{placeholder.Visibility=string.IsNullOrEmpty(search.Text)?Visibility.Visible:Visibility.Collapsed;};
   kind.Items.Add("Рамки профілю");kind.Items.Add("Ефекти профілю");kind.Items.Add("Рамки аватара");kind.Items.Add("Усі прикраси");kind.SelectedIndex=0;Grid.SetColumn(kind,1);filters.Children.Add(kind);Grid.SetRow(filters,1);root.Children.Add(filters);
   var body=new Grid();body.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(350)});body.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(22)});body.ColumnDefinitions.Add(new ColumnDefinition());Grid.SetRow(body,2);root.Children.Add(body);
   var list=new Grid();list.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});list.RowDefinitions.Add(new RowDefinition());list.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});list.Children.Add(count);
   results.Background=Brushes.Transparent;results.BorderThickness=new Thickness(0);results.Margin=new Thickness(0,8,0,6);Grid.SetRow(results,1);list.Children.Add(results);Grid.SetRow(more,2);list.Children.Add(more);body.Children.Add(list);
   var right=new StackPanel();Grid.SetColumn(right,2);body.Children.Add(new ScrollViewer {Content=right,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});Grid.SetColumn(body.Children[body.Children.Count-1],2);
   heading.Text="Обери прикрасу зліва";heading.FontSize=20;heading.FontWeight=FontWeights.SemiBold;right.Children.Add(heading);description.TextWrapping=TextWrapping.Wrap;description.Margin=new Thickness(0,5,0,18);description.Foreground=(Brush)Resources["Muted"];right.Children.Add(description);
   var card=new Grid {Width=260,Height=350,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(20,30,20,20)};
   var cardBody=new Border {Background=(Brush)Resources["Surface"],CornerRadius=new CornerRadius(16),BorderBrush=(Brush)Resources["Line"],BorderThickness=new Thickness(1)};card.Children.Add(cardBody);
   var sample=new StackPanel();sample.Children.Add(new Border {Height=90,Background=(Brush)Resources["Raised"],CornerRadius=new CornerRadius(16,16,0,0)});
   sample.Children.Add(new Border {Width=64,Height=64,CornerRadius=new CornerRadius(32),Background=(Brush)Resources["Line"],HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(20,-25,0,0),Child=new TextBlock {Text="N",FontSize=27,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}});
   sample.Children.Add(new TextBlock {Text="Твій профіль",FontSize=20,Margin=new Thickness(20,16,20,4),FontWeight=FontWeights.SemiBold});sample.Children.Add(new TextBlock {Text="Передогляд у Nowcast",Margin=new Thickness(20,0,20,0),Foreground=(Brush)Resources["Muted"]});card.Children.Add(sample);card.Children.Add(previewLayer);right.Children.Add(card);
   status.TextWrapping=TextWrapping.Wrap;status.Margin=new Thickness(0,6,0,12);right.Children.Add(status);apply.Style=(Style)Resources["Primary"];apply.HorizontalAlignment=HorizontalAlignment.Right;apply.MinWidth=270;apply.Margin=new Thickness(0,12,0,0);Grid.SetRow(apply,3);root.Children.Add(apply);
   var foot=new TextBlock {Text="Локальний каталог • ресурси завантажуються при виборі • джерело: decor.gg • оформлення лише в Nowcast",FontSize=11,TextWrapping=TextWrapping.Wrap,Foreground=(Brush)Resources["Muted"],Margin=new Thickness(0,14,0,0)};Grid.SetRow(foot,4);root.Children.Add(foot);
   debounce.Tick+=delegate{debounce.Stop();shown=80;Filter();};search.TextChanged+=delegate{debounce.Stop();debounce.Start();};kind.SelectionChanged+=delegate{shown=80;Filter();};more.Click+=delegate{shown+=80;Filter();};
   results.SelectionChanged+=delegate{Select();};apply.Click+=delegate{if(ready!=null){choose(ready);status.Text="Збережено й застосовано: "+ready.Name;}};
   Closed+=delegate{version++;if(loading!=null)loading.Cancel();debounce.Stop();player.Set(null);};Filter();
  }
  internal static IEnumerable<CosmeticCatalogItem> Search(IEnumerable<CosmeticCatalogItem> items,string query,string type) {
   var words=(query??"").Trim().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
   return items.Where(i=>(type==null||i.Kind==type)&&words.All(w=>(i.Name+" "+i.Collection+" "+i.Description).IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0));
  }
  void Filter() {
   string type=kind.SelectedIndex==0?"frame":kind.SelectedIndex==1?"effect":kind.SelectedIndex==2?"avatar":null;
   var items=Search(all,search.Text,type).ToArray();results.Items.Clear();
   foreach(var item in items.Take(shown)) {
    var label=new StackPanel {Margin=new Thickness(8,7,8,7)};label.Children.Add(new TextBlock {Text=item.Name,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
    label.Children.Add(new TextBlock {Text=item.Collection+(CosmeticCatalog.Installed(item.Id)!=null?" · збережено":""),FontSize=11,Foreground=(Brush)Resources["Muted"]});
    results.Items.Add(new ListBoxItem {Content=label,Tag=item,Style=(Style)Resources["CosmeticCatalogItem"],HorizontalContentAlignment=HorizontalAlignment.Stretch});
   }
   count.Text="Знайдено: "+items.Length+" • показано: "+Math.Min(shown,items.Length);more.Visibility=items.Length>shown?Visibility.Visible:Visibility.Collapsed;
  }
  async void Select() {
   int request=++version;if(loading!=null)loading.Cancel();ready=null;apply.IsEnabled=false;player.Set(null);
   var selected=results.SelectedItem as ListBoxItem;if(selected==null)return;var item=(CosmeticCatalogItem)selected.Tag;
   loading=new CancellationTokenSource();var token=loading.Token;heading.Text=item.Name;description.Text=item.Collection;status.Text="Завантаження передогляду…";
   try {
    var downloaded=await CosmeticCatalog.Install(item,new Progress<string>(message=>{if(request==version)status.Text=message;}),token);
    if(request!=version)return;ready=downloaded;apply.IsEnabled=true;player.Set(downloaded);status.Text="Збережено локально. Можна застосувати й користуватись офлайн.";
   }catch(OperationCanceledException){}catch(Exception error){if(request==version)status.Text="Не вдалося завантажити прикрасу. Перевір інтернет і спробуй іншу.";Log.Write("Cosmetic catalog download: "+error.GetType().Name);}
  }
 }
}

