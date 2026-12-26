using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace Nowcast
{
    internal sealed partial class Shell
    {
        ComboBox badgeCategory,badgeStrategy;
        CheckBox badgeBeta,badgeCooldown,badgeJitter;
        TextBox badgeCooldownBatches,badgeCooldownSeconds;
        StackPanel badgeStudioSettings;

        Border BadgeCard(UIElement content) {return new Border {Background=Brush("Surface"),BorderBrush=Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Padding=new Thickness(20),Child=content};}
        void BuildBadgeStudio()
        {
            var page=Page("Значки");page.MaxWidth=1240;page.HorizontalAlignment=HorizontalAlignment.Stretch;
            var heading=TextLine("Игровая студия",28,false);heading.FontWeight=FontWeights.SemiBold;page.Children.Add(heading);
            page.Children.Add(TextLine("Вся библиотека Mimic, управление сессией и история — в одном месте.",13,true));
            var options=new BadgeOptions();
            try {BadgeRunner=new BadgeSession(BadgeFolder);badgeCatalogue=new BadgeCatalogue(BadgeFolder);string path=System.IO.Path.Combine(BadgeFolder,"options.json");if(File.Exists(path)&&new FileInfo(path).Length<100000)options=new JavaScriptSerializer().Deserialize<BadgeOptions>(File.ReadAllText(path))??options;}
            catch(Exception error){page.Children.Add(TextLine(error.Message,14,true));return;}
            foreach(string id in options.Selected??new List<string>())badgeSelection.Add(id);
            if(!options.BetaEnabled)options.Method="process";
            var workspace=new Grid {Margin=new Thickness(0,20,0,0)};workspace.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(300)});workspace.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});workspace.ColumnDefinitions.Add(new ColumnDefinition());page.Children.Add(workspace);
            var left=new StackPanel();var leftCard=BadgeCard(left);leftCard.VerticalAlignment=VerticalAlignment.Top;workspace.Children.Add(leftCard);
            var right=new StackPanel();var rightCard=BadgeCard(right);rightCard.VerticalAlignment=VerticalAlignment.Top;Grid.SetColumn(rightCard,2);workspace.Children.Add(rightCard);
            left.Children.Add(TextLine("РЕЖИМ СЕССИИ",11,true));
            badgeMode=new ComboBox {Margin=new Thickness(0,8,0,14)};badgeMode.Items.Add("Перебор игр");badgeMode.Items.Add("Накопление часов");badgeMode.SelectedIndex=options.Hours?1:0;left.Children.Add(badgeMode);Controls["badgeMode"]=badgeMode;
            var presets=new WrapPanel {Margin=new Thickness(0,0,0,10)};
            foreach(int hours in new[]{0,1,2,4,8}) {int minutes=hours*60;var button=DashboardAction(hours==0?"Без таймера":hours+" ч",()=>{badgeDuration.Text=minutes.ToString();});button.Padding=new Thickness(8,5,8,5);presets.Children.Add(button);}left.Children.Add(presets);
            var timerGrid=new Grid();timerGrid.ColumnDefinitions.Add(new ColumnDefinition());timerGrid.ColumnDefinitions.Add(new ColumnDefinition());timerGrid.RowDefinitions.Add(new RowDefinition());
            badgeDuration=BadgeNumber(timerGrid,0,0,"Свой таймер · минуты",options.DurationMinutes,"badgeDuration");badgeParallel=BadgeNumber(timerGrid,0,1,"Одновременно · 1–20",options.Parallel,"badgeParallel");left.Children.Add(timerGrid);
            var configGrid=new Grid();configGrid.ColumnDefinitions.Add(new ColumnDefinition());configGrid.ColumnDefinitions.Add(new ColumnDefinition());configGrid.RowDefinitions.Add(new RowDefinition());
            badgeHold=BadgeNumber(configGrid,0,0,"Удержание · секунды",options.HoldSeconds,"badgeHold");badgeLimit=BadgeNumber(configGrid,0,1,"Лимит игр",options.Limit,"badgeLimit");left.Children.Add(configGrid);
            left.Children.Add(TextLine("В режиме часов игры чередуются по одной каждые 30 минут. Таймер не считает паузу.",12,true));
            badgeState=TextLine("Сессия не запущена",18,false);badgeState.Margin=new Thickness(0,20,0,8);left.Children.Add(badgeState);Controls["badgeState"]=badgeState;
            badgeCounts=TextLine("",12,true);badgeCounts.TextWrapping=TextWrapping.Wrap;left.Children.Add(badgeCounts);
            badgeActive=TextLine("",12,true);badgeActive.TextWrapping=TextWrapping.Wrap;badgeActive.Margin=new Thickness(0,10,0,10);left.Children.Add(badgeActive);
            badgeProgress=new ProgressBar {Height=5,Minimum=0,Maximum=1,Foreground=Brush("Accent"),Margin=new Thickness(0,2,0,16)};left.Children.Add(badgeProgress);
            var actions=new WrapPanel();badgeStart=ActionButton("Запустить",StartBadgeSession,true);badgePause=ActionButton("Пауза",()=>{if(BadgeRunner.IsPaused)BadgeRunner.Resume();else BadgeRunner.Pause();RefreshBadges();});badgeStop=ActionButton("Остановить",StopBadgeSession);actions.Children.Add(badgeStart);actions.Children.Add(badgePause);actions.Children.Add(badgeStop);left.Children.Add(actions);
            left.Children.Add(TextLine("Сессия продолжает работать в трее.",12,true));
            var more=new Expander {Header="Настройки сессии",Margin=new Thickness(0,18,0,0)};badgeStudioSettings=new StackPanel {Margin=new Thickness(0,12,0,0)};more.Content=badgeStudioSettings;left.Children.Add(more);
            badgeBeta=new CheckBox {Content="Экспериментальные RPC / консоли",IsChecked=options.BetaEnabled};badgeStudioSettings.Children.Add(badgeBeta);
            badgeStudioSettings.Children.Add(TextLine("Показ RPC не гарантирует начисление значков Discord.",11,true));
            badgeStrategy=new ComboBox {Margin=new Thickness(0,8,0,12)};badgeStrategy.Items.Add("Нативные процессы");badgeStrategy.Items.Add("Нативные + RPC / консоли");badgeStrategy.Items.Add("Только RPC / консоли");badgeStrategy.SelectedIndex=options.Method=="rpc"?2:options.Method=="hybrid"?1:0;badgeStudioSettings.Children.Add(badgeStrategy);Controls["badgeStrategy"]=badgeStrategy;
            badgeSkip=new CheckBox {Content="Пропускать обработанные игры",IsChecked=options.SkipHistory};badgeAdult=new CheckBox {Content="Исключать игры 18+",IsChecked=options.ExcludeAdult};badgeCooldown=new CheckBox {Content="Смарт-перерывы",IsChecked=options.CooldownEnabled};badgeJitter=new CheckBox {Content="Небольшой разброс удержания",IsChecked=options.Jitter};
            foreach(var box in new[]{badgeSkip,badgeAdult,badgeCooldown,badgeJitter})badgeStudioSettings.Children.Add(box);
            var cooldownGrid=new Grid();cooldownGrid.ColumnDefinitions.Add(new ColumnDefinition());cooldownGrid.ColumnDefinitions.Add(new ColumnDefinition());cooldownGrid.RowDefinitions.Add(new RowDefinition());
            badgeCooldownBatches=BadgeNumber(cooldownGrid,0,0,"Каждые N серий",options.CooldownBatches,"badgeCooldownBatches");badgeCooldownSeconds=BadgeNumber(cooldownGrid,0,1,"Перерыв · секунды",options.CooldownSeconds,"badgeCooldownSeconds");badgeStudioSettings.Children.Add(cooldownGrid);
            badgeStudioSettings.Children.Add(ActionButton("Сохранить настройки",SaveBadgeStudioOptions));
            var history=new Expander {Header="История и кеш",Margin=new Thickness(0,16,0,0)};var historyPanel=new StackPanel {Margin=new Thickness(0,12,0,0)};history.Content=historyPanel;left.Children.Add(history);
            historyPanel.Children.Add(ActionButton("Импорт истории…",()=>{if(BadgeRunner.Busy)throw new InvalidOperationException("Сначала останови сессию.");var picker=new Microsoft.Win32.OpenFileDialog {Filter=UiLanguage.T("История JSON|*.json")};if(picker.ShowDialog(this)==true){BadgeRunner.History.Import(picker.FileName);RefreshBadges();FilterBadgeGames();}}));
            historyPanel.Children.Add(ActionButton("Экспорт истории…",()=>{var picker=new Microsoft.Win32.SaveFileDialog {Filter=UiLanguage.T("История JSON|*.json"),FileName="nowcast-badges-history.json"};if(picker.ShowDialog(this)==true)BadgeRunner.History.Export(picker.FileName);}));
            historyPanel.Children.Add(ActionButton("Очистить историю…",()=>{if(BadgeRunner.Busy)throw new InvalidOperationException("Сначала останови сессию.");if(new DeletePresetDialog(this,"Очистить историю?","Будет очищена только локальная история обработанных игр. Значки Discord не изменятся.","Очистить историю").ShowDialog()==true){BadgeRunner.History.Clear();RefreshBadges();FilterBadgeGames();}}));
            historyPanel.Children.Add(ActionButton("Очистить кеш каталога и иконок…",()=>{if(BadgeRunner.Busy)throw new InvalidOperationException("Сначала останови сессию.");if(new DeletePresetDialog(this,"Очистить кеш?","Локальная история сохранится. Каталог останется доступен из встроенной копии.","Очистить кеш").ShowDialog()==true){badgeCatalogue.ClearCache();BadgeIcon.ClearCache();SetBadgeGames(BadgeCatalogue.Bundled().Games);}}));
            right.Children.Add(TextLine("Библиотека игр",21,false));badgeNote=TextLine("",12,true);badgeNote.TextWrapping=TextWrapping.Wrap;badgeNote.Margin=new Thickness(0,6,0,12);right.Children.Add(badgeNote);
            badgeCategory=new ComboBox {Margin=new Thickness(0,0,0,10)};badgeCategory.Items.Add("Все игры");badgeCategory.Items.Add("Нативные процессы");badgeCategory.Items.Add("RPC / консоли");badgeCategory.SelectedIndex=0;right.Children.Add(badgeCategory);Controls["badgeCategory"]=badgeCategory;
            badgeSearch=new TextBox {MaxLength=120,Margin=new Thickness(0,0,0,10),ToolTip="Название, ID или EXE"};System.Windows.Automation.AutomationProperties.SetName(badgeSearch,"Поиск игры");right.Children.Add(badgeSearch);
            badgeList=new ListBox {Height=440,SelectionMode=SelectionMode.Multiple,HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=Brush("Surface"),Foreground=Brush("Ink"),BorderThickness=new Thickness(0)};
            VirtualizingPanel.SetIsVirtualizing(badgeList,true);VirtualizingPanel.SetVirtualizationMode(badgeList,VirtualizationMode.Recycling);ScrollViewer.SetCanContentScroll(badgeList,true);
            badgeList.ItemTemplate=(DataTemplate)XamlReader.Parse("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:n='clr-namespace:Nowcast;assembly=Nowcast.Fix'><Grid Margin='4,7'><Grid.ColumnDefinitions><ColumnDefinition Width='52'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions><n:BadgeIcon/><StackPanel Grid.Column='1' VerticalAlignment='Center'><TextBlock Text='{Binding DisplayName}' FontWeight='SemiBold' Foreground='#EEEEEE' TextTrimming='CharacterEllipsis'/><TextBlock Text='{Binding Subtitle}' FontSize='11' Foreground='#A0A0A0' Margin='0,4,0,0' TextTrimming='CharacterEllipsis'/></StackPanel></Grid></DataTemplate>");
            UiLanguage.UserText(badgeList);right.Children.Add(badgeList);Controls["badgeList"]=badgeList;
            badgeEmpty=TextLine("По фильтрам ничего не найдено.",13,true);badgeEmpty.Visibility=Visibility.Collapsed;right.Children.Add(badgeEmpty);
            badgeSelected=TextLine("",12,true);badgeSelected.Margin=new Thickness(0,10,0,10);right.Children.Add(badgeSelected);
            var libraryActions=new WrapPanel();badgeLoad=ActionButton("Загрузить каталог",()=>LoadBadgeCatalogue(false));badgeRefresh=ActionButton("Обновить список",()=>LoadBadgeCatalogue(true));badgeCancelLoad=ActionButton("Отменить",()=>{if(badgeLoadCancellation!=null)badgeLoadCancellation.Cancel();});badgeCancelLoad.Visibility=Visibility.Collapsed;libraryActions.Children.Add(badgeLoad);libraryActions.Children.Add(badgeRefresh);libraryActions.Children.Add(badgeCancelLoad);right.Children.Add(libraryActions);
            right.Children.Add(TextLine("История хранится локально. Счётчик отражает завершённые интервалы, а не подтверждённые награды.",11,true));
            badgeList.SelectionChanged+=delegate(object sender,SelectionChangedEventArgs args){if(badgeSelecting)return;foreach(BadgeGame game in args.RemovedItems)badgeSelection.Remove(game.Id);foreach(BadgeGame game in args.AddedItems){if(badgeSelection.Count<20)badgeSelection.Add(game.Id);else{badgeSelecting=true;badgeList.SelectedItems.Remove(game);badgeSelecting=false;}}badgeSelected.Text="Выбрано: "+badgeSelection.Count+" / 20";};
            badgeSearch.TextChanged+=delegate {badgeSearchTimer.Stop();badgeSearchTimer.Start();};badgeSearchTimer.Tick+=delegate{badgeSearchTimer.Stop();FilterBadgeGames();};badgeCategory.SelectionChanged+=delegate{FilterBadgeGames();};badgeAdult.Checked+=delegate{FilterBadgeGames();};badgeAdult.Unchecked+=delegate{FilterBadgeGames();};
            badgeBeta.Checked+=delegate{if(badgeStrategy.SelectedIndex==0)badgeStrategy.SelectedIndex=1;};badgeBeta.Unchecked+=delegate{badgeStrategy.SelectedIndex=0;};badgeStrategy.SelectionChanged+=delegate {if(badgeBeta.IsChecked!=true&&badgeStrategy.SelectedIndex!=0)badgeStrategy.SelectedIndex=0;};
            badgeMode.SelectionChanged+=delegate{UpdateBadgeMode();};
            var seed=BadgeCatalogue.Bundled();if(seed!=null){SetBadgeGames(seed.Games);badgeNote.Text="Локальный каталог · "+seed.Games.Count+" игр";}
            UpdateBadgeMode();RefreshBadges();
        }
        void SaveBadgeStudioOptions(){var options=ReadBadgeOptions();Atomic.Write(System.IO.Path.Combine(BadgeFolder,"options.json"),new JavaScriptSerializer().Serialize(options));Notify("Настройки сохранены.");}
    }
}
