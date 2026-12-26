using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media;

namespace Nowcast
{
    // Keep persisted source IDs and editable user text independent of UI language.
    internal static class UiLanguage
    {
        internal static string Code = "en";
        static Dictionary<string,string> words = new Dictionary<string,string>();
        sealed class Segment { internal string Key, Value; internal Regex Pattern; }
        static Segment[] segments = new Segment[0];
        static bool updating;
        static readonly DependencyProperty SkipProperty=DependencyProperty.RegisterAttached("SkipTranslation",typeof(bool),typeof(UiLanguage),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.Inherits));
        static readonly DependencyProperty HookedProperty=DependencyProperty.RegisterAttached("TranslationHooked",typeof(bool),typeof(UiLanguage),new PropertyMetadata(false));
        static readonly DependencyPropertyDescriptor TextDescriptor=DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock));
        static readonly DependencyPropertyDescriptor AccessDescriptor=DependencyPropertyDescriptor.FromProperty(AccessText.TextProperty,typeof(AccessText));
        static readonly DependencyPropertyDescriptor ContentDescriptor=DependencyPropertyDescriptor.FromProperty(ContentControl.ContentProperty,typeof(ContentControl));
        static readonly DependencyPropertyDescriptor PresenterDescriptor=DependencyPropertyDescriptor.FromProperty(ContentPresenter.ContentProperty,typeof(ContentPresenter));
        static readonly DependencyPropertyDescriptor HeaderDescriptor=DependencyPropertyDescriptor.FromProperty(HeaderedItemsControl.HeaderProperty,typeof(HeaderedItemsControl));

        internal static void Initialize(string[] args)
        {
            string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"language.txt");
            if(File.Exists(file))Code=File.ReadAllText(file).Trim().ToLowerInvariant();
            for(int i=0;i<args.Length;i++) {
                if(args[i].StartsWith("--lang="))Code=args[i].Substring(7);
                else if(args[i]=="--lang" && i+1<args.Length)Code=args[++i];
            }
            if(Code!="ru")Code="en";
            var culture=CultureInfo.GetCultureInfo(Code=="ru"?"ru-RU":"en-US");
            Thread.CurrentThread.CurrentCulture=culture;Thread.CurrentThread.CurrentUICulture=culture;
            CultureInfo.DefaultThreadCurrentCulture=culture;CultureInfo.DefaultThreadCurrentUICulture=culture;
            words=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"locales",Code+".json")));
            segments=words.Where(p=>p.Key.Length>=2 && p.Key.Length<500 && !p.Key.Contains("\\") && !p.Key.Contains("{") && p.Key!=p.Value)
                .OrderByDescending(p=>p.Key.Length).Select(p=>new Segment {Key=p.Key,Value=p.Value,Pattern=new Regex((char.IsLetterOrDigit(p.Key[0])?@"(?<![\p{L}\p{N}_])":"")+Regex.Escape(p.Key)+(char.IsLetterOrDigit(p.Key[p.Key.Length-1])?@"(?![\p{L}\p{N}_])":""),RegexOptions.CultureInvariant)}).ToArray();
            EventManager.RegisterClassHandler(typeof(FrameworkElement),FrameworkElement.LoadedEvent,new RoutedEventHandler(Loaded),true);
            EventManager.RegisterClassHandler(typeof(FrameworkElement),FrameworkElement.UnloadedEvent,new RoutedEventHandler(Unloaded),true);
            EventManager.RegisterClassHandler(typeof(Window),FrameworkElement.LoadedEvent,new RoutedEventHandler(WindowLoaded),true);
            EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ContextMenu),System.Windows.Controls.ContextMenu.OpenedEvent,new RoutedEventHandler(MenuOpened),true);
        }

        internal static string T(string text)
        {
            if(string.IsNullOrEmpty(text))return text;
            string value;if(words.TryGetValue(text,out value))return value;
            if(Code=="en" && !Regex.IsMatch(text,@"[А-Яа-яЁёІіЇїЄє]"))return text;
            if(!segments.Any(p=>text.Contains(p.Key)))return text;
            foreach(var part in segments)text=part.Pattern.Replace(text,m=>part.Value);
            return text;
        }

        internal static void UserText(DependencyObject element) {if(element!=null)element.SetValue(SkipProperty,true);}
        internal static bool IsUserText(DependencyObject element) {return (bool)element.GetValue(SkipProperty);}
        internal static void Observe(Window window) {
            bool pending=false;
            window.Loaded+=delegate {WatchTree(window);};
            window.LayoutUpdated+=delegate {
                if(pending||!window.IsLoaded)return;
                pending=true;
                window.Dispatcher.BeginInvoke(new Action(delegate {pending=false;if(window.IsLoaded)WatchTree(window);}),System.Windows.Threading.DispatcherPriority.ContextIdle);
            };
        }
        internal static Window CreateWindow() {var window=new Window();Observe(window);return window;}

        static void WindowLoaded(object sender,RoutedEventArgs args) {WatchTree((DependencyObject)sender);}
        static void MenuOpened(object sender,RoutedEventArgs args) {
            var menu=(System.Windows.Controls.ContextMenu)sender;
            menu.Dispatcher.BeginInvoke(new Action(delegate {RefreshMenuTree(menu);}),System.Windows.Threading.DispatcherPriority.Loaded);
        }
        static void RefreshMenuTree(DependencyObject node) {
            var element=node as FrameworkElement;if(element!=null){Apply(element);Loaded(element,null);}
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)RefreshMenuTree(VisualTreeHelper.GetChild(node,i));
        }
        internal static void WatchTree(DependencyObject node) {
            var element=node as FrameworkElement;
            if(element!=null)Loaded(element,null);
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)WatchTree(VisualTreeHelper.GetChild(node,i));
        }

        static void Loaded(object sender,RoutedEventArgs args)
        {
            var element=sender as FrameworkElement;if(element==null||IsUserText(element)||(bool)element.GetValue(HookedProperty))return;
            Apply(element);element.SetValue(HookedProperty,true);
            if(element is TextBlock)TextDescriptor.AddValueChanged(element,Changed);
            else if(element is AccessText)AccessDescriptor.AddValueChanged(element,Changed);
            else if(element is ContentPresenter)PresenterDescriptor.AddValueChanged(element,Changed);
            else if(element is ContentControl && !(element is Window))ContentDescriptor.AddValueChanged(element,Changed);
            var combo=element as System.Windows.Controls.ComboBox;
            if(combo!=null)combo.DropDownOpened+=DropDownOpened;
            if(element is HeaderedItemsControl)HeaderDescriptor.AddValueChanged(element,Changed);
        }
        static void Unloaded(object sender,RoutedEventArgs args)
        {
            var element=sender as FrameworkElement;if(element==null||!(bool)element.GetValue(HookedProperty))return;
            if(element is TextBlock)TextDescriptor.RemoveValueChanged(element,Changed);
            else if(element is AccessText)AccessDescriptor.RemoveValueChanged(element,Changed);
            else if(element is ContentPresenter)PresenterDescriptor.RemoveValueChanged(element,Changed);
            else if(element is ContentControl && !(element is Window))ContentDescriptor.RemoveValueChanged(element,Changed);
            var combo=element as System.Windows.Controls.ComboBox;
            if(combo!=null)combo.DropDownOpened-=DropDownOpened;
            if(element is HeaderedItemsControl)HeaderDescriptor.RemoveValueChanged(element,Changed);
            element.SetValue(HookedProperty,false);
        }
        static void Changed(object sender,EventArgs args) {if(!updating)Apply(sender as FrameworkElement);}
        static void DropDownOpened(object sender,EventArgs args) {
            var combo=(System.Windows.Controls.ComboBox)sender;
            combo.Dispatcher.BeginInvoke(new Action(delegate {
                var popup=combo.Template.FindName("PART_Popup",combo) as System.Windows.Controls.Primitives.Popup;
                if(popup!=null&&popup.Child!=null)WatchTree(popup.Child);
            }),System.Windows.Threading.DispatcherPriority.Loaded);
        }
        static void Apply(FrameworkElement element)
        {
            if(element==null||IsUserText(element)||updating)return;
            updating=true;
            try {
                var text=element as TextBlock;if(text!=null)text.SetCurrentValue(TextBlock.TextProperty,T(text.Text));
                var access=element as AccessText;if(access!=null)access.SetCurrentValue(AccessText.TextProperty,T(access.Text));
                var presenter=element as ContentPresenter;if(presenter!=null && presenter.Content is string)presenter.SetCurrentValue(ContentPresenter.ContentProperty,T((string)presenter.Content));
                var content=element as ContentControl;if(content!=null && !(content is ComboBoxItem) && content.Content is string)content.SetCurrentValue(ContentControl.ContentProperty,T((string)content.Content));
                var header=element as HeaderedContentControl;if(header!=null && header.Header is string)header.SetCurrentValue(HeaderedContentControl.HeaderProperty,T((string)header.Header));
                var menu=element as HeaderedItemsControl;if(menu!=null && menu.Header is string)menu.SetCurrentValue(HeaderedItemsControl.HeaderProperty,T((string)menu.Header));
                if(element.ToolTip is string)element.ToolTip=T((string)element.ToolTip);
                string name=AutomationProperties.GetName(element);if(!string.IsNullOrEmpty(name))AutomationProperties.SetName(element,T(name));
                var window=element as Window;if(window!=null)window.Title=T(window.Title);
            }finally {updating=false;}
        }
        internal static void Tray(ContextMenuStrip menu)
        {
            menu.Opening+=delegate {foreach(ToolStripItem item in menu.Items)item.Text=T(item.Text);};
        }
    }

    internal static class LocalizedMessageBox
    {
        internal static MessageBoxResult Show(string message,string title) {return System.Windows.MessageBox.Show(UiLanguage.T(message),UiLanguage.T(title));}
        internal static MessageBoxResult Show(Window owner,string message,string title,MessageBoxButton buttons,MessageBoxImage icon,MessageBoxResult result)
        {return System.Windows.MessageBox.Show(owner,UiLanguage.T(message),UiLanguage.T(title),buttons,icon,result);}
    }
}

