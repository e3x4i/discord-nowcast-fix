using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Nowcast
{
    internal sealed partial class Shell
    {
        private readonly System.Windows.Controls.Primitives.UniformGrid topTabs=new System.Windows.Controls.Primitives.UniformGrid { Columns=RailSections.Length };
        private readonly Grid topTabTrack=new Grid();
        private int pageDirection=1;
        private bool navMoveQueued;
        private string pendingNavName;
        private double indicatorTarget=double.NaN,indicatorWidth=double.NaN;
        private Grid studioAppearance;
        private StackPanel studioAppearancePreview;
        private Border studioAppearanceEditor;
        private void OpenCosmeticCatalog()
        {
            var window=new CosmeticCatalogWindow(this,item=> {
                if(item.Kind=="frame"){cosmeticsState.CatalogFrameId=item.Id;cosmeticsState.ProfileFrameFile=null;}
                else if(item.Kind=="effect"){cosmeticsState.CatalogEffectId=item.Id;cosmeticsState.EffectFile=null;}
                else {cosmeticsState.CatalogAvatarId=item.Id;cosmeticsState.DecorationFile=null;cosmeticsState.ShowDecoration=true;}
                cosmeticsState.Save();RefreshCosmetics();Notify("Застосовано: "+item.Name);
            });window.Show();
        }

        private void BuildTopNavigation(Grid root)
        {
            root.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            var header=new Grid { Margin=new Thickness(28,8,28,0) };
            header.RowDefinitions.Add(new RowDefinition { Height=new GridLength(62) });
            header.RowDefinitions.Add(new RowDefinition { Height=new GridLength(60) });
            root.Children.Add(header);
            var brand=new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
            var mark=new Border { Width=38,Height=38,CornerRadius=new CornerRadius(12),Background=Brush("Accent"),Margin=new Thickness(0,0,12,0) };
            var bars=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center };
            foreach(var height in new double[]{10,22,16,9})bars.Children.Add(new Border { Width=3,Height=height,CornerRadius=new CornerRadius(1.5),Background=new SolidColorBrush(Color.FromRgb(20,20,22)),Margin=new Thickness(1.5,0,1.5,0),VerticalAlignment=VerticalAlignment.Center });
            mark.Child=bars;brand.Children.Add(mark);
            var word=new StackPanel();
            word.Children.Add(new TextBlock { Text="nowcast",FontSize=24,FontWeight=FontWeights.SemiBold,Foreground=Brush("Ink"),LineHeight=28 });
            word.Children.Add(new TextBlock { Text="P R E S E N C E   S T U D I O",FontSize=8,Foreground=Brush("Muted"),LineHeight=15 });
            brand.Children.Add(word);header.Children.Add(brand);
            var accountHost=new Grid { HorizontalAlignment=HorizontalAlignment.Right,Width=210 };
            statusAdminNav=new Button { Visibility=Visibility.Collapsed };
            header.Children.Add(accountHost);BuildAccountDock(accountHost);
            Grid.SetRow(accountButton,0);accountButton.Margin=new Thickness(0,3,0,3);accountButton.MinHeight=48;
            accountButton.Background=Brush("Surface");accountButton.BorderBrush=Brush("Line");accountButton.BorderThickness=new Thickness(1);
            var scrolling=new ScrollViewer { Content=new Border { CornerRadius=new CornerRadius(14),Background=Brush("Sidebar"),Child=topTabTrack },VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,2,0,2) };
            Grid.SetRow(scrolling,1);header.Children.Add(scrolling);
            topTabTrack.Background=Brushes.Transparent;
            navIndicator=new Border { Height=2,Width=70,CornerRadius=new CornerRadius(2),Background=Brush("Accent"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,RenderTransform=navPosition,IsHitTestVisible=false,Margin=new Thickness(0,0,0,4) };
            topTabTrack.Children.Add(navIndicator);topTabTrack.Children.Add(topTabs);
            System.Windows.Controls.Panel.SetZIndex(navIndicator,1);
            foreach(var name in RailSections) {
                var key=name;
                var button=ActionButton("",()=>SelectSection(key));
                button.Style=(Style)FindResource("StudioTab");
                button.Tag=false;button.Margin=new Thickness(4,0,4,4);button.Padding=new Thickness(8,0,8,0);button.Height=42;button.VerticalAlignment=VerticalAlignment.Center;
                var label=new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
                label.Children.Add(UiIcons.Create(key,Brush("Muted"),15));
                label.Children.Add(new TextBlock { Text=key=="Мои статусы"?"Статусы":key,Margin=new Thickness(8,0,0,0),FontSize=12,LineHeight=18,Height=18,Foreground=Brush("Muted"),VerticalAlignment=VerticalAlignment.Center });
                button.Content=label;button.ToolTip=key;AutomationProperties.SetName(button,key);
                navigation[key]=button;topTabs.Children.Add(button);
            }
            topTabTrack.SizeChanged+=delegate { UpdateTopNavigation(section); };
        }

        private void BuildStudioAppearance(StackPanel page,Border card,Button import)
        {
            var form=new StackPanel();
            int index=page.Children.IndexOf(card);
            while(page.Children.Count>index+1) {
                var element=page.Children[index+1];page.Children.RemoveAt(index+1);
                if(element!=import)form.Children.Add(element);
            }
            page.Children.Remove(card);
            studioAppearancePreview=new StackPanel { VerticalAlignment=VerticalAlignment.Top };
            card.MaxWidth=double.PositiveInfinity;card.HorizontalAlignment=HorizontalAlignment.Stretch;card.Margin=new Thickness(0,0,0,12);
            studioAppearancePreview.Children.Add(card);studioAppearancePreview.Children.Add(import);
            var catalog=ActionButton("Каталог прикрас",OpenCosmeticCatalog,true);catalog.Margin=new Thickness(0,10,0,0);studioAppearancePreview.Children.Add(catalog);
            studioAppearanceEditor=new Border { Background=Brush("Surface"),BorderBrush=Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Padding=new Thickness(24),Child=form,VerticalAlignment=VerticalAlignment.Top };
            studioAppearance=new Grid();studioAppearance.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(340) });
            studioAppearance.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(24) });
            studioAppearance.ColumnDefinitions.Add(new ColumnDefinition());
            studioAppearance.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });studioAppearance.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
            studioAppearance.Children.Add(studioAppearancePreview);studioAppearance.Children.Add(studioAppearanceEditor);Grid.SetColumn(studioAppearanceEditor,2);
            page.MaxWidth=1600;page.HorizontalAlignment=HorizontalAlignment.Stretch;page.Children.Add(studioAppearance);
        }

        private void ReflowStudioAppearance()
        {
            if(studioAppearance==null)return;
            bool sideBySide=body.Width>=920;
            studioAppearance.Width=Math.Max(1,body.Width-40);
            var page=studioAppearance.Parent as StackPanel;
            if(page!=null)page.Width=studioAppearance.Width;
            studioAppearance.ColumnDefinitions[0].Width=sideBySide?new GridLength(340):new GridLength(1,GridUnitType.Star);
            studioAppearance.ColumnDefinitions[1].Width=new GridLength(sideBySide?24:0);
            studioAppearance.ColumnDefinitions[2].Width=sideBySide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(studioAppearanceEditor,sideBySide?2:0);Grid.SetRow(studioAppearanceEditor,sideBySide?0:1);
            studioAppearanceEditor.Margin=new Thickness(0,sideBySide?0:20,0,0);
            studioAppearancePreview.MaxWidth=sideBySide?double.PositiveInfinity:400;
            studioAppearancePreview.HorizontalAlignment=HorizontalAlignment.Left;
            studioAppearancePreview.Width=sideBySide?340:Math.Min(400,studioAppearance.Width);
        }

        private void UpdateTopNavigation(string name)
        {
            if(navIndicator==null)return;
            foreach(var entry in navigation) {
                bool active=entry.Key==name;
                var label=entry.Value.Content as StackPanel;
                if(label!=null && label.Children.Count>1)label.Children[1].Visibility=ActualWidth<1080 ? Visibility.Collapsed : Visibility.Visible;
                if(object.Equals(entry.Value.Tag,active?"active":"idle"))continue;
                entry.Value.Tag=active?"active":"idle";
                if(label!=null && label.Children.Count>1) {
                    label.Children.RemoveAt(0);
                    label.Children.Insert(0,UiIcons.Create(entry.Key,Brush(active?"Accent":"Muted"),15));
                    ((TextBlock)label.Children[1]).Foreground=Brush(active?"Ink":"Muted");
                }
            }
            pendingNavName=name;
            if(navMoveQueued)return;
            navMoveQueued=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate {navMoveQueued=false;MoveTopIndicator(pendingNavName);}));
        }

        private void MoveTopIndicator(string name)
        {
            Button selected;
            if(name==null || !navigation.TryGetValue(name,out selected)) { navIndicator.Visibility=Visibility.Collapsed;return; }
            navIndicator.Visibility=Visibility.Visible;
            if(selected.ActualWidth<1)return;
            var point=selected.TranslatePoint(new Point(0,0),topTabTrack);
            double before=navPosition.X,from=navIndicator.ActualWidth,to=selected.ActualWidth-24;
            if(!double.IsNaN(indicatorTarget) && Math.Abs(indicatorTarget-(point.X+12))<.5 && Math.Abs(indicatorWidth-to)<.5)return;
            bool initial=double.IsNaN(indicatorTarget);indicatorTarget=point.X+12;indicatorWidth=to;
            navPosition.BeginAnimation(TranslateTransform.YProperty,null);navPosition.Y=0;
            navPosition.BeginAnimation(TranslateTransform.XProperty,null);navPosition.X=point.X+12;
            navIndicator.BeginAnimation(FrameworkElement.WidthProperty,null);navIndicator.Width=to;
            if(!initial && MotionAllowed && Math.Abs(before-navPosition.X)>.5) {
                navPosition.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(before,navPosition.X,TimeSpan.FromMilliseconds(300)) { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut },FillBehavior=FillBehavior.Stop });
                navIndicator.BeginAnimation(FrameworkElement.WidthProperty,new DoubleAnimation(Math.Max(1,from),to,TimeSpan.FromMilliseconds(260)) { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut },FillBehavior=FillBehavior.Stop });
            }
        }

        private void RevealStudioPage(System.Windows.Controls.Panel panel)
        {
            panel.BeginAnimation(UIElement.OpacityProperty,null);panel.Opacity=1;
            var move=panel.RenderTransform as TranslateTransform;
            if(move==null || move.IsFrozen)panel.RenderTransform=move=new TranslateTransform();
            move.BeginAnimation(TranslateTransform.XProperty,null);move.BeginAnimation(TranslateTransform.YProperty,null);move.X=move.Y=0;
            if(!MotionAllowed)return;
            var ease=new CubicEase { EasingMode=EasingMode.EaseOut };
            panel.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(240)) { FillBehavior=FillBehavior.Stop });
            move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(24*pageDirection,0,TimeSpan.FromMilliseconds(340)) { EasingFunction=ease,FillBehavior=FillBehavior.Stop });
            move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(8,0,TimeSpan.FromMilliseconds(340)) { EasingFunction=ease,FillBehavior=FillBehavior.Stop });
        }
    }
}
