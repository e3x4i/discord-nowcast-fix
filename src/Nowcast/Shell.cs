using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Nowcast
{
	internal sealed partial class Shell : Window
	{
		private sealed class SourceActivityCard
		{
			internal Border Surface;

			internal StackPanel Body;

			internal System.Windows.Controls.Button Rename;

			internal TextBlock Name;

			internal TextBlock State;

			internal TextBlock Title;

			internal TextBlock Artist;

			internal TextBlock Time;

			internal System.Windows.Controls.Image Cover;

			internal System.Windows.Controls.ProgressBar Progress;

			internal Track Track;

			internal string ImageKey;

			internal int ImageVersion;
		}

		private struct NativePoint
		{
			public int X;

			public int Y;
		}

		private struct NativeRect
		{
			public int Left;

			public int Top;

			public int Right;

			public int Bottom;
		}

		private struct MonitorInfo
		{
			public int Size;

			public NativeRect Monitor;

			public NativeRect Work;

			public int Flags;
		}

		private struct MinMaxInfo
		{
			public NativePoint Reserved;

			public NativePoint MaxSize;

			public NativePoint MaxPosition;

			public NativePoint MinTrackSize;

			public NativePoint MaxTrackSize;
		}

		private static readonly DependencyProperty MotionAttachedProperty = DependencyProperty.RegisterAttached("MotionAttached", typeof(bool), typeof(Shell), new PropertyMetadata(false));

		private readonly List<Action> proSectionUpdates = new List<Action>();

		internal readonly Engine Engine;

		internal readonly Dictionary<string, FrameworkElement> Controls = new Dictionary<string, FrameworkElement>();

		internal readonly Dictionary<string, StackPanel> Pages = new Dictionary<string, StackPanel>();

		private readonly Dictionary<string, System.Windows.Controls.Button> navigation = new Dictionary<string, System.Windows.Controls.Button>();

		private readonly DispatcherTimer uiTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(1.0)
		};

		private readonly DispatcherTimer draftTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(400.0)
		};

		private readonly NotifyIcon tray;

		private ColumnDefinition sidebarColumn;

		private readonly Grid body = new Grid();

		private readonly Grid activityLayout = new Grid();

		private readonly Grid pageHost = new Grid();

		private readonly Border preview = new Border();

		private readonly Border footer = new Border();

		private readonly StackPanel editor = new StackPanel();

		private readonly StackPanel sourceRows = new StackPanel();

		private readonly StackPanel presetRows = new StackPanel();

		private readonly StackPanel appRows = new StackPanel();

		private readonly TextBlock title = new TextBlock();

		private readonly TextBlock subtitle = new TextBlock();

		private readonly TextBlock connection = new TextBlock();

		private readonly TextBlock publication = new TextBlock();

		private readonly TextBlock dirtyLabel = new TextBlock();

		private readonly TextBlock previewHeader = new TextBlock();

		private readonly TextBlock previewTitle = new TextBlock();

		private readonly TextBlock previewArtist = new TextBlock();

		private readonly TextBlock previewExtra = new TextBlock();

		private readonly TextBlock previewTime = new TextBlock();

		private readonly TextBlock previewCaption = new TextBlock();

		private readonly TextBlock trackTitle = new TextBlock();

		private readonly TextBlock trackArtist = new TextBlock();

		private readonly TextBlock trackState = new TextBlock();

		private readonly System.Windows.Controls.Image cover = new System.Windows.Controls.Image
		{
			Width = 80.0,
			Height = 80.0,
			Stretch = Stretch.UniformToFill
		};

		private readonly System.Windows.Controls.Image trackCover = new System.Windows.Controls.Image
		{
			Width = 56.0,
			Height = 56.0,
			Stretch = Stretch.UniformToFill
		};

		private readonly System.Windows.Controls.ProgressBar progress = new System.Windows.Controls.ProgressBar
		{
			Height = 3.0,
			Minimum = 0.0,
			Maximum = 1.0,
			BorderThickness = new Thickness(0.0)
		};

		private readonly StackPanel previewButtons = new StackPanel();

		private readonly System.Windows.Controls.Button apply = new System.Windows.Controls.Button();

		private readonly System.Windows.Controls.Button trial = new System.Windows.Controls.Button();

		private readonly System.Windows.Controls.Button back = new System.Windows.Controls.Button();

		private readonly System.Windows.Controls.Button save = new System.Windows.Controls.Button();

		private readonly System.Windows.Controls.Button pause = new System.Windows.Controls.Button();

		private StackPanel musicPage;

		private StackPanel ownPage;

		private System.Windows.Controls.Button musicTab;

		private System.Windows.Controls.Button ownTab;

		private static readonly string[] RailSections = new string[8] { "Активность", "Мои статусы", "Приложения", "Значки", "Оформление", "Каталог", "Статистика", "Настройки" };

		private Border navIndicator;

		private TranslateTransform navPosition = new TranslateTransform();

		private Drafts drafts;

		private bool loading;

		private bool quitting;

		private bool narrow;

		private bool dirtyMusic;

		private bool dirtyOwn;

		private bool localPro;

		private WindowState lastVisibleState;

		private string section = "Активность";

		private string tab = "Музыка";

		private string imageKey;

		private int imageVersion;

		private DateTime missingAt;

		private DateTime toastUntil;

		private Track heldTrack;

		private BitmapSource musicImage;

		private string profileAvatar;

        private readonly CosmeticsState cosmeticsState=CosmeticsState.Load();
        private CosmeticsPresenter discordCosmetics;
        private System.Windows.Controls.CheckBox cosmeticFrameSwitch;

        private void RefreshCosmetics()
        {
            if(cosmeticFrameSwitch!=null) {cosmeticFrameSwitch.IsChecked=cosmeticsState.ShowDecoration;MoveSwitch(cosmeticFrameSwitch,false);}
            if(discordCosmetics!=null)discordCosmetics.Update(DiscordCosmetics.From(accountProfile),cosmeticsState);
            if(refreshAppearancePreview!=null)refreshAppearancePreview();
        }

        private void PickCosmetic(bool effect) { PickCosmetic(effect ? "effect" : "avatar"); }

        private async void PickCosmetic(string slot)
        {
            var picker=new Microsoft.Win32.OpenFileDialog { Filter="PNG / GIF|*.png;*.gif",Title=slot=="effect"?"Эффект профиля":slot=="profile"?"Рамка профиля":"Рамка аватара" };
            if(picker.ShowDialog(this)!=true)return;
            try {
                var file=await Task.Run(()=>CosmeticsState.ImportFile(picker.FileName,slot));
                if(slot=="effect"){cosmeticsState.EffectFile=file;cosmeticsState.CatalogEffectId=null;}
                else if(slot=="profile"){cosmeticsState.ProfileFrameFile=file;cosmeticsState.CatalogFrameId=null;}
                else {cosmeticsState.DecorationFile=file;cosmeticsState.CatalogAvatarId=null;cosmeticsState.ShowDecoration=true;}
                cosmeticsState.Save();RefreshCosmetics();Notify("Украшение сохранено локально.");
            } catch(Exception error) {Log.Write("Cosmetic import: "+error.GetType().Name);Notify("Не удалось открыть PNG/GIF. Максимальный размер — 8 МиБ.",true);}
        }

		private string profileBanner;

		private CancellationTokenSource gifCancel;

		public static readonly string DraftPath = System.IO.Path.Combine(Log.Folder, "drafts.json");

		private TextBlock feedback;

		private string previewPicturePath;

		private DateTime previewPictureTime;

		private BitmapSource ownImage;

		private int staticImageVersion;

		private readonly DispatcherTimer updateTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromHours(4.0)
		};

		private bool checkingUpdate;

		private bool manualCheck;

		private int announcedRevision;

		private Window updateNotice;

		private bool installingUpdate;

		private readonly NowcastAccountClient accountClient = new NowcastAccountClient();

		private CancellationTokenSource accountOperation;

		private bool waitingForAccountBrowser;

		private string waitingForAccountLink;

		private Dictionary<string, object> accountProfile;

		private Border accountAvatar;

		private ImageSource accountBannerImage;

		private Border accountPlanBadge;

		private TextBlock accountName;

		private TextBlock accountLine;

		private TextBlock accountInitial;

		private TextBlock accountMenuName;

		private TextBlock accountMenuDetail;

		private System.Windows.Controls.MenuItem accountLogin;

		private System.Windows.Controls.MenuItem accountLogout;

		private System.Windows.Controls.MenuItem accountDiscord;

		private System.Windows.Controls.MenuItem accountGoogle;

		private System.Windows.Controls.MenuItem accountImportDiscord;

		private System.Windows.Controls.MenuItem accountModeration;

		private System.Windows.Controls.Button accountButton;

		private System.Windows.Controls.Button appearanceImport;

		private Grid accountDockLayout;

		private System.Windows.Controls.Button statusAdminNav;

		private static readonly Regex ProfileAccent = new Regex("^#[0-9a-fA-F]{6}$");

		private static readonly Regex ProfileHandle = new Regex("^[a-z0-9_]{3,24}$");

		private const int ProfileImageLimit = 2000000;

		private Action refreshAccountProfileView;

		private TextBlock usageSummary;

		private bool activityEditing;

		private Settings dashboardPublished;

		private Border editorSurface;

		private Border activityDashboard;

		private System.Windows.Controls.Button dashboardBack;

		private System.Windows.Controls.Button dashboardAutoSource;

		private System.Windows.Controls.Button dashboardPinSource;

		private ColumnDefinition dashboardArtColumn;

		private Border dashboardArtwork;

		private System.Windows.Controls.ProgressBar dashboardProgress;

		private TextBlock dashboardTime;

		private TextBlock dashboardLyric;

		private readonly StackPanel dashboardSources = new StackPanel();

		private readonly StackPanel dashboardTrackDetails = new StackPanel();

		private TextBlock dashboardSourceName;

		private TextBlock dashboardSourceState;

		private ContentControl dashboardSourceIcon;

		private StackPanel dashboardNameEditor;

		private System.Windows.Controls.TextBox dashboardNameInput;

		private string dashboardSourceIconKey;

		private string dashboardNameSource;

		private TextBlock dashboardNameHint;

		private System.Windows.Controls.Button dashboardNameReturn;

		private Border dashboardPrimaryCard;

		private readonly StackPanel dashboardOtherCards = new StackPanel();

		private readonly Dictionary<string, SourceActivityCard> sourceActivityCards = new Dictionary<string, SourceActivityCard>();

		private TextBlock previewState;

		private Grid discordArtwork;

		private ColumnDefinition discordArtworkColumn;

		private StackPanel authorBody;

		private StackPanel ownerWorks;

		private string authorId;

		private string authorOrigin;

		private int authorVersion;

		private int authorPage;

		private double authorReturnScroll;

		private int ownerVersion;

		internal BadgeSession BadgeRunner;

		private BadgeCatalogue badgeCatalogue;

		private List<BadgeGame> badgeGames = new List<BadgeGame>();

		private readonly HashSet<string> badgeSelection = new HashSet<string>();

		private readonly DispatcherTimer badgeSearchTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(220.0)
		};

		private CancellationTokenSource badgeLoadCancellation;

		private bool badgeLoading;

		private bool badgeSelecting;

		private bool badgeStarting;

		private string badgeError;

		private readonly Border badgeFooter = new Border
		{
			Visibility = Visibility.Collapsed
		};

		private TextBlock badgeNote;

		private TextBlock badgeState;

		private TextBlock badgeCounts;

		private TextBlock badgeActive;

		private TextBlock badgeSelected;

		private TextBlock badgeEmpty;

		private System.Windows.Controls.ProgressBar badgeProgress;

		private System.Windows.Controls.ListBox badgeList;

		private System.Windows.Controls.ComboBox badgeMode;

		private System.Windows.Controls.Button badgeLoad;

		private System.Windows.Controls.Button badgeRefresh;

		private System.Windows.Controls.Button badgeCancelLoad;

		private System.Windows.Controls.Button badgeStart;

		private System.Windows.Controls.Button badgePause;

		private System.Windows.Controls.Button badgeStop;

		private System.Windows.Controls.CheckBox badgeSkip;

		private System.Windows.Controls.CheckBox badgeAdult;

		private System.Windows.Controls.TextBox badgeParallel;

		private System.Windows.Controls.TextBox badgeHold;

		private System.Windows.Controls.TextBox badgeLimit;

		private System.Windows.Controls.TextBox badgeDuration;

		private System.Windows.Controls.TextBox badgeSearch;

		private CatalogOptions catalogOptions;

		private System.Windows.Controls.TextBox catalogSearch;

		private System.Windows.Controls.ComboBox catalogCategory;

		private StackPanel catalogRows;

		private System.Windows.Controls.Button catalogPrevious;

		private System.Windows.Controls.Button catalogNext;

		private TextBlock catalogPageLabel;

		private int catalogPage;

		private const int CatalogPageSize = 7;

		private TextBlock catalogCount;

		private TextBlock catalogState;

		private TextBlock catalogEmpty;

		private static readonly SemaphoreSlim catalogImages = new SemaphoreSlim(3);

		private Border communityFooter;

		private TextBlock lastOwnTitle;

		private TextBlock lastOwnLine;

		private TextBlock lastOwnState;

		private System.Windows.Controls.Button lastOwnUse;

		private System.Windows.Controls.Button lastOwnMusic;

		private Border lastOwnArtwork;

		private System.Windows.Controls.Image lastOwnImage;

		private string lastOwnImageKey;

		private int lastOwnImageVersion;

		private string marketBundleKind = "profile";

		private StackPanel marketProfileFields;

		private StackPanel marketStatusFields;

		private StackPanel offerStatusPreview;

		private System.Windows.Controls.ComboBox marketStatusChoice;

		private readonly Dictionary<string, System.Windows.Controls.Button> marketKindButtons = new Dictionary<string, System.Windows.Controls.Button>();

		private System.Windows.Controls.CheckBox marketTakeProfile;

		private System.Windows.Controls.CheckBox marketTakeStatus;

		private TextBlock offerStatusTitle;

		private TextBlock offerStatusLine;

		private System.Windows.Controls.Image offerStatusImage;

		private string offerStatusImageKey;

		private bool marketOfferOpen;

		private System.Windows.Controls.Button marketOfferButton;

		private Border offerPreviewCard;

		private Border offerPreviewBanner;

		private Border offerPreviewAvatar;

		private TextBlock offerPreviewTitle;

		private TextBlock offerPreviewName;

		private TextBlock offerPreviewBio;

		private TextBlock offerPreviewInitial;

		private TextBlock marketOfferFeedback;

		private CatalogBannerPlayer offerBannerPlayback;

		private System.Windows.Media.Brush offerAvatarBrush;

		private System.Windows.Media.Brush offerBannerBrush;

		private const int MarketUploadLimit = 1900000;

		private StackPanel marketDetail;

		private StackPanel marketMine;

		private StackPanel marketSubmitFields;

		private WrapPanel marketToolbar;

		private WrapPanel marketEmptyActions;

		private Grid marketGallery;

		private Border marketEmpty;

		private Border marketOffer;

		private TextBlock marketEmptyHeading;

		private TextBlock marketSelectionTitle;

		private WrapPanel marketFilters;

		private string catalogKind = "";

		private string catalogQuery = "";

		private TextBlock marketStatus;

		private TextBlock marketEmptyHint;

		private System.Windows.Controls.Button marketEmptyOffer;

		private System.Windows.Controls.Button marketApply;

		private System.Windows.Controls.Button marketReload;

		private System.Windows.Controls.Button marketSubmit;

		private System.Windows.Controls.Button marketLogin;

		private System.Windows.Controls.ListBox marketList;

		private Dictionary<string, object> marketSet;

		private System.Windows.Controls.TextBox marketNameInput;

		private System.Windows.Controls.TextBox marketDescriptionInput;

		private System.Windows.Controls.TextBox marketAccent;

		private TextBlock marketAvatarName;

		private TextBlock marketBannerName;

		private byte[] marketAvatarUpload;

		private byte[] marketBannerUpload;

		private string marketAccountKey;

		private int marketPage = 1;

		private System.Windows.Controls.Button marketPrev;

		private System.Windows.Controls.Button marketNext;

		private System.Windows.Controls.Button marketModeration;

		private System.Windows.Controls.Button marketReport;

		private System.Windows.Controls.Button marketRemove;

		private bool marketHasMore;

		private bool marketLoading;

		private bool marketLoaded;

		private bool marketWriting;

		private bool marketReloadRequested;

		private Action showPublishedAccountProfile;

		private TextBlock marketQuotaHint;

		private int? marketQuotaLimit;

		private int? marketQuotaUsed;

		private readonly StackPanel previewColumn = new StackPanel();

		private readonly TextBlock previewElapsedTime = new TextBlock();

		private readonly TextBlock previewTotalTime = new TextBlock();

		private readonly Grid previewTimeline = new Grid();

		private string sourceListKey;

		private readonly DispatcherTimer positionTimer = new DispatcherTimer(DispatcherPriority.Render)
		{
			Interval = TimeSpan.FromMilliseconds(33.0)
		};

		private bool previewUsesMusicClock;

		private Border discordIdentityAvatar;

		private TextBlock discordIdentityName;

		private TextBlock discordIdentityDetail;

		private TextBlock discordIdentityInitial;

		private TextBlock discordNowcastBio;

		private TextBlock discordNowcastStatus;

		private string shownDiscordIdentity;

		private Border discordCardBanner;

		private System.Windows.Controls.Button discordProfileLink;

		private RowDefinition discordBannerRow;

		private System.Windows.Media.Brush discordBannerFallback;

		private string discordProfileId;

		private ImageSource linkedDiscordAvatar;

		private ImageSource linkedDiscordBanner;

		private string discordMotionUrl;

		private System.Windows.Media.Brush discordStill;

		private Task<List<DiscordBannerMotion.Frame>> discordMotionLoad;

		private readonly DispatcherTimer discordMotionTimer = new DispatcherTimer();

		private List<DiscordBannerMotion.Frame> discordFrames;

		private int discordFrame;

		private Grid pageViewport;

		private System.Windows.Controls.Image oldPage;

		private readonly WrapPanel presetCards = new WrapPanel();

		private Preset[] displayedPresets;

		private int displayedPresetLimit;

		private System.Windows.Controls.ComboBox schedulePreset;

		private StackPanel scheduleRows;

		private System.Windows.Controls.Button scheduleAdd;

		private Action refreshAppearancePreview;

		private int appearanceImageVersion;

		private UniformGrid settingsGrid;

		private TextBlock settingsDiscordStatus;

		private TextBlock usageTotal;

		private TextBlock usageOwn;

		private StackPanel usageSources;

		private string usageRendered;

		private Grid windowSurface;

		private readonly ScaleTransform windowScale = new ScaleTransform(1.0, 1.0);

		private readonly TranslateTransform windowShift = new TranslateTransform();

		private readonly DispatcherTimer resizeMotionTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(130.0)
		};

		private bool sizingWindow;

		private bool closingToTray;

		private int windowMotionVersion;

		private bool MotionAllowed
		{
			get
			{
				if (IsVisible && WindowState != WindowState.Minimized)
				{
					return SystemParameters.ClientAreaAnimation;
				}
				return false;
			}
		}

		internal string RequestedInstaller { get; private set; }

		private string BadgeFolder
		{
			get
			{
				return System.IO.Path.Combine(Log.Folder, "badges");
			}
		}

		private bool MarketQuotaFull
		{
			get
			{
				if (marketQuotaLimit.HasValue && marketQuotaUsed.HasValue)
				{
					return marketQuotaUsed.Value >= marketQuotaLimit.Value;
				}
				return false;
			}
		}

		private void Glow(System.Windows.Controls.Control control, string part, double to)
		{
			control.ApplyTemplate();
			UIElement uIElement = ((control.Template == null) ? null : (control.Template.FindName(part, control) as UIElement));
			if (uIElement != null)
			{
				Animate(uIElement, UIElement.OpacityProperty, to, (to > 0.0) ? 140 : 165);
			}
		}

		private void InstallControlMotion(DependencyObject root)
		{
			System.Windows.Controls.Button button = root as System.Windows.Controls.Button;
			if (button != null)
			{
				AttachMotion(button);
			}
			System.Windows.Controls.Control input = root as System.Windows.Controls.Control;
			if ((input is System.Windows.Controls.TextBox || input is System.Windows.Controls.ComboBox) && !(bool)input.GetValue(MotionAttachedProperty))
			{
				input.SetValue(MotionAttachedProperty, true);
				input.GotKeyboardFocus += delegate
				{
					Glow(input, "FocusHalo", 0.85);
				};
				input.LostKeyboardFocus += delegate
				{
					Glow(input, "FocusHalo", 0.0);
				};
				input.MouseEnter += delegate
				{
					if (!input.IsKeyboardFocusWithin)
					{
						Glow(input, "FocusHalo", 0.3);
					}
				};
				input.MouseLeave += delegate
				{
					if (!input.IsKeyboardFocusWithin)
					{
						Glow(input, "FocusHalo", 0.0);
					}
				};
			}
			for (int num = 0; num < VisualTreeHelper.GetChildrenCount(root); num++)
			{
				InstallControlMotion(VisualTreeHelper.GetChild(root, num));
			}
		}

		private void RevealElement(UIElement element, int delay)
		{
			double opacity = element.Opacity;
			element.BeginAnimation(UIElement.OpacityProperty, null);
			element.Opacity = 1.0;
			TranslateTransform translateTransform = element.RenderTransform as TranslateTransform;
			if (translateTransform == null || translateTransform.IsFrozen)
			{
				translateTransform = (TranslateTransform)(element.RenderTransform = new TranslateTransform());
			}
			if (translateTransform != null && !translateTransform.IsFrozen)
			{
				translateTransform.BeginAnimation(TranslateTransform.YProperty, null);
				translateTransform.Y = 0.0;
			}
			if (MotionAllowed)
			{
				element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(Math.Min(opacity, 0.92), 1.0, TimeSpan.FromMilliseconds(115.0))
				{
					EasingFunction = new QuadraticEase
					{
						EasingMode = EasingMode.EaseOut
					},
					FillBehavior = FillBehavior.Stop
				}, HandoffBehavior.SnapshotAndReplace);
			}
		}

		private void RevealPanel(System.Windows.Controls.Panel panel)
		{
			InstallControlMotion(panel);
			RevealStudioPage(panel);
		}

		private void FadeArtwork(System.Windows.Controls.Image image)
		{
			image.BeginAnimation(UIElement.OpacityProperty, null);
			image.Opacity = 1.0;
			if (image.Source != null && MotionAllowed)
			{
				image.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.78, 1.0, TimeSpan.FromMilliseconds(180.0))
				{
					FillBehavior = FillBehavior.Stop
				}, HandoffBehavior.SnapshotAndReplace);
			}
		}

		private void RegisterProSection(StackPanel parent, Expander section, string description)
		{
			string title = section.Header.ToString();
			StackPanel notice = new StackPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
			};
			notice.Children.Add(TextLine(description, 13.0, true));
			System.Windows.Controls.Button button = ActionButton("О возможностях Pro", () =>
			{
				SelectSection("Настройки");
			});
			button.Style = (Style)FindResource("Quiet");
			button.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			notice.Children.Add(button);
			parent.Children.Add(notice);
			Action action = () =>
			{
				section.IsEnabled = localPro;
				if (!localPro)
				{
					section.IsExpanded = false;
				}
				section.Header = (localPro ? title : (title + " · закрыто"));
				notice.Visibility = (localPro ? Visibility.Collapsed : Visibility.Visible);
			};
			proSectionUpdates.Add(action);
			action();
		}

		private void UpdateProSections()
		{
			foreach (Action proSectionUpdate in proSectionUpdates)
			{
				proSectionUpdate();
			}
		}

		private void RegisterProPanel(StackPanel parent, System.Windows.Controls.Panel panel, string description)
		{
			int index = parent.Children.IndexOf(panel);
			parent.Children.Remove(panel);
			Grid grid = new Grid();
			grid.Children.Add(panel);
			parent.Children.Insert(index, grid);
			Border overlay = new Border
			{
				Name = "ProLockOverlay",
				Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(150, 5, 5, 5)),
				ToolTip = "Доступно в Pro"
			};
			overlay.Child = new Border
			{
				Width = 76.0,
				Height = 76.0,
				CornerRadius = new CornerRadius(38.0),
				Background = Brush("Surface"),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				Child = UiIcons.Create("Lock", Brush("Ink"), 40.0)
			};
			grid.Children.Add(overlay);
			Action action = () =>
			{
				panel.IsEnabled = localPro;
				overlay.Visibility = (localPro ? Visibility.Collapsed : Visibility.Visible);
			};
			proSectionUpdates.Add(action);
			action();
		}

		public Shell()
		{
UiLanguage.Observe(this);
			using (FileStream stream = File.OpenRead(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "theme", "Theme.xaml")))
			{
				Resources = (ResourceDictionary)XamlReader.Load((Stream)stream);
			}
			Title = "Nowcast Fix 2.0.1 [TEST]";
			Width = 1280.0;
			Height = 880.0;
			MinWidth = 820.0;
			MinHeight = 620.0;
			WindowStartupLocation = WindowStartupLocation.CenterScreen;
			Background = Brush("Background");
			Foreground = Brush("Ink");
			FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
			FontSize = 14.0;
			UseLayoutRounding = true;
			SnapsToDevicePixels = true;
			Icon = new BitmapImage(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "icon.ico")));
			LoadDrafts();
			Engine = new Engine();
			Build();
			ProtectUserText();
			ConfigureFrame();
			LoadFields();
			tray = new NotifyIcon
			{
				Text = "Nowcast",
				Icon = new Icon(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "icon.ico")),
				Visible = true
			};
			ContextMenuStrip contextMenuStrip = new ContextMenuStrip
			{
				Renderer = new DarkTrayRenderer(),
				ShowImageMargin = false,
				ShowCheckMargin = false,
				Padding = new Padding(4),
				BackColor = System.Drawing.Color.FromArgb(16, 16, 16),
				ForeColor = System.Drawing.Color.FromArgb(234, 232, 228),
				Font = new Font("Segoe UI", 9f)
			};
			contextMenuStrip.Items.Add("Открыть Nowcast", null, delegate
			{
				Dispatcher.BeginInvoke(new Action(Restore));
			});
			ToolStripItem toggleActivity = contextMenuStrip.Items.Add("Скрыть активность в Discord", null, delegate
			{
				if (Engine.HiddenUntil > DateTime.Now)
				{
					Engine.Show();
				}
				else
				{
					Engine.Hide(TimeSpan.FromDays(365.0));
				}
			});
			ToolStripItem stopBadges = contextMenuStrip.Items.Add("Остановить режим значков", null, delegate
			{
				Dispatcher.BeginInvoke(new Action(StopBadgeSession));
			});
			contextMenuStrip.Opening += delegate
			{
				stopBadges.Available = BadgeRunner != null && BadgeRunner.Busy;
				toggleActivity.Text = ((Engine.HiddenUntil > DateTime.Now) ? "Показать активность в Discord" : "Скрыть активность в Discord");
			};
			contextMenuStrip.Items.Add("Проверить обновления", null, delegate
			{
				Dispatcher.BeginInvoke((Action)(() =>
				{
					CheckForUpdate(true);
				}));
			});
			contextMenuStrip.Items.Add(new ToolStripSeparator());
			contextMenuStrip.Items.Add("Выйти", null, delegate
			{
				Dispatcher.BeginInvoke(new Action(Quit));
			});
			foreach (ToolStripItem item in contextMenuStrip.Items)
			{
				item.AutoSize = false;
				item.Size = new System.Drawing.Size(244, (item is ToolStripSeparator) ? 7 : 30);
				item.Margin = new Padding(0);
			}
			UiLanguage.Tray(contextMenuStrip);
			tray.ContextMenuStrip = contextMenuStrip;
			tray.DoubleClick += delegate
			{
				Dispatcher.BeginInvoke(new Action(Restore));
			};
			uiTimer.Tick += delegate
			{
				RefreshLive();
				if (section == "Статистика")
				{
					PaintStatistics();
				}
				if (usageSummary != null && usageSummary.IsVisible)
				{
					SetIfChanged(usageSummary, Engine.Usage.Summary());
				}
			};
			positionTimer.Tick += delegate
			{
				PaintTrackPosition();
			};
			Activated += delegate
			{
				UpdatePositionTimer();
			};
			Deactivated += delegate
			{
				CloseDropdowns();
				CloseAccountMenu();
				positionTimer.Stop();
			};
			IsVisibleChanged += delegate
			{
				UpdatePositionTimer();
			};
			draftTimer.Tick += delegate
			{
				draftTimer.Stop();
				PersistDrafts();
			};
			SourceInitialized += delegate
			{
				int value = 1;
				try
				{
					DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref value, 4);
				}
				catch (DllNotFoundException)
				{
				}
			};
			SizeChanged += delegate
			{
				Reflow();
			};
			StateChanged += delegate
			{
				if (WindowState != WindowState.Minimized)
				{
					lastVisibleState = WindowState;
				}
				UpdateWindowActivity();
			};
			IsVisibleChanged += delegate
			{
				UpdateWindowActivity();
			};
			Closing += (object sender, CancelEventArgs e) =>
			{
				if (!quitting)
				{
					e.Cancel = true;
					AnimateCloseToTray();
				}
			};
			Loaded += delegate
			{
				Engine.InterfaceOpen = true;
				uiTimer.Start();
				Reflow();
				RefreshLive();
				AnimateWindowRestore();
			};
			SelectSection("Активность");
		}

		[DllImport("dwmapi.dll")]
		private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

		internal void StartBackgroundServices()
		{
			if (!Program.Offline)
			{
				Engine.Start();
			}
			RestoreAccountSession();
		}

		private void UpdateWindowActivity()
		{
			bool flag = IsVisible && WindowState != WindowState.Minimized;
			Engine.InterfaceOpen = flag;
			if (flag)
			{
				uiTimer.Start();
				RefreshLive();
			}
			else
			{
				uiTimer.Stop();
				ResetWindowMotion();
				StopMotion();
			}
		}

		private System.Windows.Media.Brush Brush(string name)
		{
			return (System.Windows.Media.Brush)FindResource(name);
		}

		private static Settings Clone(Settings s)
		{
			JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
			return javaScriptSerializer.Deserialize<Settings>(javaScriptSerializer.Serialize(s));
		}

		private void LoadDrafts()
		{
			Settings settings = Settings.Load();
			localPro = settings.LocalPro;
			drafts = new Drafts
			{
				Music = Clone(settings),
				Own = Clone(settings),
				Picture = (File.Exists(Settings.OwnPicturePath) ? Settings.OwnPicturePath : null),
				MusicPicture = (File.Exists(Settings.FallbackPicturePath) ? Settings.FallbackPicturePath : null)
			};
			try
			{
				if (File.Exists(DraftPath))
				{
					drafts = new JavaScriptSerializer
					{
						MaxJsonLength = 4000000
					}.Deserialize<Drafts>(File.ReadAllText(DraftPath));
				}
			}
			catch (Exception ex)
			{
				Log.Write("Draft read: " + ex.Message);
			}
			if (drafts == null || drafts.Music == null || drafts.Own == null)
			{
				throw new InvalidDataException("Не удалось прочитать черновики. Исходный drafts.json сохранён.");
			}
			dirtyMusic = drafts.DirtyMusic;
			dirtyOwn = drafts.DirtyOwn;
		}

		internal void PersistDrafts()
		{
			try
			{
				Atomic.Write(DraftPath, new JavaScriptSerializer().Serialize(drafts));
			}
			catch (Exception ex)
			{
				Notify("Не удалось сохранить черновик: " + ex.Message, true);
			}
		}

		private void ProtectUserText()
        {
            foreach(var field in new TextBlock[] {trackTitle, trackArtist, previewTitle, previewArtist, dashboardLyric, accountName, accountMenuName, accountInitial, discordIdentityName, discordIdentityInitial, discordNowcastBio, offerPreviewName, offerPreviewBio, lastOwnTitle, offerStatusTitle}) UiLanguage.UserText(field);
        }

		private TextBlock TextLine(string text, double size, bool muted)
		{
			return new TextBlock
			{
				Text = text,
				FontSize = size,
				Foreground = Brush(muted ? "Muted" : "Ink"),
				TextWrapping = TextWrapping.Wrap,
				LineHeight = size * 1.45
			};
		}

		private System.Windows.Controls.Button ActionButton(string text, Action action, bool primary = false)
		{
			System.Windows.Controls.Button button = new System.Windows.Controls.Button
			{
				Content = text,
				Margin = new Thickness(0.0, 0.0, 8.0, 8.0)
			};
			if (primary)
			{
				button.Style = (Style)FindResource("Primary");
			}
			bool busy = false;
			int last = 0;
			button.Click += delegate
			{
				int tickCount = Environment.TickCount;
				if (busy || (last != 0 && (uint)(tickCount - last) < 180u))
				{
					return;
				}
				busy = true;
				last = tickCount;
				try
				{
					Guard(action);
				}
				finally
				{
					busy = false;
				}
			};
			AttachMotion(button);
			return button;
		}

		private void AttachMotion(System.Windows.Controls.Button b)
		{
			if ((bool)b.GetValue(MotionAttachedProperty))
			{
				return;
			}
			b.SetValue(MotionAttachedProperty, true);
			b.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
			ScaleTransform scale = new ScaleTransform(1.0, 1.0);
			b.RenderTransform = scale;
			bool keyboardFocus = false;
			Action<double, int> press = (double value, int duration) =>
			{
				if (b.Style != (Style)FindResource("Nav"))
				{
					PressMotion(scale, value, duration);
				}
			};
			b.MouseEnter += delegate
			{
				Glow(b, "HoverGlow", 0.075);
			};
			b.MouseLeave += delegate
			{
				Glow(b, "HoverGlow", (keyboardFocus && b.IsKeyboardFocused) ? 0.045 : 0.0);
				press(1.0, 220);
			};
			b.GotKeyboardFocus += delegate
			{
				keyboardFocus = Keyboard.IsKeyDown(Key.Tab);
				Shell shell = this;
				System.Windows.Controls.Button control = b;
				double to = (keyboardFocus ? 0.06 : (b.IsMouseOver ? 0.075 : 0.0));
				shell.Glow(control, "HoverGlow", to);
			};
			b.LostKeyboardFocus += delegate
			{
				Glow(b, "HoverGlow", b.IsMouseOver ? 0.075 : 0.0);
			};
			b.PreviewKeyDown += (object sender, System.Windows.Input.KeyEventArgs e) =>
			{
				keyboardFocus = true;
				Glow(b, "HoverGlow", 0.06);
				if (e.Key == Key.Space || e.Key == Key.Return)
				{
					press(0.985, 100);
				}
			};
			b.PreviewKeyUp += (object sender, System.Windows.Input.KeyEventArgs e) =>
			{
				if (e.Key == Key.Space || e.Key == Key.Return)
				{
					press(1.0, 220);
				}
			};
			b.PreviewMouseLeftButtonDown += delegate
			{
				keyboardFocus = false;
				press(0.985, 100);
			};
			b.PreviewMouseLeftButtonUp += delegate
			{
				press(1.0, 200);
			};
			b.LostMouseCapture += delegate
			{
				press(1.0, 200);
			};
		}

		private void PressMotion(ScaleTransform scale, double to, int duration)
		{
			double scaleX = scale.ScaleX;
			double scaleX2 = (scale.ScaleY = to);
			scale.ScaleX = scaleX2;
			if (!MotionAllowed)
			{
				scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
				scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
				return;
			}
			DoubleAnimation animation = new DoubleAnimation(scaleX, to, TimeSpan.FromMilliseconds(duration))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				},
				FillBehavior = FillBehavior.Stop
			};
			scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation, HandoffBehavior.SnapshotAndReplace);
			scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation, HandoffBehavior.SnapshotAndReplace);
		}

		private void Animate(UIElement target, DependencyProperty property, double to, int milliseconds)
		{
			if (!MotionAllowed)
			{
				target.BeginAnimation(property, null);
				target.SetValue(property, to);
				return;
			}
			DoubleAnimation animation = new DoubleAnimation((double)target.GetValue(property), to, TimeSpan.FromMilliseconds(milliseconds))
			{
				EasingFunction = new QuadraticEase
				{
					EasingMode = EasingMode.EaseOut
				},
				FillBehavior = FillBehavior.Stop
			};
			target.SetValue(property, to);
			target.BeginAnimation(property, animation, HandoffBehavior.SnapshotAndReplace);
		}

		private void StopMotion()
		{
			ClearSectionTransition();
			PresetArtwork.StopActive();
			StopTree(this);
			foreach (StackPanel value in Pages.Values)
			{
				value.BeginAnimation(UIElement.OpacityProperty, null);
			}
			editor.BeginAnimation(UIElement.OpacityProperty, null);
			preview.BeginAnimation(UIElement.OpacityProperty, null);
			navPosition.BeginAnimation(TranslateTransform.YProperty, null);
		}

		private void StopTree(DependencyObject root)
		{
			SmoothExpander smoothExpander = root as SmoothExpander;
			if (smoothExpander != null)
			{
				smoothExpander.CompleteTransition();
			}
			UIElement uIElement = root as UIElement;
			if (uIElement != null)
			{
				uIElement.BeginAnimation(UIElement.OpacityProperty, null);
			}
			Border border = root as Border;
			if (border != null && (border.Name == "HoverGlow" || border.Name == "FocusHalo"))
			{
				border.Opacity = 0.0;
			}
			TranslateTransform translateTransform = ((uIElement == null) ? null : (uIElement.RenderTransform as TranslateTransform));
			if (translateTransform != null && !translateTransform.IsFrozen)
			{
				translateTransform.BeginAnimation(TranslateTransform.XProperty, null);
				translateTransform.BeginAnimation(TranslateTransform.YProperty, null);
			}
			ScaleTransform scaleTransform = ((uIElement == null) ? null : (uIElement.RenderTransform as ScaleTransform));
			if (scaleTransform != null && !scaleTransform.IsFrozen)
			{
				scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
				scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
				double scaleX = (scaleTransform.ScaleY = 1.0);
				scaleTransform.ScaleX = scaleX;
			}
			for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
			{
				StopTree(VisualTreeHelper.GetChild(root, i));
			}
		}

		private StackPanel Page(string name)
		{
			StackPanel stackPanel = new StackPanel
			{
				Visibility = Visibility.Collapsed,
				Margin = new Thickness(0.0, 0.0, 0.0, 24.0)
			};
			Pages[name] = stackPanel;
			pageHost.Children.Add(stackPanel);
			return stackPanel;
		}

		private void Build()
		{
			Grid grid = new Grid
			{
				Background = Background
			};
			TextOptions.SetTextFormattingMode(grid, TextFormattingMode.Display);
			TextOptions.SetTextRenderingMode(grid, TextRenderingMode.ClearType);
			Content = grid; BuildTopNavigation(grid);
            Grid grid4 = new Grid();
			grid4.RowDefinitions.Add(new RowDefinition());
			Grid.SetRow(grid4, 1);
			grid.Children.Add(grid4);
			body.Margin = new Thickness(26.0, 24.0, 26.0, 18.0);
			body.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			Border element2 = new Border
			{
				Background = Brush("Workspace"),
				BorderBrush = Brush("Line"),
				CornerRadius = new CornerRadius(15.0),
				BorderThickness = new Thickness(1.0),
				Margin = new Thickness(20.0, 8.0, 20.0, 20.0),
				Child = body
			};
			grid4.Children.Add(element2);
			body.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			body.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			body.RowDefinitions.Add(new RowDefinition());
			body.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			body.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			Grid grid5 = new Grid
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 20.0)
			};
			grid5.ColumnDefinitions.Add(new ColumnDefinition());
			grid5.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			body.Children.Add(grid5);
			StackPanel stackPanel3 = new StackPanel();
			grid5.Children.Add(stackPanel3);
			title.FontSize = 33.0;
			title.FontWeight = FontWeights.SemiBold;
			title.LineHeight = 38.0;
			stackPanel3.Children.Add(title);
			subtitle.FontSize = 13.0;
			subtitle.Foreground = Brush("Muted");
			subtitle.Margin = new Thickness(0.0, 6.0, 12.0, 0.0);
			stackPanel3.Children.Add(subtitle);
			feedback = TextLine("", 13.0, true);
			feedback.Margin = new Thickness(0.0, 9.0, 12.0, 0.0);
			feedback.Visibility = Visibility.Collapsed;
			AutomationProperties.SetLiveSetting(feedback, AutomationLiveSetting.Polite);
			stackPanel3.Children.Add(feedback);
			StackPanel stackPanel4 = new StackPanel
			{
				HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Center,
				MaxWidth = 240.0
			};
			Grid.SetColumn(stackPanel4, 1);
			grid5.Children.Add(stackPanel4);
			connection.FontSize = 12.0;
			connection.Foreground = Brush("Accent");
			stackPanel4.Children.Add(connection);
			publication.FontSize = 12.0;
			publication.Foreground = Brush("Muted");
			publication.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
			stackPanel4.Children.Add(publication);
			Grid grid6 = new Grid
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 14.0)
			};
			Grid.SetRow(grid6, 1);
			body.Children.Add(grid6);
			StackPanel stackPanel5 = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal
			};
			grid6.Children.Add(stackPanel5);
			dashboardBack = ActionButton("←  Обзор", BackToActivity);
			dashboardBack.Margin = new Thickness(0.0, 0.0, 14.0, 0.0);
			stackPanel5.Children.Add(dashboardBack);
			musicTab = ActionButton("Музыка", () =>
			{
				SelectTab("Музыка");
			});
			ownTab = ActionButton("Свой статус", () =>
			{
				SelectTab("Свой статус");
			});
			stackPanel5.Children.Add(musicTab);
			stackPanel5.Children.Add(ownTab);
			System.Windows.Controls.Button[] array = new System.Windows.Controls.Button[2] { musicTab, ownTab };
			foreach (System.Windows.Controls.Button obj in array)
			{
				obj.Style = (Style)FindResource("ActivityTab");
				obj.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
			}
			Controls["tabs"] = stackPanel5;
			pause.Content = "Приостановить публикацию";
			pause.Style = (Style)FindResource(typeof(System.Windows.Controls.Button));
			pause.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			pause.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
			pause.Click += delegate
			{
				if (Engine.HiddenUntil > DateTime.Now)
				{
					Engine.Show();
				}
				else
				{
					Engine.Hide(TimeSpan.FromDays(365.0));
				}
				RefreshLive();
			};
			ScrollViewer scrollViewer = new ScrollViewer
			{
				Content = pageHost,
				Padding = new Thickness(0.0, 0.0, 8.0, 0.0)
			};
			EnablePageWheel(scrollViewer);
			InstallPageViewport(scrollViewer);
			Controls["scroll"] = scrollViewer;
			Page("Активность").Children.Add(activityLayout);
			activityLayout.ColumnDefinitions.Add(new ColumnDefinition());
			activityLayout.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(24.0)
			});
			activityLayout.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(336.0)
			});
			activityLayout.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			activityLayout.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			editor.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
			editorSurface = new Border
			{
				Background = Brush("Surface"),
				Padding = new Thickness(18.0),
				CornerRadius = new CornerRadius(11.0),
				Child = editor
			};
			activityLayout.Children.Add(editorSurface);
			BuildActivityDashboard();
			musicPage = new StackPanel();
			ownPage = new StackPanel
			{
				Visibility = Visibility.Collapsed
			};
			editor.Children.Add(musicPage);
			editor.Children.Add(ownPage);
			BuildMusic();
			BuildOwn();
			BuildPreview();
			BuildPresets();
			BuildApps();
			BuildBadges();
			BuildAccountProfile();
			BuildProfile();
			BuildMarketPage();
			BuildStatistics();
			BuildAuthorPage();
			BuildSettings();
			footer.BorderBrush = Brush("Line");
			footer.BorderThickness = new Thickness(0.0, 1.0, 0.0, 0.0);
			footer.Padding = new Thickness(0.0, 16.0, 0.0, 0.0);
			Grid.SetRow(footer, 3);
			body.Children.Add(footer);
			Grid grid7 = new Grid();
			grid7.ColumnDefinitions.Add(new ColumnDefinition());
			grid7.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			footer.Child = grid7;
			dirtyLabel.FontSize = 12.0;
			dirtyLabel.Foreground = Brush("Muted");
			dirtyLabel.Margin = new Thickness(0.0, 0.0, 16.0, 0.0);
			dirtyLabel.VerticalAlignment = VerticalAlignment.Center;
			grid7.Children.Add(dirtyLabel);
			WrapPanel wrapPanel = new WrapPanel
			{
				MaxWidth = 450.0,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Right
			};
			Grid.SetColumn(wrapPanel, 1);
			grid7.Children.Add(wrapPanel);
			apply.Content = "Применить";
			apply.Style = (Style)FindResource("Primary");
			apply.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			apply.Click += delegate
			{
				Guard(Apply);
			};
			wrapPanel.Children.Add(apply);
			trial.Content = "Попробовать";
			trial.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			trial.Click += delegate
			{
				Guard(Try);
			};
			wrapPanel.Children.Add(trial);
			back.Content = "Вернуть прежнее";
			back.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			back.Click += delegate
			{
				Engine.EndTrial();
				RefreshLive();
				Notify("Предыдущая активность восстановлена.");
			};
			wrapPanel.Children.Add(back);
			save.Content = "Сохранить статус";
			save.Click += delegate
			{
				Guard(SavePreset);
			};
			wrapPanel.Children.Add(save);
			wrapPanel.Children.Remove(apply);
			wrapPanel.Children.Add(apply);
			apply.Margin = new Thickness(0.0);
			array = new System.Windows.Controls.Button[4] { apply, trial, back, save };
			foreach (System.Windows.Controls.Button button2 in array)
			{
				button2.Margin = new Thickness(0.0, 0.0, (button2 != apply) ? 10 : 0, 8.0);
			}
			array = new System.Windows.Controls.Button[5] { apply, trial, back, save, pause };
			foreach (System.Windows.Controls.Button b in array)
			{
				AttachMotion(b);
			}
		}

		private void SectionHeading(StackPanel p, string heading, string hint = null)
		{
			p.Children.Add(new TextBlock
			{
				Text = heading,
				FontSize = 18.0,
				FontWeight = FontWeights.SemiBold,
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
			});
			if (hint != null)
			{
				TextBlock textBlock = TextLine(hint, 13.0, true);
				textBlock.Margin = new Thickness(0.0, 0.0, 0.0, 16.0);
				p.Children.Add(textBlock);
			}
		}

		private System.Windows.Controls.TextBox Field(StackPanel parent, string key, string label, string value, Action<string> changed, int limit = 128)
		{
			TextBlock textBlock = TextLine(label, 13.0, true);
			textBlock.Margin = new Thickness(0.0, 12.0, 0.0, 6.0);
			parent.Children.Add(textBlock);
			System.Windows.Controls.TextBox box = new System.Windows.Controls.TextBox
			{
				Text = (value ?? ""),
				MaxLength = limit
			};
			AutomationProperties.SetName(box, label);
			parent.Children.Add(box);
			Controls[key] = box;
			box.TextChanged += delegate
			{
				if (!loading)
				{
					changed(box.Text);
					Changed();
				}
			};
			return box;
		}

		private System.Windows.Controls.CheckBox Check(StackPanel parent, string key, string text, bool value, Action<bool> changed)
		{
			System.Windows.Controls.CheckBox c = new System.Windows.Controls.CheckBox
			{
				Content = text,
				IsChecked = value
			};
			parent.Children.Add(c);
			Controls[key] = c;
			c.Loaded += delegate
			{
				MoveSwitch(c, false);
			};
			c.Checked += delegate
			{
				MoveSwitch(c, true);
				if (!loading)
				{
					changed(true);
					Changed();
				}
			};
			c.Unchecked += delegate
			{
				MoveSwitch(c, true);
				if (!loading)
				{
					changed(false);
					Changed();
				}
			};
			return c;
		}

		private void MoveSwitch(System.Windows.Controls.CheckBox c, bool animate)
		{
			c.ApplyTemplate();
			if (c.Template == null)
			{
				return;
			}
			Border border = c.Template.FindName("Knob", c) as Border;
			if (border == null)
			{
				return;
			}
			TranslateTransform translateTransform = border.RenderTransform as TranslateTransform;
			if (translateTransform != null)
			{
				if (translateTransform.IsFrozen)
				{
					translateTransform = (TranslateTransform)(border.RenderTransform = translateTransform.Clone());
				}
				double x = translateTransform.X;
				double num = ((c.IsChecked == true) ? 16 : 0);
				translateTransform.BeginAnimation(TranslateTransform.XProperty, null);
				translateTransform.X = num;
				if (animate && IsVisible && SystemParameters.ClientAreaAnimation)
				{
					translateTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, num, TimeSpan.FromMilliseconds(180.0))
					{
						EasingFunction = new QuadraticEase
						{
							EasingMode = EasingMode.EaseOut
						},
						FillBehavior = FillBehavior.Stop
					}, HandoffBehavior.SnapshotAndReplace);
				}
			}
		}

		private System.Windows.Controls.ComboBox Choice(StackPanel parent, string key, string label, string[] captions, string[] values, string selected, Action<string> changed)
		{
			TextBlock textBlock = TextLine(label, 13.0, true);
			textBlock.Margin = new Thickness(0.0, 12.0, 0.0, 6.0);
			parent.Children.Add(textBlock);
			System.Windows.Controls.ComboBox c = new System.Windows.Controls.ComboBox();
			foreach (string newItem in captions)
			{
				c.Items.Add(newItem);
			}
			c.SelectedIndex = Math.Max(0, Array.IndexOf(values, selected));
			parent.Children.Add(c);
			Controls[key] = c;
			AutomationProperties.SetName(c, label);
			c.DropDownOpened += delegate
			{
				Popup popup = c.Template.FindName("PART_Popup", c) as Popup;
				if (popup != null)
				{
					popup.PopupAnimation = (SystemParameters.ClientAreaAnimation ? PopupAnimation.Fade : PopupAnimation.None);
				}
			};
			c.SelectionChanged += delegate
			{
				if (!loading && c.SelectedIndex >= 0)
				{
					changed(values[c.SelectedIndex]);
					Changed();
				}
			};
			return c;
		}

		private Expander More(StackPanel p, string header)
		{
			SmoothExpander smoothExpander = new SmoothExpander
			{
				Header = header,
				Style = (Style)FindResource(typeof(Expander))
			};
			StackPanel content = new StackPanel
			{
				Margin = new Thickness(0.0, 8.0, 0.0, 8.0)
			};
			smoothExpander.Content = content;
			p.Children.Add(smoothExpander);
			return smoothExpander;
		}

		private void Open(string path)
		{
			Process.Start(new ProcessStartInfo(path)
			{
				UseShellExecute = true
			});
		}

		internal void SelectSection(string name)
		{
			StartSectionTransition(name);
			if (name != "Мои статусы")
			{
				PresetArtwork.StopActive();
			}
			section = name;
			title.Text = ((name == "Оформление") ? "Оформление · Бета" : name);
			feedback.Visibility = Visibility.Collapsed;
			TextBlock textBlock = subtitle;
			string text;
			switch (name)
			{
			default:
				text = "Поведение и подключение";
				break;
			case "Оформление":
				text = "Оформление профиля и работа с GIF";
				break;
			case "Приложения":
				text = "Переключение по запущенным программам";
				break;
			case "Мои статусы":
				text = "Твои сохранённые сценарии";
				break;
			case "Активность":
				text = "Управляй тем, что видят в Discord";
				break;
			}
			textBlock.Text = text;
			if (name == "Автор")
			{
				title.Text = "Профиль автора";
				subtitle.Text = "";
			}
			if (name == "Профиль")
			{
				LoadOwnerWorks();
				title.Text = "Мой профиль";
				subtitle.Text = "Настрой, как будет выглядеть твой профиль Nowcast";
				if (refreshAccountProfileView != null)
				{
					refreshAccountProfileView();
				}
			}
			foreach (KeyValuePair<string, StackPanel> page in Pages)
			{
				if (page.Key != name && page.Value.IsVisible)
				{
					StopTree(page.Value);
				}
				page.Value.Visibility = ((!(page.Key == name)) ? Visibility.Collapsed : Visibility.Visible);
			}
			UpdateTopNavigation(name);
            if (name == "Активность" && !activityEditing)
			{
				dashboardPublished = Settings.Load();
			}
			if (name == "Мои статусы")
			{
				RefreshPresets(false);
			}
			UpdateActivityMode();
			TextBlock textBlock2 = connection;
			Visibility visibility = (publication.Visibility = ((!(name == "Активность")) ? Visibility.Collapsed : Visibility.Visible));
			textBlock2.Visibility = visibility;
			System.Windows.Controls.Button button = pause;
			int visibility3;
			switch (name)
			{
			default:
				visibility3 = 0;
				break;
			case "Значки":
			case "Каталог":
			case "Статистика":
				visibility3 = 2;
				break;
			}
			button.Visibility = (Visibility)visibility3;
			badgeFooter.Visibility = ((!(name == "Значки") || BadgeRunner == null) ? Visibility.Collapsed : Visibility.Visible);
			((ScrollViewer)Controls["scroll"]).ScrollToTop();
			RevealPanel(Pages[name]);
			UpdatePositionTimer();
			UpdateActions();
			if (name == "Значки")
			{
				title.Text = "Фарм значков";
				subtitle.Text = "Перебор игр и накопление часов";
				RefreshBadges();
			}
			if (name == "Статистика")
			{
				subtitle.Text = "Время опубликованной активности на этом компьютере";
				PaintStatistics();
			}
			if (name == "Каталог")
			{
				if (!marketLoaded && !marketLoading)
				{
					OpenMarketPage();
				}
				title.Text = "Каталог";
				subtitle.Text = "";
			}
		}

		internal void SelectTab(string name)
		{
			activityEditing = true;
			UpdateActivityMode();
			tab = name;
			musicPage.Visibility = ((!(name == "Музыка")) ? Visibility.Collapsed : Visibility.Visible);
			ownPage.Visibility = ((!(name == "Свой статус")) ? Visibility.Collapsed : Visibility.Visible);
			UpdateActivityTabs();
			StopTree((name == "Музыка") ? ownPage : musicPage);
			((ScrollViewer)Controls["scroll"]).ScrollToTop();
			RevealPanel((name == "Музыка") ? musicPage : ownPage);
			RefreshPreview();
			UpdateActions();
		}

		internal void Reflow()
		{
			double num = ((ActualWidth > 0.0) ? ActualWidth : Width);
			body.Width = Math.Max(1.0, Math.Min(1600.0, num - 96.0));
            UpdateTopNavigation(section);
            ReflowStudioAppearance();
            ResizePresetCards(body.Width);
			StackPanel value;
			if (Pages.TryGetValue("Профиль", out value))
			{
				value.Width = Math.Max(1.0, Math.Min(980.0, body.Width - 8.0));
			}
			if (settingsGrid != null)
			{
				settingsGrid.Columns = ((body.Width < 710.0) ? 1 : 2);
			}
			bool flag = (narrow = body.Width < 735.0);
			activityLayout.ColumnDefinitions[0].Width = new GridLength(flag ? 1.0 : 0.56, GridUnitType.Star);
			activityLayout.ColumnDefinitions[1].Width = new GridLength((!flag) ? 24 : 0);
			activityLayout.ColumnDefinitions[2].Width = (flag ? new GridLength(0.0) : new GridLength(Math.Max(290.0, Math.Min(420.0, body.Width * 0.36))));
			Grid.SetColumn(previewColumn, (!flag) ? 2 : 0);
			Grid.SetRow(previewColumn, flag ? 1 : 0);
			previewColumn.Margin = new Thickness(0.0, flag ? 17 : 0, 0.0, 0.0);
			previewColumn.MaxWidth = 420.0;
			previewColumn.Width = (flag ? Math.Min(420.0, body.Width) : double.NaN);
			previewColumn.HorizontalAlignment = ((!flag) ? System.Windows.HorizontalAlignment.Stretch : System.Windows.HorizontalAlignment.Left);
			if (!DiscordMotionVisible())
			{
				StopDiscordMotion();
			}
			ResizeDashboard(flag);
			ResizeDiscordPreview(!flag && body.Width >= 1150.0);
		}

		private void Changed()
		{
			if (!loading)
			{
				if (tab == "Музыка")
				{
					dirtyMusic = (drafts.DirtyMusic = true);
				}
				else
				{
					dirtyOwn = (drafts.DirtyOwn = true);
				}
				toastUntil = DateTime.MinValue;
				draftTimer.Stop();
				draftTimer.Start();
				RefreshPreview();
				UpdateActions();
			}
		}

		private void LoadFields()
		{
			loading = true;
			try
			{
				SetText("musicName", drafts.Music.ActivityName);
				SetText("ownName", drafts.Own.ActivityName);
				SetText("ownTitle", drafts.Own.OwnTitle);
				SetText("ownLine", drafts.Own.OwnLine2);
				SetText("presetName", drafts.PresetName);
				SetText("minutes", drafts.Own.OwnMinutes.ToString());
				SetText("position", drafts.Own.OwnPosition.ToString());
				SetText("duration", drafts.Own.OwnDuration.ToString());
				SetText("imageUrl", drafts.Own.OwnImageUrl);
				SetText("b1label", drafts.Own.Button1Label);
				SetText("b1url", drafts.Own.Button1Url);
				SetText("b2label", drafts.Own.Button2Label);
				SetText("b2url", drafts.Own.Button2Url);
				((System.Windows.Controls.CheckBox)Controls["ownInvisible"]).IsChecked = drafts.Own.InvisibleActivityName;
				((System.Windows.Controls.CheckBox)Controls["musicInvisible"]).IsChecked = drafts.Music.InvisibleActivityName;
				((System.Windows.Controls.ComboBox)Controls["ownType"]).SelectedIndex = Math.Max(0, Array.IndexOf(new string[3] { "listening", "watching", "playing" }, drafts.Own.OwnType));
				((System.Windows.Controls.ComboBox)Controls["timing"]).SelectedIndex = Math.Max(0, Array.IndexOf(new string[3] { "elapsed", "music", "manual" }, drafts.Own.OwnTiming));
				UpdateTimingFields();
			}
			finally
			{
				loading = false;
			}
		}

		private void SetText(string key, string value)
		{
			((System.Windows.Controls.TextBox)Controls[key]).Text = value ?? "";
		}

		private Settings Current()
		{
			Settings settings = Clone((tab == "Музыка") ? drafts.Music : drafts.Own);
			settings.Own = tab == "Свой статус";
			settings.LocalPro = localPro;
			return settings;
		}

		private Preset Capture()
		{
			Preset preset = Preset.Capture(Current(), drafts.Picture);
			preset.Name = drafts.PresetName;
			if (drafts.EditingId.Length > 0)
			{
				preset.Id = drafts.EditingId;
			}
			preset.Validate();
			return preset;
		}

		private void ValidateOwn()
		{
			Preset preset = Library.Data.Presets.FirstOrDefault((Preset p) => p.Id == drafts.EditingId);
			if (preset != null)
			{
				Library.EnsureAccessible(preset);
			}
			string[] array;
			if (drafts.Own.OwnTiming == "manual")
			{
				array = new string[2] { "position", "duration" };
			}
			else
			{
				array = ((!(drafts.Own.OwnTiming == "elapsed")) ? new string[0] : new string[1] { "minutes" });
			}
			foreach (string key in array)
			{
				int result;
				if (!int.TryParse(((System.Windows.Controls.TextBox)Controls[key]).Text, out result))
				{
					throw new InvalidDataException("В настройках таймера нужны целые числа.");
				}
			}
			Capture();
		}

		internal void Apply()
		{
			Settings settings = Current();
			if (settings.Own)
			{
				ValidateOwn();
			}
			Settings settings2 = Settings.Load();
			if (settings.Own)
			{
				settings2 = Preset.Capture(settings, null).ApplyTo(settings2);
				settings2.ActivePresetId = drafts.EditingId;
			}
			else
			{
				settings2.Own = false;
				settings2.MusicType = settings.MusicType;
				settings2.ActivityName = settings.ActivityName;
				settings2.InvisibleActivityName = settings.InvisibleActivityName;
				settings2.InList = settings.InList;
				settings2.ShowPaused = settings.ShowPaused;
				settings2.PreferPlayingMedia = settings.PreferPlayingMedia;
				settings2.Lyrics = settings.Lyrics;
				settings2.CoverSource = settings.CoverSource;
				settings2.CoverSearch = settings.CoverSearch;
				settings2.HideAlbum = settings.HideAlbum;
				settings2.Hide = new List<string>(settings.Hide);
			}
			settings2.LocalPro = localPro;
			if (!settings2.Own && drafts.MusicPicture != null && File.Exists(drafts.MusicPicture) && !string.Equals(drafts.MusicPicture, Settings.FallbackPicturePath, StringComparison.OrdinalIgnoreCase))
			{
				File.Copy(drafts.MusicPicture, Settings.FallbackPicturePath, true);
			}
			if (settings2.Own && drafts.Picture != null && File.Exists(drafts.Picture))
			{
				File.Copy(drafts.Picture, Settings.OwnPicturePath + ".next", true);
			}
			settings2.Save();
			if (settings2.Own)
			{
				if (drafts.Picture == null)
				{
					if (File.Exists(Settings.OwnPicturePath))
					{
						File.Move(Settings.OwnPicturePath, Settings.OwnPicturePath + ".removed-" + DateTime.Now.Ticks);
					}
				}
				else if (File.Exists(Settings.OwnPicturePath + ".next"))
				{
					if (File.Exists(Settings.OwnPicturePath))
					{
						File.Replace(Settings.OwnPicturePath + ".next", Settings.OwnPicturePath, Settings.OwnPicturePath + ".bak");
					}
					else
					{
						File.Move(Settings.OwnPicturePath + ".next", Settings.OwnPicturePath);
					}
				}
			}
			Engine.EndTrial();
			Engine.Reload();
			Engine.Show();
			if (settings2.Own)
			{
				dirtyOwn = (drafts.DirtyOwn = false);
			}
			else
			{
				dirtyMusic = (drafts.DirtyMusic = false);
			}
			PersistDrafts();
			RefreshLive();
			Notify(Program.Offline ? "Настройки сохранены. Проверочный режим: RPC отключён." : "Настройки применены. Состояние публикации показано сверху.");
		}

		internal void Try()
		{
			Settings settings = Current();
			if (settings.Own)
			{
				ValidateOwn();
			}
			Engine.Try(settings, settings.Own ? drafts.Picture : Settings.OwnPicturePath);
			Engine.Show();
			RefreshLive();
			Notify("Временная проба. «Вернуть прежнее» восстановит предыдущий режим.");
		}

		internal void SavePreset()
		{
			ValidateOwn();
			Preset preset = Capture();
			Library.Save(preset);
			drafts.EditingId = preset.Id;
			PersistDrafts();
			RefreshPresets();
			Notify("Статус сохранён. Активность в Discord не изменена.");
		}

		private void UpdateActions()
		{
			bool flag = tab == "Свой статус";
			save.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
			back.Visibility = ((Engine == null || !Engine.IsTrying) ? Visibility.Collapsed : Visibility.Visible);
			if (DateTime.UtcNow > toastUntil)
			{
				TextBlock textBlock = dirtyLabel;
				string text;
				if (Engine != null && Engine.IsTrying)
				{
					text = "Временная проба";
				}
				else
				{
					text = ((flag ? dirtyOwn : dirtyMusic) ? "Черновик · есть изменения" : "Настройки сохранены");
				}
				textBlock.Text = text;
			}
			if (previewState != null)
			{
				bool flag2 = Engine != null && Engine.IsTrying;
				bool flag3 = (flag ? dirtyOwn : dirtyMusic);
				bool flag4 = Engine != null && Engine.HiddenUntil > DateTime.Now;
				TextBlock t = previewState;
				string value;
				if (flag2)
				{
					value = "Проба";
				}
				else if (activityEditing & flag3)
				{
					value = "Черновик";
				}
				else
				{
					value = (flag4 ? "Скрыта" : "Предпросмотр");
				}
				SetIfChanged(t, value);
				previewState.Foreground = Brush((flag2 || (activityEditing & flag3)) ? "Signal" : "Muted");
			}
			UpdateActivityTabs();
		}

		private void Notify(string message, bool error = false)
		{
			dirtyLabel.Text = message;
			dirtyLabel.Foreground = Brush(error ? "Accent" : "Muted");
			toastUntil = DateTime.UtcNow.AddSeconds(6.0);
			feedback.Text = message;
			feedback.Foreground = Brush(error ? "ErrorInk" : "Muted");
			feedback.Visibility = Visibility.Visible;
			feedback.BeginAnimation(UIElement.OpacityProperty, null);
			feedback.Opacity = (MotionAllowed ? 0.82 : 1.0);
			Animate(feedback, UIElement.OpacityProperty, 1.0, 160);
			dirtyLabel.Opacity = 0.6;
			Animate(dirtyLabel, UIElement.OpacityProperty, 1.0, 180);
		}

		private void Guard(Action action)
		{
			try
			{
				action();
			}
			catch (Exception ex)
			{
				Log.Write(ex.ToString());
				Notify(ex.Message, true);
				new DeletePresetDialog(this, "Не удалось выполнить действие", ex.Message, "", false).ShowDialog();
			}
		}

		internal void RefreshLive()
		{
			if (feedback != null && toastUntil != DateTime.MinValue && DateTime.UtcNow >= toastUntil)
			{
				feedback.Visibility = Visibility.Collapsed;
			}
			TextBlock t = connection;
			string value;
			if (Program.Offline)
			{
				value = "Проверочный режим · без RPC";
			}
			else
			{
				value = (Engine.DiscordState.StartsWith("connected") ? "Связь с Discord есть" : "Нет связи с приложением Discord");
			}
			SetIfChanged(t, value);
			if (settingsDiscordStatus != null)
			{
				SetIfChanged(settingsDiscordStatus, connection.Text);
				settingsDiscordStatus.Foreground = Brush((!Program.Offline && Engine.DiscordState.StartsWith("connected")) ? "Signal" : "Muted");
			}
			TextBlock t2 = publication;
			string value2;
			if (Engine.HiddenUntil > DateTime.Now)
			{
				value2 = "Активность скрыта";
			}
			else
			{
				value2 = (Program.Offline ? "Реальные источники не опрашиваются" : Engine.Status);
			}
			SetIfChanged(t2, value2);
			pause.Content = ((Engine.HiddenUntil > DateTime.Now) ? "Показать активность в Discord" : "Скрыть активность в Discord");
			if (section == "Активность" && tab == "Музыка")
			{
				string text = string.Join("|", from track in Engine.Sessions ?? new List<Track>()
					select track.App + ":" + track.Source.Name into x
					orderby x
					select x);
				if (text != sourceListKey)
				{
					sourceListKey = text;
					RefreshSources();
				}
			}
			Track musicTrack = Engine.MusicTrack;
			if (musicTrack != null)
			{
				heldTrack = musicTrack;
				missingAt = DateTime.MinValue;
			}
			else if (heldTrack != null)
			{
				if (missingAt == DateTime.MinValue)
				{
					missingAt = DateTime.UtcNow;
				}
				if ((DateTime.UtcNow - missingAt).TotalSeconds > 3.0)
				{
					heldTrack = null;
				}
			}
			musicTrack = heldTrack;
			SetIfChanged(trackTitle, (musicTrack == null) ? UiLanguage.T("Музыка пока не играет") : DisplayMediaText(musicTrack.Title, "Без названия"));
			SetIfChanged(trackArtist, (musicTrack == null) ? UiLanguage.T("Открой плеер и включи трек") : DisplayMediaText(musicTrack.Artist, "Исполнитель не указан"));
			SetIfChanged(trackState, (musicTrack == null) ? "Ожидание источника Windows" : ((musicTrack.IsPlaying ? "Воспроизводится" : "На паузе") + " · " + musicTrack.Source.Name));
			UpdateDashboardTrack(musicTrack);
			if (section == "Активность" && !activityEditing)
			{
				UpdateDashboardSources();
			}
			UpdatePositionTimer();
			if (section == "Активность")
			{
				UpdateDiscordIdentity();
			}
			if (((musicTrack == null) ? null : musicTrack.Key) != imageKey)
			{
				LoadMusicImage(musicTrack);
			}
			if (section == "Активность")
			{
				RefreshPreview();
			}
			UpdateActions();
			if (section == "Значки")
			{
				RefreshBadges();
			}
			if (section == "Приложения" && catalogState != null)
			{
				SetIfChanged(catalogState, "Состояние Discord: " + Engine.Status);
			}
		}

		private static void SetIfChanged(TextBlock t, string value)
		{
			if (t.Text != (value ?? ""))
			{
				t.Text = value ?? "";
				t.ToolTip = (string.IsNullOrEmpty(value) ? null : value);
			}
		}

		internal static string DisplayMediaText(string value, string fallback)
		{
			string input = new string((from c in value ?? ""
				select (!char.IsWhiteSpace(c)) ? c : ' ' into c
				where !char.IsControl(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format && c != '⠀'
				select c).ToArray());
			input = Regex.Replace(input, "\\s+", " ").Trim();
			if (input.Length != 0)
			{
				return input;
			}
			return UiLanguage.T(fallback);
		}

		private async void LoadMusicImage(Track track)
		{
			imageKey = ((track == null) ? null : track.Key);
			int version = ++imageVersion;
			musicImage = null;
			trackCover.Source = null;
			if (track == null)
			{
				return;
			}
			try
			{
				byte[] bytes = await Task.Run(() => Media.ReadThumbnail(track));
				if (version == imageVersion && !quitting)
				{
					musicImage = Decode(bytes);
					trackCover.Source = musicImage;
					FadeArtwork(trackCover);
					RefreshPreview();
					FadeArtwork(cover);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Local cover: " + ex.GetBaseException().Message);
			}
		}

		private static BitmapSource Decode(byte[] bytes)
		{
			if (bytes == null || bytes.Length == 0)
			{
				return null;
			}
			using (MemoryStream streamSource = new MemoryStream(bytes))
			{
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.DecodePixelWidth = 160;
				bitmapImage.StreamSource = streamSource;
				bitmapImage.EndInit();
				bitmapImage.Freeze();
				return bitmapImage;
			}
		}

		private async void ReadStaticImage(string path)
		{
			int version = ++staticImageVersion;
			try
			{
				BitmapSource source = await Task.Run(() => (path == null || !File.Exists(path)) ? null : Decode(File.ReadAllBytes(path)));
				if (!quitting && version == staticImageVersion)
				{
					ownImage = source;
					cover.Source = source;
					FadeArtwork(cover);
				}
			}
			catch (Exception ex)
			{
				if (version == staticImageVersion)
				{
					ownImage = null;
					cover.Source = null;
				}
				Log.Write("Preview image: " + ex.Message);
			}
		}

		private void RefreshPreview()
		{
			Engine.Trial trial = (activityEditing ? null : Engine.ActiveTrial);
			Settings settings;
			if (activityEditing)
			{
				settings = Current();
			}
			else
			{
				settings = ((trial != null) ? trial.Settings : (dashboardPublished ?? Settings.Load()));
			}
			bool own = settings.Own;
			Track track = heldTrack;
			previewUsesMusicClock = !own || settings.OwnTiming == "music";
			string text;
			if (settings.InvisibleActivityName)
			{
				text = "⠀";
			}
			else if (settings.ActivityName.Trim().Length > 0)
			{
				text = settings.ActivityName.Trim();
			}
			else
			{
				text = ((own || track == null) ? "Nowcast" : track.Source.Name);
			}
			string text2;
			if (own)
			{
				text2 = settings.OwnType;
			}
			else if (settings.MusicType == "auto")
			{
				text2 = ((track != null && track.Source.IsVideo) ? "watching" : "listening");
			}
			else
			{
				text2 = settings.MusicType;
			}
			bool flag = !own && track == null;
			SetIfChanged(previewHeader, flag ? "Активность" : (((text2 == "playing") ? "Играет в " : ((text2 == "watching") ? "Смотрит " : "Слушает ")) + text));
			TextBlock t = previewTitle;
			string value;
			if (own)
			{
				value = (string.IsNullOrWhiteSpace(settings.OwnTitle) ? "Текст твоей активности" : settings.OwnTitle);
			}
			else
			{
				value = (flag ? UiLanguage.T("Сейчас ничего не играет") : track.Title);
			}
			SetIfChanged(t, value);
			TextBlock t2 = previewArtist;
			string value2;
			if (own)
			{
				value2 = settings.OwnLine2;
			}
			else
			{
				value2 = (flag ? "" : track.Artist);
			}
			SetIfChanged(t2, value2);
			SetIfChanged(previewExtra, (own || track == null || settings.HideAlbum) ? "" : track.Album);
			if (own || settings.CoverSource == "picture")
			{
				string text3;
				if (activityEditing)
				{
					text3 = (own ? drafts.Picture : drafts.MusicPicture);
				}
				else if (own && trial != null)
				{
					text3 = trial.Picture;
				}
				else
				{
					text3 = (own ? Settings.OwnPicturePath : Settings.FallbackPicturePath);
				}
				DateTime dateTime = ((text3 != null && File.Exists(text3)) ? File.GetLastWriteTimeUtc(text3) : DateTime.MinValue);
				if (previewPicturePath != text3 || dateTime != previewPictureTime)
				{
					previewPicturePath = text3;
					previewPictureTime = dateTime;
					ownImage = null;
					ReadStaticImage(text3);
				}
				cover.Source = ownImage;
			}
			else
			{
				staticImageVersion++;
				previewPicturePath = null;
				previewPictureTime = DateTime.MinValue;
				cover.Source = ((settings.CoverSource == "none") ? null : musicImage);
			}
			if (!own && track != null)
			{
				Engine.PreviewSnapshot previewSnapshot = Engine.Preview;
				string lyric = ((settings.Lyrics && previewSnapshot != null && previewSnapshot.Track != null && previewSnapshot.Track.Key == track.Key) ? previewSnapshot.Lyric : null);
				StatusPreviewModel statusPreviewModel = StatusPreviewModel.Music(track, settings, cover.Source != null, lyric);
				SetIfChanged(previewHeader, statusPreviewModel.Header);
				SetIfChanged(previewTitle, DisplayMediaText(statusPreviewModel.Details, "Без названия"));
				SetIfChanged(previewArtist, DisplayMediaText(statusPreviewModel.State, "Исполнитель не указан"));
				SetIfChanged(previewExtra, statusPreviewModel.Extra);
			}
			double num = (own ? ((double)((settings.OwnTiming == "manual") ? settings.OwnPosition : (settings.OwnMinutes * 60))) : Engine.MusicPosition(track));
			double num2;
			if (own)
			{
				num2 = ((settings.OwnTiming == "manual") ? settings.OwnDuration : 0);
			}
			else
			{
				num2 = ((track == null) ? 0.0 : track.Duration);
			}
			if (own && settings.OwnTiming == "music")
			{
				num = Engine.MusicPosition(track);
				num2 = ((track == null) ? 0.0 : track.Duration);
			}
			string text4 = ((own || track == null) ? "" : track.Source.Name);
			if (!object.Equals(progress.Tag, text4))
			{
				progress.Tag = text4;
				progress.Foreground = ((text4.Length == 0) ? Brush("Accent") : new SolidColorBrush(SourceLogos.Accent(text4)));
			}
			progress.Value = ((num2 > 0.0) ? Math.Min(1.0, Math.Max(0.0, num / num2)) : 0.0);
			TextBlock t3 = previewTime;
			string value3;
			if (own && settings.OwnTiming == "music" && track == null)
			{
				value3 = "Нет музыки для таймера";
			}
			else
			{
				value3 = ((!own && track == null) ? "Ожидание воспроизведения" : (FormatTime(num) + ((num2 > 0.0) ? (" / " + FormatTime(num2)) : " прошло") + ((!own && track != null && !track.IsPlaying) ? " · пауза" : "")));
			}
			SetIfChanged(t3, value3);
			bool flag2 = ((!own) ? (track == null) : (settings.OwnTiming == "music" && track == null));
			previewTimeline.Visibility = (flag2 ? Visibility.Collapsed : Visibility.Visible);
			System.Windows.Controls.ProgressBar progressBar = progress;
			Visibility visibility = (previewTotalTime.Visibility = ((!(num2 > 0.0)) ? Visibility.Collapsed : Visibility.Visible));
			progressBar.Visibility = visibility;
			SetIfChanged(previewElapsedTime, FormatTime(num) + ((num2 <= 0.0) ? " прошло" : ""));
			SetIfChanged(previewTotalTime, FormatTime(num2));
			previewTime.Visibility = ((!flag2 || flag) ? Visibility.Collapsed : Visibility.Visible);
			previewArtist.Visibility = (string.IsNullOrWhiteSpace(previewArtist.Text) ? Visibility.Collapsed : Visibility.Visible);
			previewExtra.Visibility = (string.IsNullOrWhiteSpace(previewExtra.Text) ? Visibility.Collapsed : Visibility.Visible);
			string text5;
			if (own && activityEditing)
			{
				text5 = "Изменения отправляются по кнопке «Применить».";
			}
			else
			{
				text5 = ((!own && track != null && !track.IsPlaying && !settings.ShowPaused) ? "На паузе эта активность будет скрыта." : "");
			}
			SetIfChanged(previewCaption, text5);
			previewCaption.Visibility = ((text5.Length <= 0) ? Visibility.Collapsed : Visibility.Visible);
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			if (own)
			{
				if (!settings.LocalPro)
				{
					list.Add(new Dictionary<string, object>
					{
						{ "label", "Получить Nowcast" },
						{ "url", "https://discord-nowcast.ru/" }
					});
				}
				string[][] array = new string[2][]
				{
					new string[2]
					{
						settings.LocalPro ? settings.Button1Label : "",
						settings.Button1Url
					},
					new string[2] { settings.Button2Label, settings.Button2Url }
				};
				foreach (string[] array2 in array)
				{
					if (!string.IsNullOrWhiteSpace(array2[0]))
					{
						try
						{
							Preset.ValidateButton(array2[0], array2[1]);
							list.Add(new Dictionary<string, object>
							{
								{
									"label",
									array2[0]
								},
								{
									"url",
									array2[1]
								}
							});
						}
						catch (InvalidDataException)
						{
						}
					}
				}
			}
			else if (track != null)
			{
				list.Add(Activity.Button(track));
			}
			string text6 = string.Join("\n", list.Select((Dictionary<string, object> b) =>
			{
				object obj = b["label"];
				string obj2 = ((obj != null) ? obj.ToString() : null);
				object obj3 = b["url"];
				return obj2 + "\t" + ((obj3 != null) ? obj3.ToString() : null);
			}));
			if ((string)previewButtons.Tag != text6)
			{
				previewButtons.Tag = text6;
				previewButtons.Children.Clear();
				foreach (Dictionary<string, object> item in list)
				{
					string url = (string)item["url"];
					System.Windows.Controls.Button button = DashboardAction((string)item["label"], () =>
					{
						Open(url);
					});
					button.ToolTip = url;
					button.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
					button.Margin = new Thickness(0.0, 0.0, 6.0, 4.0);
					previewButtons.Children.Add(button);
				}
			}
			previewButtons.Visibility = ((previewButtons.Children.Count == 0) ? Visibility.Collapsed : Visibility.Visible);
		}

		internal static double Position(Track t)
		{
			if (t == null)
			{
				return 0.0;
			}
			double num = Math.Max(0.0, t.Position);
			if (t.IsPlaying && t.UpdatedAt > 0)
			{
				num += Math.Max(0.0, (double)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - t.UpdatedAt) / 1000.0);
			}
			if (!(t.Duration > 0.0))
			{
				return num;
			}
			return Math.Min(t.Duration, num);
		}

		private static string FormatTime(double seconds)
		{
			TimeSpan timeSpan = TimeSpan.FromSeconds(Math.Max(0.0, seconds));
			if (!(timeSpan.TotalHours >= 1.0))
			{
				return (int)timeSpan.TotalMinutes + ":" + timeSpan.Seconds.ToString("00");
			}
			return (int)timeSpan.TotalHours + ":" + timeSpan.Minutes.ToString("00") + ":" + timeSpan.Seconds.ToString("00");
		}

		private void RefreshSources()
		{
			sourceRows.Children.Clear();
			List<Track> list = Engine.Sessions ?? new List<Track>();
			string pinned = Engine.PinnedMusicSource;
			Settings savedSources = Settings.Load();
			var names = list.Where(t => !savedSources.Hides(t.App, t.Source.Name)).Select(t => t.Source.Name)
				.Concat(pinned == null ? new string[0] : new string[] {pinned}).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n).ToArray();
			Choice(sourceRows, "pinnedSource", "Источник для Discord", new string[] {"Автоматический выбор"}.Concat(names).ToArray(),
				new string[] {""}.Concat(names).ToArray(), pinned ?? "", value =>
				{
					Engine.PinMusicSource(value);
					UpdateDashboardSources();
				});
			sourceRows.Children.Add(TextLine("Выбранный источник закрепляется сразу и сохраняется после перезапуска. Если он недоступен, Nowcast ждёт его и не переключается на другие приложения.", 12.0, true));
			List<SourceChoice> list2 = drafts.Music.SourceChoices(list);
			sourceListKey = string.Join("|", from t in list
				select t.App + ":" + t.Source.Name into x
				orderby x
				select x);
			if (list2.Count == 0)
			{
				sourceRows.Children.Add(TextLine("Сейчас Windows не сообщает об источниках.", 13.0, true));
			}
			foreach (SourceChoice item in list2)
			{
				SourceChoice c = item;
				System.Windows.Controls.CheckBox box = new System.Windows.Controls.CheckBox
				{
					Content = c.Name,
					Tag = SourceLogos.Create(c.Name),
					IsChecked = c.IsShown,
					Style = (Style)FindResource("SourceSwitch"),
					Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
				};
				sourceRows.Children.Add(box);
				box.Loaded += delegate
				{
					MoveSwitch(box, false);
				};
				box.Checked += delegate
				{
					MoveSwitch(box, true);
					drafts.Music.SetHidden(c.App, c.Name, false);
					Changed();
				};
				box.Unchecked += delegate
				{
					MoveSwitch(box, true);
					drafts.Music.SetHidden(c.App, c.Name, true);
					Changed();
				};
			}
		}

		private async void PickPicture(bool own)
		{
			Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog
			{
				Filter = UiLanguage.T("Изображения|*.png;*.jpg;*.jpeg;*.gif;*.webp")
			};
			if (d.ShowDialog(this) != true)
			{
				return;
			}
			try
			{
				if (new FileInfo(d.FileName).Length > 67108864)
				{
					throw new InvalidDataException("Выбери изображение до 64 МиБ.");
				}
				byte[] bytes = await Task.Run(() => CoverImage.FromFile(d.FileName));
				if (!quitting)
				{
					string text = System.IO.Path.Combine(Log.Folder, own ? "draft-picture" : "draft-music-picture");
					File.WriteAllBytes(text, bytes);
					if (own)
					{
						drafts.Picture = text;
					}
					else
					{
						drafts.MusicPicture = text;
					}
					Changed();
					Notify("Изображение подготовлено. Оригинал сохранён.");
				}
			}
			catch (Exception ex)
			{
				Notify(ex.Message, true);
			}
		}

		private void BuildGif(StackPanel parent)
		{
			string selectedInput = null;
			TextBlock sourceInfo = TextLine("Исходник не выбран. Оригинал не изменяется.", 13.0, true);
			System.Windows.Controls.Button choose = ActionButton("Выбрать GIF…", () =>
			{
			});
			choose.Click += async delegate
			{
				Microsoft.Win32.OpenFileDialog input = new Microsoft.Win32.OpenFileDialog
				{
					Filter = "GIF|*.gif"
				};
				if (input.ShowDialog(this) != true)
				{
					return;
				}
				choose.IsEnabled = false;
				try
				{
					string text = await Task.Run(() => GifInfo.Describe(input.FileName));
					selectedInput = input.FileName;
					sourceInfo.Text = System.IO.Path.GetFileName(input.FileName) + "\n" + text;
				}
				catch (Exception ex)
				{
					selectedInput = null;
					sourceInfo.Text = ex.Message;
				}
				finally
				{
					choose.IsEnabled = true;
				}
			};
			parent.Children.Add(choose);
			parent.Children.Add(sourceInfo);
			StackPanel parent2 = (StackPanel)More(parent, "Размер и фрагмент").Content;
			Field(parent2, "gifOffset", "Начало фрагмента, секунды", "0", (string v) =>
			{
			}, 5);
			Field(parent2, "gifSeconds", "Длительность фрагмента, 1–12 секунд", "8", (string v) =>
			{
			}, 2);
			System.Windows.Controls.ComboBox size = Choice(parent2, "gifSize", "Максимальный размер", new string[3] { "448 × 448", "384 × 384", "256 × 256" }, new string[3] { "448", "384", "256" }, "448", (string v) =>
			{
			});
			TextBlock result = TextLine("", 13.0, true);
			result.Margin = new Thickness(0.0, 8.0, 0.0, 8.0);
			parent.Children.Add(result);
			System.Windows.Controls.Image resultPreview = new System.Windows.Controls.Image
			{
				MaxHeight = 156.0,
				MaxWidth = 240.0,
				Stretch = Stretch.Uniform,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				Visibility = Visibility.Collapsed
			};
			AutomationProperties.SetName(resultPreview, "Первый кадр готового GIF");
			parent.Children.Add(resultPreview);
			WrapPanel wrapPanel = new WrapPanel();
			System.Windows.Controls.Button run = ActionButton("Подготовить и сохранить…", () =>
			{
			});
			wrapPanel.Children.Add(run);
			run.Click += async delegate
			{
				if (gifCancel != null)
				{
					return;
				}
				try
				{
					int offset = int.Parse(((System.Windows.Controls.TextBox)Controls["gifOffset"]).Text);
					int seconds = int.Parse(((System.Windows.Controls.TextBox)Controls["gifSeconds"]).Text);
					if (offset < 0 || offset > 3600 || seconds < 1 || seconds > 12)
					{
						throw new InvalidDataException("Начало: 0–3600, длительность: 1–12 секунд.");
					}
					if (selectedInput == null)
					{
						throw new InvalidDataException("Сначала выбери GIF.");
					}
					string inputPath = selectedInput;
					Microsoft.Win32.SaveFileDialog output = new Microsoft.Win32.SaveFileDialog
					{
						Filter = "GIF|*.gif",
						FileName = "nowcast-ready.gif"
					};
					if (output.ShowDialog(this) == true)
					{
						if (string.Equals(System.IO.Path.GetFullPath(inputPath), System.IO.Path.GetFullPath(output.FileName), StringComparison.OrdinalIgnoreCase))
						{
							throw new InvalidDataException("Выбери другое имя: оригинал сохраняем.");
						}
						gifCancel = new CancellationTokenSource();
						run.IsEnabled = false;
						CancellationToken token = gifCancel.Token;
						int side = (new int[3] { 448, 384, 256 })[size.SelectedIndex];
						result.Text = "Обработка… Можно отменить.";
						resultPreview.Visibility = Visibility.Collapsed;
						resultPreview.Source = null;
						byte[] array = await Task.Run(() => GifPreparation.Prepare(inputPath, side, offset, seconds, token));
						token.ThrowIfCancellationRequested();
						File.WriteAllBytes(output.FileName, array);
						result.Text = "Готово. " + GifInfo.Describe(output.FileName) + "\n" + output.FileName;
						try
						{
							using (MemoryStream bitmapStream = new MemoryStream(array))
							{
								BitmapFrame source = new GifBitmapDecoder(bitmapStream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
								resultPreview.Source = source;
								resultPreview.Visibility = Visibility.Visible;
							}
						}
						catch (Exception ex)
						{
							Log.Write("GIF preview unavailable: " + ex.GetType().Name);
						}
					}
				}
				catch (OperationCanceledException)
				{
					result.Text = "Обработка отменена.";
				}
				catch (Exception ex3)
				{
					result.Text = ex3.Message;
				}
				finally
				{
					if (gifCancel != null)
					{
						gifCancel.Dispose();
						gifCancel = null;
					}
					run.IsEnabled = true;
				}
			};
			wrapPanel.Children.Add(ActionButton("Отменить", () =>
			{
				if (gifCancel != null)
				{
					gifCancel.Cancel();
				}
			}));
			parent.Children.Add(wrapPanel);
		}

		internal void HideToTray()
		{
			PersistDrafts();
			CloseDropdowns();
			Hide();
			ResetWindowMotion();
			Engine.InterfaceOpen = false;
			uiTimer.Stop();
			StopMotion();
		}

		internal void Restore()
		{
			ResetWindowMotion();
			Show();
			WindowState = lastVisibleState;
			Activate();
			Engine.InterfaceOpen = true;
			uiTimer.Start();
			RefreshLive();
			AnimateWindowRestore();
		}

		internal void Quit()
		{
			if (!quitting)
			{
				quitting = true;
				positionTimer.Stop();
				ResetWindowMotion();
				PersistDrafts();
				if (gifCancel != null)
				{
					gifCancel.Cancel();
				}
				uiTimer.Stop();
				draftTimer.Stop();
				StopMotion();
				badgeSearchTimer.Stop();
				if (badgeLoadCancellation != null)
				{
					badgeLoadCancellation.Cancel();
				}
				if (BadgeRunner != null)
				{
					BadgeRunner.Dispose();
				}
				StopUpdateChecks();
				tray.Visible = false;
				tray.ContextMenuStrip.Dispose();
				tray.Dispose();
				Engine.Stop();
				Close();
				if (System.Windows.Application.Current != null)
				{
					System.Windows.Application.Current.Shutdown();
				}
			}
		}

		internal void StartUpdateChecks() { }
		private void StopUpdateChecks()
		{
			updateTimer.Stop();
			if (updateNotice != null)
			{
				updateNotice.Close();
			}
		}

		private void CheckForUpdate(bool manual) { if (manual) Open("https://github.com/e3x4i/discord-nowcast-fix/releases"); }
		internal void PresentUpdate(UpdateGate.Release release, bool manualCheck)
		{
			if (release == null)
			{
				if (manualCheck)
				{
					ShowUpdateNotice("Обновлений нет", "Установлена актуальная версия Nowcast.");
				}
			}
			else if (manualCheck)
			{
				if (updateNotice != null)
				{
					updateNotice.Close();
				}
				InstallUpdate(release, false);
			}
			else if (announcedRevision != release.revision)
			{
				ShowUpdateNotice("Доступен Nowcast r" + release.revision, "Обновление готово к загрузке.", () =>
				{
					InstallUpdate(release, true);
				});
				announcedRevision = release.revision;
			}
		}

		private void InstallUpdate(UpdateGate.Release release, bool startDownload)
		{
			if (installingUpdate || quitting)
			{
				return;
			}
			installingUpdate = true;
			try
			{
				string text = UpdateGate.Prompt(release, startDownload);
				if (!string.IsNullOrEmpty(text))
				{
					RequestedInstaller = text;
					Quit();
				}
			}
			finally
			{
				installingUpdate = false;
			}
		}

		private void ShowUpdateNotice(string title, string message, Action install = null)
		{
			if (updateNotice != null)
			{
				updateNotice.Close();
			}
			Rect area = SystemParameters.WorkArea;
			Window notice = new Window
			{
				Title = title,
				ShowActivated = false,
				ShowInTaskbar = false,
				Topmost = true,
				WindowStyle = WindowStyle.None,
				ResizeMode = ResizeMode.NoResize,
				SizeToContent = SizeToContent.Height,
				Width = Math.Min(460.0, area.Width - 24.0),
				Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(26, 31, 40)),
				WindowStartupLocation = WindowStartupLocation.Manual
			};
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(24.0)
			};
			stackPanel.Children.Add(new TextBlock
			{
				Text = title,
				FontSize = 21.0,
				Foreground = System.Windows.Media.Brushes.White,
				TextWrapping = TextWrapping.Wrap
			});
			stackPanel.Children.Add(new TextBlock
			{
				Text = message,
				Margin = new Thickness(0.0, 10.0, 0.0, 14.0),
				FontSize = 15.0,
				Foreground = System.Windows.Media.Brushes.WhiteSmoke,
				TextWrapping = TextWrapping.Wrap
			});
			System.Windows.Controls.Button button = new System.Windows.Controls.Button
			{
				Content = "Закрыть",
				Padding = new Thickness(12.0, 4.0, 12.0, 4.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Right
			};
			button.Click += delegate
			{
				notice.Close();
			};
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Right
			};
			if (install != null)
			{
				System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
				{
					Content = "Обновить",
					Padding = button.Padding,
					Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
				};
				button2.Click += delegate
				{
					notice.Close();
					install();
				};
				stackPanel2.Children.Add(button2);
			}
			stackPanel2.Children.Add(button);
			stackPanel.Children.Add(stackPanel2);
			notice.Content = stackPanel;
			notice.SizeChanged += delegate
			{
				notice.Left = area.Right - notice.Width - 12.0;
				notice.Top = area.Bottom - notice.ActualHeight - 12.0;
			};
			DispatcherTimer timeout = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(15.0)
			};
			timeout.Tick += delegate
			{
				notice.Close();
			};
			notice.Closed += delegate
			{
				timeout.Stop();
				updateNotice = null;
			};
			UiLanguage.Observe(notice); updateNotice = notice;
			notice.Show();
			timeout.Start();
		}

		private void SetAccountDockCompact(bool compact)
		{
			if (accountDockLayout != null)
			{
				for (int i = 1; i < accountDockLayout.Children.Count; i++)
				{
					accountDockLayout.Children[i].Visibility = (compact ? Visibility.Collapsed : Visibility.Visible);
				}
				accountButton.Margin = (compact ? new Thickness(9.0, 10.0, 9.0, 15.0) : new Thickness(14.0, 10.0, 14.0, 15.0));
				accountButton.HorizontalContentAlignment = (compact ? System.Windows.HorizontalAlignment.Center : System.Windows.HorizontalAlignment.Stretch);
			}
		}

		private void CloseAccountMenu()
		{
			if (accountButton != null && accountButton.ContextMenu != null)
			{
				accountButton.ContextMenu.IsOpen = false;
			}
		}

		private void BuildAccountDock(Grid sidebar)
		{
			System.Windows.Controls.ContextMenu menu = new System.Windows.Controls.ContextMenu
			{
				Placement = PlacementMode.Top,
				VerticalOffset = -7.0,
				MinWidth = 208.0,
				Style = (Style)FindResource("AccountMenu")
			};
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(9.0, 8.0, 9.0, 7.0)
			};
			accountMenuName = TextLine("", 15.0, false);
			accountMenuName.FontWeight = FontWeights.SemiBold;
			accountMenuDetail = TextLine("", 11.0, true);
			stackPanel.Children.Add(accountMenuName);
			stackPanel.Children.Add(accountMenuDetail);
			menu.Tag = stackPanel;
			accountLogin = AccountMenuItem("Войти", ChangeAccountSession);
			menu.Items.Add(accountLogin);
			menu.Items.Add(AccountMenuItem("Мой профиль", () =>
			{
				SelectSection("Профиль");
			}));
			menu.Items.Add(AccountMenuItem("Каталог", () =>
			{
				SelectSection("Каталог");
			}));
			accountModeration = AccountMenuItem("Модерация каталога ↗", () =>
			{
				Open("https://accounts.discord-nowcast.ru/accounts/admin");
			});
			accountDiscord = AccountMenuItem("Привязать Discord", () =>
			{
				LinkAccountProvider("discord");
			});
			accountGoogle = AccountMenuItem("Привязать Google", () =>
			{
				LinkAccountProvider("google");
			});
			accountImportDiscord = AccountMenuItem("Импортировать оформление из Discord", ImportAccountDiscord);
			menu.Items.Add(accountDiscord);
			menu.Items.Add(accountGoogle);
			menu.Items.Add(AccountMenuItem("Статистика", () =>
			{
				SelectSection("Статистика");
			}));
			menu.Items.Add(AccountMenuItem("Настройки", () =>
			{
				SelectSection("Настройки");
			}));
			accountLogout = AccountMenuItem("Выйти из аккаунта", SignOutAccount);
			menu.Items.Add(accountLogout);
			menu.Opened += delegate
			{
				RenderAccountDock();
				if (MotionAllowed)
				{
					menu.Opacity = 0.92;
					Animate(menu, UIElement.OpacityProperty, 1.0, 140);
				}
			};
			menu.Closed += delegate
			{
				menu.BeginAnimation(UIElement.OpacityProperty, null);
				menu.Opacity = 1.0;
			};
			accountButton = ActionButton("", () =>
			{
				menu.IsOpen = true;
			});
			accountButton.Style = (Style)FindResource("AccountDock");
			accountButton.Margin = new Thickness(14.0, 10.0, 14.0, 15.0);
			accountButton.Padding = new Thickness(8.0, 6.0, 8.0, 6.0);
			accountButton.MinHeight = 57.0;
			accountButton.HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch;
			accountButton.Background = System.Windows.Media.Brushes.Transparent;
			accountButton.BorderThickness = new Thickness(0.0);
			accountButton.ToolTip = "Аккаунт Nowcast · открыть меню";
			accountButton.ContextMenu = menu;
			accountButton.SizeChanged += delegate
			{
				menu.MinWidth = Math.Max(208.0, accountButton.ActualWidth);
			};
			menu.PlacementTarget = accountButton;
			Grid.SetRow(accountButton, 3);
			sidebar.Children.Add(accountButton);
			Grid grid = (accountDockLayout = new Grid());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(42.0)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			accountAvatar = new Border
			{
				Width = 38.0,
				Height = 38.0,
				CornerRadius = new CornerRadius(19.0),
				Background = Brush("Raised"),
				VerticalAlignment = VerticalAlignment.Center
			};
			accountInitial = new TextBlock
			{
				FontSize = 13.0,
				FontWeight = FontWeights.SemiBold,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			accountAvatar.Child = accountInitial;
			grid.Children.Add(accountAvatar);
			StackPanel stackPanel2 = new StackPanel
			{
				Margin = new Thickness(7.0, 0.0, 3.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			accountName = new TextBlock
			{
				FontSize = 13.0,
				FontWeight = FontWeights.SemiBold,
				TextWrapping = TextWrapping.NoWrap,
				TextTrimming = TextTrimming.CharacterEllipsis,
				LineHeight = 17.0
			};
			accountLine = new TextBlock
			{
				FontSize = 11.0,
				Foreground = Brush("Muted"),
				TextWrapping = TextWrapping.NoWrap,
				TextTrimming = TextTrimming.CharacterEllipsis,
				LineHeight = 15.0
			};
			stackPanel2.Children.Add(accountName);
			accountLine.Text = "Free";
			accountPlanBadge = new Border
			{
				Child = accountLine,
				CornerRadius = new CornerRadius(5.0),
				Padding = new Thickness(7.0, 2.0, 7.0, 2.0),
				Margin = new Thickness(0.0, 4.0, 0.0, 0.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				Background = Brush("Raised")
			};
			stackPanel2.Children.Add(accountPlanBadge);
			Grid.SetColumn(stackPanel2, 1);
			grid.Children.Add(stackPanel2);
			accountButton.Content = grid;
			RenderAccountDock();
		}

		private void ShowCommunityLinks()
		{
			CompactDialog compactDialog = new CompactDialog("Поддержка и новости", "Nowcast 2.0 · сборка 3.4.2.20", this);
			System.Windows.Controls.Button button = CommunityLink(false, false);
			System.Windows.Controls.Button button2 = CommunityLink(true, false);
			button.Margin = new Thickness(0.0, 0.0, 0.0, 6.0);
			button2.Margin = new Thickness(0.0);
			compactDialog.Actions.Children.Add(button);
			compactDialog.Actions.Children.Add(button2);
			compactDialog.ShowDialog();
		}

		private System.Windows.Controls.MenuItem AccountMenuItem(string label, Action action)
		{
			System.Windows.Controls.MenuItem menuItem = new System.Windows.Controls.MenuItem();
			menuItem.Header = label;
			menuItem.Style = (Style)FindResource("AccountMenuItem");
			menuItem.Click += delegate
			{
				Guard(action);
			};
			return menuItem;
		}

		private string AccountPlan()
		{
			if (!(NowcastAccountClient.Value(accountProfile, "plan") == "pro"))
			{
				return "Free";
			}
			return "Pro";
		}

		private void RenderAccountDock()
		{
			if (accountName == null)
			{
				return;
			}
			bool flag = accountProfile == null;
			string text = NowcastAccountClient.Value(accountProfile, "role");
			statusAdminNav.Visibility = ((!(text == "admin") && !(text == "moderator")) ? Visibility.Collapsed : Visibility.Visible);
			UsageTime usage = Engine.Usage;
			string id;
			if (flag)
			{
				id = (accountClient.HasSession ? null : "guest");
			}
			else
			{
				id = "account/" + NowcastAccountClient.Value(accountProfile, "id");
			}
			usage.SelectAccount(id);
			int limit = Library.Limit;
			Library.AccountPro = !flag && AccountPlan() == "Pro";
			DateTimeOffset result;
			Library.AccountProUntil = (DateTimeOffset.TryParse(NowcastAccountClient.Value(accountProfile, "pro_until"), out result) ? new DateTimeOffset?(result) : ((DateTimeOffset?)null));
			if (limit != Library.Limit && Pages.ContainsKey("Мои статусы"))
			{
				RefreshPresets();
			}
			string text2 = DisplayMediaText(NowcastAccountClient.Value(accountProfile, "display_name"), "Профиль");
			accountName.Text = (flag ? UiLanguage.T("Гость") : text2);
			if (refreshAccountProfileView != null)
			{
				refreshAccountProfileView();
			}
			accountMenuName.Text = accountName.Text;
			Border border = accountPlanBadge;
			Shell shell = this;
			string name;
			if (flag)
			{
				name = "Raised";
			}
			else
			{
				name = ((AccountPlan() == "Pro") ? "StudioChip" : "Raised");
			}
			border.Background = shell.Brush(name);
			accountLine.Foreground = Brush((!flag && AccountPlan() == "Pro") ? "Signal" : "Muted");
			accountMenuDetail.Text = (flag ? "Аккаунт Nowcast" : "Nowcast 2.0 для Windows");
			accountLogin.Foreground = Brush(flag ? "Signal" : "Ink");
			if (accountOperation == null)
			{
				accountLine.Text = (flag ? "Войти в Nowcast" : "Nowcast 2.0");
			}
			else if (waitingForAccountLink != null)
			{
				accountLine.Text = "Подтверди в браузере";
			}
			else
			{
				accountLine.Text = (waitingForAccountBrowser ? "Войди в браузере" : "Подключение…");
			}
			System.Windows.Controls.MenuItem menuItem = accountLogin;
			string header;
			if (waitingForAccountLink != null)
			{
				header = "Отменить ожидание привязки";
			}
			else if (flag)
			{
				header = ((accountOperation == null) ? "Войти" : "Отменить вход");
			}
			else
			{
				header = "Обновить данные аккаунта";
			}
			menuItem.Header = header;
			accountLogin.IsEnabled = flag || accountOperation == null || waitingForAccountLink != null;
			accountLogin.Visibility = ((!flag && waitingForAccountLink == null) ? Visibility.Collapsed : Visibility.Visible);
			accountLogout.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
			accountLogout.IsEnabled = accountOperation == null;
			string text3 = NowcastAccountClient.Value(accountProfile, "role");
			accountModeration.Visibility = ((!(text3 == "admin") && !(text3 == "moderator")) ? Visibility.Collapsed : Visibility.Visible);
			UpdateMarketAccount();
			UpdateProviderMenu(accountDiscord, "discord");
			UpdateProviderMenu(accountGoogle, "google");
			Discord.UserProfile userProfile = NowcastAccountClient.LinkedDiscord(accountProfile);
			accountImportDiscord.Visibility = ((userProfile == null || string.IsNullOrEmpty(userProfile.Name)) ? Visibility.Collapsed : Visibility.Visible);
			if (appearanceImport != null)
			{
				appearanceImport.IsEnabled = accountOperation == null;
			}
			UpdateDiscordIdentity();
			if (refreshAppearancePreview != null)
			{
				refreshAppearancePreview();
			}
			accountInitial.Text = (flag ? "" : StringInfo.GetNextTextElement(text2).ToUpperInvariant());
			if (flag)
			{
				accountAvatar.Background = Brush("Raised");
				accountBannerImage = null;
				if (accountAvatar.Child == accountInitial)
				{
					accountAvatar.Child = UiIcons.Create("Профиль", Brush("Muted"), 16.0);
				}
			}
			else if (accountAvatar.Child != accountInitial)
			{
				accountAvatar.Child = accountInitial;
			}
			AutomationProperties.SetName(accountButton, flag ? "Гость, меню аккаунта" : (text2 + ", меню аккаунта"));
		}

		private void UpdateProviderMenu(System.Windows.Controls.MenuItem item, string provider)
		{
			bool flag = NowcastAccountClient.Includes(accountProfile, "available_providers", provider);
			bool flag2 = NowcastAccountClient.Includes(accountProfile, "linked_providers", provider);
			item.Visibility = ((!flag || flag2) ? Visibility.Collapsed : Visibility.Visible);
			item.IsEnabled = accountOperation == null;
		}

		private async void LinkAccountProvider(string provider)
		{
			if (accountOperation != null || accountProfile == null)
			{
				return;
			}
			string label = ((provider == "discord") ? "Discord" : "Google");
			await RunAccountOperation(async (CancellationToken token) =>
			{
				Dictionary<string, object> data = await accountClient.Profile(token);
				accountProfile = data;
				if (NowcastAccountClient.Includes(data, "linked_providers", provider))
				{
					shownDiscordIdentity = null;
					RenderAccountDock();
					Notify(label + " уже привязан.");
				}
				else
				{
					string text = await accountClient.Link(provider, token);
					Open(text);
					waitingForAccountLink = provider;
					RenderAccountDock();
					Notify(text.EndsWith("/signed-in") ? "В браузере войди в тот же аккаунт по почте и нажми «Привязать Discord»." : "Подтверди привязку в браузере. Профиль обновится автоматически.");
					using (CancellationTokenSource wait = CancellationTokenSource.CreateLinkedTokenSource(token))
					{
						wait.CancelAfter(TimeSpan.FromMinutes(3.0));
						while (!quitting)
						{
							await Task.Delay(TimeSpan.FromSeconds(3.0), wait.Token);
							Dictionary<string, object> data2 = await accountClient.Profile(wait.Token);
							if (NowcastAccountClient.Includes(data2, "linked_providers", provider))
							{
								accountProfile = data2;
								waitingForAccountLink = null;
								RenderAccountDock();
								Notify(label + " привязан. Профиль обновлён.");
								return;
							}
						}
					}
				}
			});
		}

		private async void ImportAccountDiscord()
        {
            if (accountOperation != null) return;
            if (Program.Offline) { Notify("В проверочном режиме вход отключён."); return; }
            await RunAccountOperation(async (CancellationToken token) =>
            {
                Notify("Подтверди вход в браузере, чтобы получить актуальное оформление Discord.");
                var imported = await accountClient.SignIn(url => Open(url), token);
                var identity = NowcastAccountClient.LinkedDiscord(imported);
                if (identity == null) throw new InvalidDataException("Discord не вернул данные профиля.");
                var avatarPath = await ImportDiscordImage(identity.Avatar, "avatar", token);
                var bannerPath = await ImportDiscordImage(identity.Banner, "banner", token);
                var color = identity.AccentColor.HasValue ? "#" + identity.AccentColor.Value.ToString("X6") : "#202024";
                var bio = Controls.ContainsKey("bio") ? ((System.Windows.Controls.TextBox)Controls["bio"]).Text : "";
                var data = new Dictionary<string,string> { {"avatar",avatarPath}, {"banner",bannerPath}, {"color",color}, {"bio",bio} };
                Atomic.Write(System.IO.Path.Combine(Log.Folder,"profile.json"),new JavaScriptSerializer().Serialize(data));
                accountProfile=imported;
                cosmeticsState.Imported=DiscordCosmetics.From(imported);cosmeticsState.Save();
                profileAvatar=avatarPath;profileBanner=bannerPath;
                appearanceImageVersion++;
                shownDiscordIdentity=null;
                if(Controls.ContainsKey("color")) ((System.Windows.Controls.TextBox)Controls["color"]).Text=color;
                RenderAccountDock();
                await UpdateAccountAvatar(accountProfile);
                if(refreshAppearancePreview!=null)refreshAppearancePreview();
                Notify("Имя, аватар, доступный баннер и цвет Discord импортированы. Набор сохранён локально.");
            });
        }
        private async Task<string> ImportDiscordImage(string url,string slot,CancellationToken token)
        {
            if(string.IsNullOrEmpty(url))return "";
            token.ThrowIfCancellationRequested();
            var bytes=await NowcastAccountClient.Avatar(url);
            token.ThrowIfCancellationRequested();
            if(bytes==null || bytes.Length==0)throw new InvalidDataException("Не удалось загрузить изображение Discord.");
            var file="discord-"+slot+"-"+Guid.NewGuid().ToString("N")+(new Uri(url).AbsolutePath.EndsWith(".gif")?".gif":".png");
            File.WriteAllBytes(System.IO.Path.Combine(Log.Folder,file),bytes);
            return file;
        }

        private async void RestoreAccountSession()
		{
			if (!Program.Offline && accountClient.HasSession && accountOperation == null)
			{
				await RunAccountOperation(async (CancellationToken token) =>
				{
					Dictionary<string, object> profile = await accountClient.Profile(token);
					accountAvatar.Background = Brush("Raised");
					accountBannerImage = null;
					accountProfile = profile;
					shownDiscordIdentity = null;
					RenderAccountDock();
					await UpdateAccountAvatar(profile);
				});
			}
		}

		private async void ChangeAccountSession()
		{
			if (accountOperation != null)
			{
				if (accountProfile == null || waitingForAccountLink != null)
				{
					accountOperation.Cancel();
				}
				return;
			}
			if (Program.Offline)
			{
				Notify("В проверочном режиме вход отключён.");
				return;
			}
			bool signingIn = !accountClient.HasSession;
			await RunAccountOperation(async (CancellationToken token) =>
			{
				if (signingIn)
				{
					bool flag = await accountClient.HasSignupProvider(token);
					Notify(flag ? "Заверши вход в браузере. В меню аккаунта можно отменить вход." : "Регистрация пока закрыта. С существующим аккаунтом можно войти через браузер.");
				}
				Dictionary<string, object> dictionary = ((!signingIn) ? (await accountClient.Profile(token)) : (await accountClient.SignIn((string url) =>
				{
					Open(url);
					waitingForAccountBrowser = true;
					RenderAccountDock();
				}, token)));
				Dictionary<string, object> profile = dictionary;
				waitingForAccountBrowser = false;
				accountAvatar.Background = Brush("Raised");
				accountBannerImage = null;
				accountProfile = profile;
				shownDiscordIdentity = null;
				RenderAccountDock();
				Notify(signingIn ? "Вход выполнен." : "Данные аккаунта обновлены.");
				await UpdateAccountAvatar(profile);
			});
		}

		private async void SignOutAccount()
		{
			if (accountOperation != null)
			{
				return;
			}
			await RunAccountOperation(async (CancellationToken token) =>
			{
				try
				{
					await accountClient.SignOut(token);
				}
				catch
				{
					Notify("На этом компьютере выход выполнен. Отзыв сессии на сервере не подтверждён: нет связи.", true);
					return;
				}
				finally
				{
					accountProfile = null;
				}
				Notify("Выход из аккаунта выполнен.");
			});
		}

		private async Task RunAccountOperation(Func<CancellationToken, Task> action)
		{
			using (CancellationTokenSource operation = new CancellationTokenSource())
			{
				accountOperation = operation;
				RenderAccountDock();
				try
				{
					await action(operation.Token);
				}
				catch (OperationCanceledException)
				{
					Notify((waitingForAccountLink != null) ? "Ожидание привязки завершено. Данные можно обновить из меню аккаунта." : "Вход отменён или время ожидания истекло.");
				}
				catch (UnauthorizedAccessException)
				{
					accountProfile = null;
					Notify("Сессия истекла. Войди снова.", true);
				}
				catch (Exception)
				{
					Notify("Не удалось связаться с аккаунтами Nowcast. Попробуй ещё раз.", true);
				}
				finally
				{
					waitingForAccountBrowser = false;
					waitingForAccountLink = null;
					accountOperation = null;
					RenderAccountDock();
				}
			}
		}

		private async Task UpdateAccountAvatar(Dictionary<string, object> profile)
		{
			accountAvatar.Background = Brush("Raised");
			accountInitial.Visibility = Visibility.Visible;
			accountBannerImage = null;
			Task<BitmapImage> task = LoadAccountArtwork(profile, "avatar", 72);
			Task<BitmapImage> bannerLoad = LoadAccountArtwork(profile, "banner", 640);
			BitmapImage image = await task;
			if (image == null && profile == accountProfile)
			{
				image = linkedDiscordAvatar as BitmapImage;
			}
			if (image == null)
			{
				Discord.UserProfile userProfile = NowcastAccountClient.LinkedDiscord(profile);
				if (userProfile != null)
				{
					try
					{
						image = await DiscordCardImage(userProfile.Avatar, 96);
					}
					catch (Exception)
					{
					}
				}
			}
			if (profile != accountProfile)
			{
				return;
			}
			if (image != null)
			{
				accountAvatar.Background = new ImageBrush(image)
				{
					Stretch = Stretch.UniformToFill
				};
				accountInitial.Visibility = Visibility.Collapsed;
			}
			BitmapImage bitmapImage = await bannerLoad;
			if (profile == accountProfile)
			{
				accountBannerImage = bitmapImage ?? linkedDiscordBanner;
				if (refreshAccountProfileView != null)
				{
					refreshAccountProfileView();
				}
			}
		}

		private static async Task<BitmapImage> LoadAccountArtwork(Dictionary<string, object> profile, string field, int width)
		{
			try
			{
				return await DiscordCardImage(NowcastAccountClient.Value(profile, field), width);
			}
			catch (Exception ex)
			{
				Log.Write("Account artwork unavailable: " + ex.GetType().Name);
				return null;
			}
		}

		private void BuildAccountProfile()
		{
			StackPanel page = Page("Профиль");
			page.MaxWidth = double.PositiveInfinity;
			page.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
			Grid profileLayout = new Grid();
			profileLayout.ColumnDefinitions.Add(new ColumnDefinition());
			profileLayout.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(20.0)
			});
			profileLayout.ColumnDefinitions.Add(new ColumnDefinition());
			profileLayout.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			profileLayout.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			page.Children.Add(profileLayout);
			StackPanel stackPanel = new StackPanel();
			profileLayout.Children.Add(stackPanel);
			string path = System.IO.Path.Combine(Log.Folder, "account-profile-draft.json");
			JavaScriptSerializer serializer = new JavaScriptSerializer
			{
				MaxJsonLength = 6000000
			};
			Border card = new Border
			{
				Background = Brush("Sidebar"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(14.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 16.0)
			};
			stackPanel.Children.Add(card);
			Grid grid = new Grid();
			grid.RowDefinitions.Add(new RowDefinition
			{
				Height = new GridLength(136.0)
			});
			grid.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			card.Child = grid;
			Border banner = new Border
			{
				CornerRadius = new CornerRadius(13.0, 13.0, 0.0, 0.0)
			};
			grid.Children.Add(banner);
			Grid grid2 = new Grid
			{
				Margin = new Thickness(20.0, 0.0, 20.0, 0.0)
			};
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition());
			StackPanel stackPanel2 = new StackPanel();
			Grid.SetRow(stackPanel2, 1);
			grid.Children.Add(stackPanel2);
			stackPanel2.Children.Add(grid2);
			Border avatar = new Border
			{
				Width = 82.0,
				Height = 82.0,
				CornerRadius = new CornerRadius(41.0),
				BorderThickness = new Thickness(4.0),
				BorderBrush = Brush("Surface"),
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(0.0, -22.0, 14.0, 0.0)
			};
			grid2.Children.Add(avatar);
			StackPanel stackPanel3 = new StackPanel
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 6.0)
			};
			Grid.SetColumn(stackPanel3, 1);
			grid2.Children.Add(stackPanel3);
			TextBlock initials = new TextBlock
			{
				FontSize = 24.0,
				FontWeight = FontWeights.SemiBold,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			avatar.Child = initials;
			TextBlock previewName = TextLine("", 22.0, false);
			previewName.FontWeight = FontWeights.SemiBold;
			stackPanel3.Children.Add(previewName);
			TextBlock previewHandle = TextLine("", 14.0, true);
			stackPanel3.Children.Add(previewHandle);
			TextBlock profileState = TextLine("", 12.0, true);
			profileState.Margin = new Thickness(0.0, 5.0, 0.0, 0.0);
			stackPanel3.Children.Add(profileState);
			TextBlock previewBio = TextLine("", 14.0, false);
			previewBio.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			stackPanel3.Children.Add(previewBio);
			WrapPanel wrapPanel = new WrapPanel();
			wrapPanel.Margin = new Thickness(18.0, 9.0, 18.0, 13.0);
			stackPanel2.Children.Add(wrapPanel);
			StackPanel stackPanel4 = new StackPanel();
			DockPanel dockPanel = new DockPanel();
			System.Windows.Controls.Button element = DashboardAction("Вся статистика →", () =>
			{
				SelectSection("Статистика");
			});
			DockPanel.SetDock(element, Dock.Right);
			dockPanel.Children.Add(element);
			TextBlock textBlock = TextLine("Активность на этом ПК", 17.0, false);
			textBlock.FontWeight = FontWeights.SemiBold;
			textBlock.VerticalAlignment = VerticalAlignment.Center;
			dockPanel.Children.Add(textBlock);
			stackPanel4.Children.Add(dockPanel);
			usageSummary = TextLine("", 14.0, true);
			usageSummary.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
			stackPanel4.Children.Add(usageSummary);
			stackPanel.Children.Add(new Border
			{
				Background = Brush("Surface"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(12.0),
				Padding = new Thickness(18.0, 12.0, 16.0, 15.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0),
				Child = stackPanel4
			});
			System.Windows.Controls.CheckBox showDraft = new System.Windows.Controls.CheckBox
			{
				Content = "Показать локальный черновик",
				Margin = new Thickness(0.0, 10.0, 0.0, 4.0)
			};
			StackPanel stackPanel5 = new StackPanel();
			stackPanel5.Children.Add(showDraft);
			ownerWorks = new StackPanel
			{
				MaxWidth = 520.0,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch
			};
			Border publications = new Border
			{
				VerticalAlignment = VerticalAlignment.Top,
				Background = Brush("Surface"),
				CornerRadius = new CornerRadius(12.0),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				Padding = new Thickness(18.0, 8.0, 18.0, 14.0),
				Child = ownerWorks
			};
			profileLayout.Children.Add(publications);
			profileLayout.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			StackPanel stackPanel6 = new StackPanel();
			Border editorCard = new Border
			{
				Background = Brush("Surface"),
				Padding = new Thickness(17.0),
				CornerRadius = new CornerRadius(11.0),
				Child = stackPanel6,
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
			};
			editorCard.Visibility = Visibility.Collapsed;
			stackPanel6.Children.Add(stackPanel5);
			profileLayout.Children.Add(editorCard);
			Action reflowProfile = () =>
			{
				bool flag = page.ActualWidth >= 740.0;
				Grid.SetColumn(publications, flag ? 2 : 0);
				Grid.SetRow(publications, (!flag) ? 1 : 0);
				profileLayout.ColumnDefinitions[0].Width = (flag ? new GridLength(390.0) : new GridLength(1.0, GridUnitType.Star));
				profileLayout.ColumnDefinitions[1].Width = new GridLength(flag ? 20 : 0);
				profileLayout.ColumnDefinitions[2].Width = (flag ? new GridLength(1.0, GridUnitType.Star) : new GridLength(0.0));
				Grid.SetColumn(editorCard, 0);
				Grid.SetRow(editorCard, 2);
				editorCard.Margin = new Thickness(0.0, (!flag) ? 16 : 0, 0.0, 12.0);
			};
			page.SizeChanged += delegate
			{
				reflowProfile();
			};
			reflowProfile();
			SectionHeading(stackPanel6, "Настройки профиля", "Изменения сразу видны в карточке слева или выше.");
			TextBlock status = TextLine("", 13.0, true);
			status.Visibility = Visibility.Collapsed;
			page.Children.Add(status);
			Grid grid3 = new Grid();
			grid3.ColumnDefinitions.Add(new ColumnDefinition());
			grid3.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(12.0)
			});
			grid3.ColumnDefinitions.Add(new ColumnDefinition());
			stackPanel6.Children.Add(grid3);
			StackPanel stackPanel7 = new StackPanel();
			StackPanel stackPanel8 = new StackPanel();
			Grid.SetColumn(stackPanel8, 2);
			grid3.Children.Add(stackPanel7);
			grid3.Children.Add(stackPanel8);
			System.Windows.Controls.TextBox name = ProfileInput(stackPanel7, "Отображаемое имя", 80);
			System.Windows.Controls.TextBox handle = ProfileInput(stackPanel8, "Логин", 24);
			TextBlock textBlock2 = TextLine("3–24 символа: a–z, 0–9 и _", 11.0, true);
			textBlock2.Margin = new Thickness(0.0, 5.0, 0.0, 0.0);
			stackPanel8.Children.Add(textBlock2);
			System.Windows.Controls.TextBox bio = ProfileInput(stackPanel6, "Описание", 500);
			bio.AcceptsReturn = true;
			bio.TextWrapping = TextWrapping.Wrap;
			bio.VerticalContentAlignment = VerticalAlignment.Top;
			bio.MinHeight = 80.0;
			TextBlock bioCount = TextLine("0 / 500", 11.0, true);
			bioCount.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
			stackPanel6.Children.Add(bioCount);
			System.Windows.Controls.TextBox accent = ProfileInput(stackPanel6, "Цвет профиля (#RRGGBB)", 7);
			WrapPanel wrapPanel2 = new WrapPanel
			{
				Margin = new Thickness(0.0, 8.0, 0.0, 2.0)
			};
			string[] array = new string[6] { "#373737", "#263A59", "#453652", "#29483F", "#593B36", "#4B4564" };
			foreach (string text in array)
			{
				string selectedColor = text;
				System.Windows.Controls.Button button = ActionButton("", () =>
				{
					accent.Text = selectedColor;
				});
				double num2 = (button.MinHeight = 28.0);
				double width = (button.Height = num2);
				button.Width = width;
				button.Padding = new Thickness(0.0);
				button.Margin = new Thickness(0.0, 0.0, 7.0, 0.0);
				button.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(text);
				button.ToolTip = text;
				AutomationProperties.SetName(button, "Цвет профиля " + text);
				wrapPanel2.Children.Add(button);
			}
			stackPanel6.Children.Add(wrapPanel2);
			stackPanel6.Children.Add(TextLine("Аватар и баннер: PNG или JPEG, до 2 МБ и 5 мегапикселей.", 11.0, true));
			StackPanel stackPanel9 = new StackPanel
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
			};
			WrapPanel wrapPanel3 = new WrapPanel();
			WrapPanel wrapPanel4 = new WrapPanel();
			stackPanel9.Children.Add(wrapPanel3);
			stackPanel9.Children.Add(wrapPanel4);
			stackPanel6.Children.Add(stackPanel9);
			WrapPanel wrapPanel5 = new WrapPanel
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
			};
			stackPanel6.Children.Add(wrapPanel5);
			string avatarData = null;
			string bannerData = null;
			ImageSource avatarImage = null;
			ImageSource bannerImage = null;
			System.Windows.Controls.Button profileAccountAction = null;
			bool avatarChanged = false;
			bool bannerChanged = false;
			System.Windows.Controls.CheckBox visibility = new System.Windows.Controls.CheckBox
			{
				Content = "Показывать привязанный Discord в публичном профиле",
				Margin = new Thickness(0.0, 8.0, 0.0, 8.0)
			};
			stackPanel6.Children.Add(visibility);
			System.Windows.Controls.Button linkDiscord = ActionButton("Привязать Discord", () =>
			{
				LinkAccountProvider("discord");
			});
			wrapPanel.Children.Add(linkDiscord);
			ProfileArtworkMotion avatarMotion = new ProfileArtworkMotion(avatar, 1800000);
			ProfileArtworkMotion bannerMotion = new ProfileArtworkMotion(banner, 3000000);
			Action repaint = () =>
			{
				bioCount.Text = bio.Text.Length + " / 500";
				showDraft.Visibility = ((accountProfile == null) ? Visibility.Collapsed : Visibility.Visible);
				bool flag = accountProfile == null || showDraft.IsChecked == true;
				SolidColorBrush solidColorBrush = PaintProfile(ProfileColor(flag ? accent.Text : NowcastAccountClient.Value(accountProfile, "accent"), "#373737"), previewName, previewHandle, profileState, previewBio, initials);
				Border border = card;
				System.Windows.Media.Brush background = (avatar.BorderBrush = solidColorBrush);
				border.Background = background;
				ImageSource imageSource = ((!flag) ? (accountBannerImage ?? linkedDiscordBanner) : ((bannerChanged || accountProfile == null) ? bannerImage : accountBannerImage));
				banner.Background = ((imageSource == null) ? Brush("Raised") : new ImageBrush(imageSource)
				{
					Stretch = Stretch.UniformToFill
				});
				ImageSource imageSource2 = ((!flag) ? linkedDiscordAvatar : ((avatarChanged || accountProfile == null) ? avatarImage : ((!(accountAvatar.Background is ImageBrush)) ? null : ((ImageBrush)accountAvatar.Background).ImageSource)));
				avatar.Background = ((imageSource2 == null) ? ((System.Windows.Media.Brush)solidColorBrush) : ((System.Windows.Media.Brush)new ImageBrush(imageSource2)
				{
					Stretch = Stretch.UniformToFill
				}));
				string text2 = (flag ? name.Text.Trim() : NowcastAccountClient.Value(accountProfile, "display_name"));
				initials.Text = (string.IsNullOrEmpty(text2) ? "N" : StringInfo.GetNextTextElement(text2).ToUpperInvariant());
				initials.Visibility = ((imageSource2 != null) ? Visibility.Collapsed : Visibility.Visible);
				previewName.Text = ((text2.Length > 0) ? text2 : "Гость");
				profileState.Text = "Локальный черновик";
				profileState.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
				string text3 = (flag ? handle.Text.Trim() : NowcastAccountClient.Value(accountProfile, "username"));
				previewHandle.Text = ((text3.Length == 0) ? "" : ("@" + text3));
				previewHandle.Visibility = ((text3.Length == 0) ? Visibility.Collapsed : Visibility.Visible);
				previewBio.Text = (flag ? bio.Text : NowcastAccountClient.Value(accountProfile, "bio"));
				previewBio.Visibility = (string.IsNullOrWhiteSpace(previewBio.Text) ? Visibility.Collapsed : Visibility.Visible);
				if (!flag && accountAvatar != null && accountAvatar.Background is ImageBrush)
				{
					avatar.Background = accountAvatar.Background;
					initials.Visibility = Visibility.Collapsed;
				}
				avatarMotion.Bind((flag && (avatarChanged || accountProfile == null)) ? avatarData : null, (flag && (avatarChanged || accountProfile == null)) ? null : NowcastAccountClient.Value(accountProfile, "avatar"));
				bannerMotion.Bind((flag && (bannerChanged || accountProfile == null)) ? bannerData : null, (flag && (bannerChanged || accountProfile == null)) ? null : NowcastAccountClient.Value(accountProfile, "banner"));
				linkDiscord.Visibility = ((!NowcastAccountClient.Includes(accountProfile, "available_providers", "discord") || NowcastAccountClient.Includes(accountProfile, "linked_providers", "discord")) ? Visibility.Collapsed : Visibility.Visible);
				linkDiscord.IsEnabled = accountOperation == null;
				if (profileAccountAction != null)
				{
					System.Windows.Controls.Button button4 = profileAccountAction;
					string content = ((accountOperation == null) ? ((accountProfile == null) ? "Войти в Nowcast" : "Обновить данные аккаунта") : ((accountProfile == null) ? "Отменить вход" : "Обновление…"));
					button4.Content = content;
					profileAccountAction.IsEnabled = accountProfile == null || accountOperation == null;
				}
			};
			showPublishedAccountProfile = () =>
			{
				showDraft.IsChecked = false;
				repaint();
			};
			showDraft.Checked += delegate
			{
				repaint();
			};
			showDraft.Unchecked += delegate
			{
				repaint();
			};
			System.Windows.Controls.TextBox[] array2 = new System.Windows.Controls.TextBox[4] { name, handle, bio, accent };
			for (int num = 0; num < array2.Length; num++)
			{
				array2[num].TextChanged += delegate
				{
					repaint();
				};
			}
			LocalAccountProfile saved = new LocalAccountProfile
			{
				Accent = "#373737"
			};
			if (File.Exists(path))
			{
				try
				{
					saved = serializer.Deserialize<LocalAccountProfile>(File.ReadAllText(path)) ?? saved;
				}
				catch (Exception ex)
				{
					status.Text = "Не удалось прочитать черновик: " + ex.GetType().Name;
					status.Visibility = Visibility.Visible;
				}
			}
			Action restore = () =>
			{
				avatarData = saved.Avatar;
				bannerData = saved.Banner;
				avatarImage = ProfileDraftImage(avatarData, 256);
				bannerImage = ProfileDraftImage(bannerData, 1000);
				name.Text = saved.DisplayName ?? "";
				handle.Text = saved.Username ?? "";
				bio.Text = saved.Bio ?? "";
				accent.Text = saved.Accent ?? "#373737";
				repaint();
			};
			string editorOwner = null;
			Action loadFields = () =>
			{
				if (accountProfile == null)
				{
					avatarChanged = (bannerChanged = false);
					restore();
				}
				else
				{
					name.Text = NowcastAccountClient.Value(accountProfile, "display_name");
					handle.Text = NowcastAccountClient.Value(accountProfile, "username");
					bio.Text = NowcastAccountClient.Value(accountProfile, "bio");
					string text2 = NowcastAccountClient.Value(accountProfile, "accent");
					accent.Text = (ProfileAccent.IsMatch(text2) ? text2 : "#373737");
					avatarChanged = (bannerChanged = false);
					avatarData = (bannerData = null);
					avatarImage = (bannerImage = null);
					object value;
					visibility.IsChecked = accountProfile.TryGetValue("discord_public", out value) && object.Equals(value, true);
					repaint();
				}
			};
			System.Windows.Controls.Button button2 = ActionButton("Редактировать профиль", () =>
			{
				bool flag = editorCard.Visibility != Visibility.Visible;
				editorCard.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
				if (flag)
				{
					loadFields();
				}
				showDraft.IsChecked = flag;
				reflowProfile();
			});
			button2.Style = (Style)FindResource("Primary");
			wrapPanel.Children.Add(button2);
			refreshAccountProfileView = () =>
			{
				string text2 = NowcastAccountClient.Value(accountProfile, "id");
				if (text2 != editorOwner)
				{
					editorOwner = text2;
					editorCard.Visibility = Visibility.Collapsed;
					avatarChanged = (bannerChanged = false);
					showDraft.IsChecked = false;
					loadFields();
					reflowProfile();
					if (ownerWorks != null)
					{
						ownerWorks.Children.Clear();
						ownerVersion++;
						if (section == "Профиль")
						{
							LoadOwnerWorks();
						}
					}
					if (usageSummary != null)
					{
						usageSummary.Text = Engine.Usage.Summary();
					}
				}
				visibility.Visibility = ((accountProfile == null || !accountProfile.ContainsKey("discord_public") || NowcastAccountClient.LinkedDiscord(accountProfile) == null) ? Visibility.Collapsed : Visibility.Visible);
				repaint();
			};
			restore();
			profileAccountAction = ActionButton((accountProfile == null) ? "Войти в Nowcast" : "Обновить данные аккаунта", ChangeAccountSession);
			wrapPanel.Children.Add(profileAccountAction);
			wrapPanel.Children.Add(ActionButton("Каталог", () =>
			{
				SelectSection("Каталог");
			}));
			editorCard.PreviewGotKeyboardFocus += delegate
			{
				if (accountProfile != null)
				{
					showDraft.IsChecked = true;
				}
			};
			wrapPanel3.Children.Add(ActionButton("Загрузить аватар…", () =>
			{
				string text2 = PickAccountPhoto();
				if (text2 != null)
				{
					avatarImage = DecodeAccountImage(text2, 256);
					avatarChanged = true;
					avatarData = text2;
					repaint();
				}
			}));
			wrapPanel3.Children.Add(ActionButton("Убрать аватар", () =>
			{
				avatarChanged = true;
				avatarImage = null;
				avatarData = null;
				repaint();
			}));
			wrapPanel4.Children.Add(ActionButton("Загрузить баннер…", () =>
			{
				string text2 = PickAccountPhoto();
				if (text2 != null)
				{
					bannerImage = DecodeAccountImage(text2, 1000);
					bannerChanged = true;
					bannerData = text2;
					repaint();
				}
			}));
			wrapPanel4.Children.Add(ActionButton("Убрать баннер", () =>
			{
				bannerChanged = true;
				bannerImage = null;
				bannerData = null;
				repaint();
			}));
			System.Windows.Controls.Button button3 = ActionButton("Сохранить профиль", async () =>
			{
				if (accountOperation == null)
				{
					string text2 = handle.Text.Trim().ToLowerInvariant();
					if (name.Text.Trim().Length == 0 || !ProfileHandle.IsMatch(text2) || !ProfileAccent.IsMatch(accent.Text))
					{
						throw new InvalidDataException("Укажи имя, логин из 3–24 латинских букв, цифр или подчёркиваний и цвет #RRGGBB.");
					}
					LocalAccountProfile localAccountProfile = new LocalAccountProfile
					{
						DisplayName = name.Text.Trim(),
						Username = text2,
						Bio = bio.Text,
						Accent = accent.Text,
						Avatar = avatarData,
						Banner = bannerData
					};
					if (accountProfile != null)
					{
						Dictionary<string, object> fields = new Dictionary<string, object>
						{
							{ "username", text2 },
							{ "display_name", localAccountProfile.DisplayName },
							{ "bio", localAccountProfile.Bio },
							{ "accent", localAccountProfile.Accent }
						};
						if (visibility.IsVisible)
						{
							fields["discord_public"] = visibility.IsChecked == true;
						}
						bool textSaved = false;
						await RunAccountOperation(async (CancellationToken token) =>
						{
							int num5 = 3;
							try
							{
								Dictionary<string, object> dictionary = await accountClient.UpdateProfile(fields, token);
								accountProfile = dictionary;
								textSaved = true;
								if (avatarChanged)
								{
									dictionary = await accountClient.UpdatePhoto("avatar", avatarData, token);
									accountProfile = dictionary;
									avatarChanged = false;
								}
								if (bannerChanged)
								{
									dictionary = await accountClient.UpdatePhoto("banner", bannerData, token);
									accountProfile = dictionary;
									bannerChanged = false;
								}
								await UpdateAccountAvatar(accountProfile);
								showDraft.IsChecked = false;
								editorCard.Visibility = Visibility.Collapsed;
								reflowProfile();
								status.Text = "Профиль сохранён.";
								status.Visibility = Visibility.Visible;
							}
							catch (IOException ex2)
							{
								status.Text = (textSaved ? "Текст сохранён. Проверь изображения и повтори сохранение. " : "") + ex2.Message;
								status.Visibility = Visibility.Visible;
							}
						});
					}
					else
					{
						Atomic.Write(path, serializer.Serialize(localAccountProfile));
						saved = localAccountProfile;
						restore();
						status.Text = "Профиль сохранён на этом компьютере.";
						status.Visibility = Visibility.Visible;
					}
				}
			});
			button3.Style = (Style)FindResource("Primary");
			wrapPanel5.Children.Add(button3);
			wrapPanel5.Children.Add(ActionButton("Отменить изменения", () =>
			{
				loadFields();
				status.Visibility = Visibility.Collapsed;
			}));
		}

		private System.Windows.Controls.TextBox ProfileInput(StackPanel parent, string title, int length)
		{
			TextBlock textBlock = TextLine(title, 13.0, true);
			textBlock.Margin = new Thickness(0.0, 12.0, 0.0, 6.0);
			parent.Children.Add(textBlock);
			System.Windows.Controls.TextBox textBox = new System.Windows.Controls.TextBox
			{
				MaxLength = length,
				Padding = new Thickness(10.0, 5.0, 10.0, 5.0)
			};
			AutomationProperties.SetName(textBox, title);
			parent.Children.Add(textBox);
			return textBox;
		}

		private string PickAccountPhoto()
		{
			Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
			{
				Filter = UiLanguage.T("Изображения (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif")
			};
			if (openFileDialog.ShowDialog(this) != true)
			{
				return null;
			}
			using (FileStream fileStream = File.OpenRead(openFileDialog.FileName))
			{
				if (fileStream.Length > 2000000)
				{
					throw new InvalidDataException("Выбери изображение до 2 МБ.");
				}
				using (MemoryStream memoryStream = new MemoryStream())
				{
					fileStream.CopyTo(memoryStream);
					return Convert.ToBase64String(memoryStream.ToArray());
				}
			}
		}

		private static ImageSource ProfileDraftImage(string value, int width)
		{
			if (string.IsNullOrEmpty(value))
			{
				return null;
			}
			try
			{
				return DecodeAccountImage(value, width);
			}
			catch (Exception)
			{
				return null;
			}
		}

		private static BitmapImage DecodeAccountImage(string value, int width)
		{
			byte[] array = Convert.FromBase64String(value);
			if (array.Length > 2000000)
			{
				throw new InvalidDataException("Изображение больше 2 МБ.");
			}
			using (MemoryStream bitmapStream = new MemoryStream(array))
			{
				if (GifImage.IsGif(array))
				{
					GifImage.Validate(array);
				}
				BitmapDecoder bitmapDecoder = BitmapDecoder.Create(bitmapStream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
				BitmapFrame bitmapFrame = bitmapDecoder.Frames[0];
				if ((!(bitmapDecoder is PngBitmapDecoder) && !(bitmapDecoder is JpegBitmapDecoder) && !(bitmapDecoder is GifBitmapDecoder)) || (long)bitmapFrame.PixelWidth * (long)bitmapFrame.PixelHeight > 5000000)
				{
					throw new InvalidDataException("Выбери PNG, JPEG или GIF до 5 мегапикселей.");
				}
				using (MemoryStream streamSource = new MemoryStream(array))
				{
					BitmapImage bitmapImage = new BitmapImage();
					bitmapImage.BeginInit();
					bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
					bitmapImage.DecodePixelWidth = Math.Min(width, bitmapFrame.PixelWidth);
					bitmapImage.StreamSource = streamSource;
					bitmapImage.EndInit();
					bitmapImage.Freeze();
					return bitmapImage;
				}
			}
		}

		private void BuildActivityDashboard()
		{
			activityDashboard = new Border
			{
				CornerRadius = new CornerRadius(16.0),
				VerticalAlignment = VerticalAlignment.Top,
				Background = System.Windows.Media.Brushes.Transparent
			};
			activityLayout.Children.Add(activityDashboard);
			StackPanel stackPanel = new StackPanel();
			activityDashboard.Child = stackPanel;
			dashboardPrimaryCard = new Border
			{
				CornerRadius = new CornerRadius(14.0),
				Padding = new Thickness(16.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
			};
			dashboardSources.Margin = new Thickness(0.0, 0.0, 0.0, 0.0);
			dashboardPrimaryCard.Child = dashboardSources;
			stackPanel.Children.Add(dashboardPrimaryCard);
			BuildLastOwnCard(stackPanel);
			stackPanel.Children.Add(dashboardOtherCards);
			Grid grid = new Grid();
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal
			};
			dashboardSourceIcon = new ContentControl
			{
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			stackPanel2.Children.Add(dashboardSourceIcon);
			dashboardSourceName = TextLine("Музыка", 17.0, false);
			dashboardSourceName.FontWeight = FontWeights.SemiBold;
			dashboardSourceName.VerticalAlignment = VerticalAlignment.Center;
			dashboardSourceName.MaxWidth = 210.0;
			dashboardSourceName.TextWrapping = TextWrapping.NoWrap;
			dashboardSourceName.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel2.Children.Add(dashboardSourceName);
			System.Windows.Controls.Button button = ActionButton("", OpenDashboardNameEditor);
			button.Content = UiIcons.Create("Edit", Brush("Muted"), 17.0);
			double num = (button.MinHeight = 34.0);
			double width = (button.Height = num);
			button.Width = width;
			button.Margin = new Thickness(6.0, 0.0, 0.0, 0.0);
			button.Padding = new Thickness(5.0);
			button.Background = System.Windows.Media.Brushes.Transparent;
			button.BorderThickness = new Thickness(0.0);
			button.ToolTip = "Изменить название активности в Discord";
			AutomationProperties.SetName(button, "Изменить название активности в Discord");
			Controls["dashboardRename"] = button;
			stackPanel2.Children.Add(button);
			grid.Children.Add(stackPanel2);
			dashboardSourceState = TextLine("", 11.0, true);
			dashboardSourceState.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
			dashboardSourceState.VerticalAlignment = VerticalAlignment.Center;
			Grid.SetColumn(dashboardSourceState, 1);
			grid.Children.Add(dashboardSourceState);
			dashboardSources.Children.Add(grid);
			dashboardNameEditor = new StackPanel
			{
				Visibility = Visibility.Collapsed,
				Margin = new Thickness(0.0, 10.0, 0.0, 6.0)
			};
			dashboardNameEditor.Children.Add(TextLine("Название активности в Discord", 12.0, true));
			dashboardNameInput = new System.Windows.Controls.TextBox
			{
				MaxLength = 128,
				Margin = new Thickness(0.0, 5.0, 0.0, 6.0)
			};
			AutomationProperties.SetName(dashboardNameInput, "Название активности в Discord");
			Controls["dashboardNameInput"] = dashboardNameInput;
			dashboardNameEditor.Children.Add(dashboardNameInput);
			dashboardNameHint = TextLine("", 11.0, true);
			dashboardNameEditor.Children.Add(dashboardNameHint);
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
			};
			System.Windows.Controls.Button button2 = ActionButton("Сохранить название", SaveDashboardName, true);
			Controls["dashboardNameSave"] = button2;
			wrapPanel.Children.Add(button2);
			System.Windows.Controls.Button button3 = ActionButton("Отмена", CloseDashboardNameEditor);
			Controls["dashboardNameCancel"] = button3;
			wrapPanel.Children.Add(button3);
			dashboardNameEditor.Children.Add(wrapPanel);
			dashboardNameInput.PreviewKeyDown += (object sender, System.Windows.Input.KeyEventArgs e) =>
			{
				if (e.Key == Key.Return)
				{
					e.Handled = true;
					Guard(SaveDashboardName);
				}
				else if (e.Key == Key.Escape)
				{
					e.Handled = true;
					CloseDashboardNameEditor();
				}
			};
			dashboardSources.Children.Add(dashboardNameEditor);
			dashboardSources.Children.Add(dashboardTrackDetails);
			Grid grid2 = new Grid();
			dashboardArtColumn = new ColumnDefinition();
			grid2.ColumnDefinitions.Add(dashboardArtColumn);
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(20.0)
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition());
			dashboardTrackDetails.Children.Add(grid2);
			dashboardArtwork = new Border
			{
				Background = Brush("Raised"),
				CornerRadius = new CornerRadius(10.0),
				VerticalAlignment = VerticalAlignment.Top
			};
			Grid grid3 = new Grid
			{
				ClipToBounds = true
			};
			dashboardArtwork.Child = grid3;
			grid3.Children.Add(new TextBlock
			{
				Text = "\ue8d6",
				FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),
				FontSize = 38.0,
				Foreground = Brush("Signal"),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			});
			trackCover.Stretch = Stretch.UniformToFill;
			grid3.Children.Add(trackCover);
			grid2.Children.Add(dashboardArtwork);
			StackPanel stackPanel3 = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			Grid.SetColumn(stackPanel3, 2);
			grid2.Children.Add(stackPanel3);
			trackState.FontSize = 13.0;
			trackState.LineHeight = 17.0;
			trackState.Foreground = Brush("Signal");
			trackState.Margin = new Thickness(0.0, 0.0, 0.0, 4.0);
			stackPanel3.Children.Add(trackState);
			trackTitle.FontSize = 21.0;
			trackTitle.FontWeight = FontWeights.SemiBold;
			trackTitle.LineHeight = 26.0;
			trackTitle.MaxHeight = 54.0;
			trackTitle.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel3.Children.Add(trackTitle);
			trackArtist.FontSize = 14.0;
			trackArtist.LineHeight = 18.0;
			trackArtist.Foreground = Brush("Muted");
			trackArtist.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
			trackArtist.MaxHeight = 42.0;
			trackArtist.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel3.Children.Add(trackArtist);
			dashboardLyric = TextLine("", 14.0, false);
			dashboardLyric.TextWrapping = TextWrapping.Wrap;
			dashboardLyric.Visibility = Visibility.Collapsed;
			stackPanel3.Children.Add(dashboardLyric);
			dashboardProgress = new System.Windows.Controls.ProgressBar
			{
				Minimum = 0.0,
				Maximum = 1.0,
				Height = 4.0,
				Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
				Foreground = Brush("Signal"),
				Background = Brush("StudioLine"),
				Style = (Style)FindResource("DashboardProgress")
			};
			stackPanel3.Children.Add(dashboardProgress);
			dashboardTime = TextLine("", 11.0, true);
			dashboardTime.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
			dashboardTime.LineHeight = 14.0;
			stackPanel3.Children.Add(dashboardTime);
			WrapPanel wrapPanel2 = new WrapPanel
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
			};
			var mediaEditAction=DashboardAction("Редактировать медиа", () => new FixMediaWindow(this, Engine).Show());
            mediaEditAction.Style=(Style)FindResource("Primary");mediaEditAction.Padding=new Thickness(16,10,16,10);
            wrapPanel2.Children.Add(mediaEditAction);
            wrapPanel2.Children.Add(DashboardAction("Настроить музыку", () =>
			{
				SelectTab("Музыка");
			}));
			dashboardAutoSource = DashboardAction("Автовыбор источника", () =>
			{
				Engine.PinMusicSource(null);
				RefreshSources();
				UpdateDashboardSources();
			});
			dashboardAutoSource.Visibility = Visibility.Collapsed;
			wrapPanel2.Children.Add(dashboardAutoSource);
			dashboardPinSource = DashboardAction("Закрепить источник", () =>
			{
				if (heldTrack != null)
				{
					PinDashboardSource(heldTrack);
				}
			});
			dashboardPinSource.Visibility = Visibility.Collapsed;
			wrapPanel2.Children.Add(dashboardPinSource);
			dashboardTrackDetails.Children.Add(wrapPanel2);
			TextBlock textBlock = TextLine("", 12.0, true);
			textBlock.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
			dashboardTrackDetails.Children.Add(textBlock);
			dashboardTrackDetails.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			Controls["dashboardMode"] = textBlock;
            dashboardPrimaryCard.Padding=new Thickness(24);dashboardPrimaryCard.CornerRadius=new CornerRadius(20);dashboardPrimaryCard.MinHeight=288;
            dashboardSources.Children.Insert(0,new TextBlock {Text="С Е Й Ч А С   В   N O W C A S T",FontSize=9,Foreground=Brush("Accent"),Margin=new Thickness(0,0,0,15)});
		}

		private System.Windows.Controls.Button DashboardAction(string label, Action action)
		{
			System.Windows.Controls.Button button = ActionButton(label, action);
			button.Style = (Style)FindResource("Quiet");
			button.Padding = new Thickness(10.0, 5.0, 10.0, 5.0);
			button.Margin = new Thickness(0.0, 0.0, 4.0, 3.0);
			return button;
		}

		private void UpdateDashboardSources()
		{
			Track track = heldTrack;
			string text = ((track == null) ? "Музыка" : track.Source.Name);
			Settings settings = Settings.Load();
			string text2 = settings.MusicActivityName(text);
			string value = text + (string.IsNullOrWhiteSpace(text2) ? "" : (" · " + text2.Trim()));
			SetIfChanged(dashboardSourceName, value);
			dashboardSourceName.ToolTip = text + " · название активности в Discord";
			string pinnedMusicSource = Engine.PinnedMusicSource;
			dashboardAutoSource.Visibility = ((pinnedMusicSource == null) ? Visibility.Collapsed : Visibility.Visible);
			dashboardPinSource.Visibility = ((pinnedMusicSource != null || track == null) ? Visibility.Collapsed : Visibility.Visible);
			string text3;
			if (track == null)
			{
				text3 = "Ожидание источника";
			}
			else
			{
				text3 = (track.IsPlaying ? "Воспроизводится" : "На паузе");
			}
			SetIfChanged(dashboardSourceState, (pinnedMusicSource == null) ? text3 : (pinnedMusicSource + " · выбран вручную"));
			if (dashboardSourceIconKey != text)
			{
				dashboardSourceIconKey = text;
				dashboardSourceIcon.Content = SourceLogos.Create(text);
				ApplySourceColor(dashboardPrimaryCard, text);
				dashboardProgress.Foreground = new SolidColorBrush(SourceLogos.Accent(text));
			}
			UpdateOtherSourceCards(text, settings);
			UpdateLastOwnCard(settings);
			TextBlock textBlock = (TextBlock)Controls["dashboardMode"];
			bool showsOwn = settings.ShowsOwn;
			textBlock.Visibility = ((!showsOwn) ? Visibility.Collapsed : Visibility.Visible);
			SetIfChanged(textBlock, showsOwn ? "В Discord выбран свой статус. Музыка в этом блоке показывается отдельно." : "");
		}

		private void OpenDashboardNameEditor()
		{
			OpenSourceNameEditor((heldTrack == null) ? "Музыка" : heldTrack.Source.Name);
		}

		private void OpenSourceNameEditor(string source)
		{
			System.Windows.Controls.Panel panel = dashboardSources;
			SourceActivityCard value;
			if (sourceActivityCards.TryGetValue(source, out value))
			{
				panel = value.Body;
			}
			dashboardNameReturn = ((value == null) ? (Controls["dashboardRename"] as System.Windows.Controls.Button) : value.Rename);
			if (dashboardNameEditor.Parent != panel)
			{
				((System.Windows.Controls.Panel)dashboardNameEditor.Parent).Children.Remove(dashboardNameEditor);
				panel.Children.Insert(1, dashboardNameEditor);
			}
			dashboardNameSource = source;
			Settings settings = Settings.Load();
			string value2;
			dashboardNameInput.Text = (settings.SourceActivityNames.TryGetValue(source, out value2) ? value2 : (settings.ActivityName ?? ""));
			dashboardNameHint.Text = source + ": название только для этого источника. Пустое поле вернёт имя источника.";
			dashboardNameEditor.Visibility = Visibility.Visible;
			RevealPanel(dashboardNameEditor);
			dashboardNameInput.Focus();
			dashboardNameInput.SelectAll();
			dashboardNameEditor.BringIntoView();
		}

		private void CloseDashboardNameEditor()
		{
			dashboardNameEditor.Visibility = Visibility.Collapsed;
			if (dashboardNameEditor.Parent != dashboardSources)
			{
				((System.Windows.Controls.Panel)dashboardNameEditor.Parent).Children.Remove(dashboardNameEditor);
				dashboardSources.Children.Insert(1, dashboardNameEditor);
			}
			if (dashboardNameReturn != null && dashboardNameReturn.IsVisible)
			{
				dashboardNameReturn.Focus();
			}
		}

		private void ApplySourceColor(Border card, string source)
		{
			System.Windows.Media.Color color = SourceLogos.Accent(source);
			var baseColor=((SolidColorBrush)Brush("Surface")).Color;
            if(card==dashboardPrimaryCard)color=((SolidColorBrush)Brush("Accent")).Color;
            card.Background = new LinearGradientBrush(BlendDiscordColor(baseColor,color,.13),baseColor,38);
			card.BorderBrush = new SolidColorBrush(BlendDiscordColor(baseColor,color,.35));
			card.BorderThickness = new Thickness(1);
		}

		private void UpdateOtherSourceCards(string primarySource, Settings settings)
		{
			Track[] array = (from t in Engine.Sessions ?? new List<Track>()
				where t.Source != null && t.Source.Name != primarySource
				group t by t.Source.Name into g
				select (from t in g
					orderby t.IsPlaying descending, t.IsCurrent descending
					select t).First() into t
				orderby t.Source.Name
				select t).ToArray();
			HashSet<string> alive = new HashSet<string>(array.Select((Track t) => t.Source.Name));
			string[] array2 = sourceActivityCards.Keys.Where((string k) => !alive.Contains(k)).ToArray();
			foreach (string key in array2)
			{
				SourceActivityCard sourceActivityCard = sourceActivityCards[key];
				sourceActivityCard.ImageVersion++;
				if (dashboardNameEditor.Parent == sourceActivityCard.Body)
				{
					CloseDashboardNameEditor();
				}
				dashboardOtherCards.Children.Remove(sourceActivityCard.Surface);
				sourceActivityCards.Remove(key);
			}
			for (int num2 = 0; num2 < array.Length; num2++)
			{
				Track track = array[num2];
				SourceActivityCard value;
				if (!sourceActivityCards.TryGetValue(track.Source.Name, out value))
				{
					value = CreateSourceActivityCard(track.Source.Name);
					sourceActivityCards.Add(track.Source.Name, value);
				}
				if (dashboardOtherCards.Children.IndexOf(value.Surface) != num2)
				{
					dashboardOtherCards.Children.Remove(value.Surface);
					dashboardOtherCards.Children.Insert(num2, value.Surface);
				}
				value.Track = track;
				string text = settings.MusicActivityName(track.Source.Name);
				SetIfChanged(value.Name, track.Source.Name + (string.IsNullOrWhiteSpace(text) ? "" : (" · " + text.Trim())));
				value.Name.ToolTip = track.Source.Name + " · название активности в Discord";
				SetIfChanged(value.State, (track.IsPlaying ? "Воспроизводится" : "На паузе") + " · " + track.Source.Name);
				UiLanguage.UserText(value.Title); UiLanguage.UserText(value.Artist);
				SetIfChanged(value.Title, DisplayMediaText(track.Title, "Без названия"));
				SetIfChanged(value.Artist, DisplayMediaText(track.Artist, track.Source.Name));
				UpdateSourceCardTime(value);
				if (value.ImageKey != track.Key)
				{
					LoadSourceCardImage(value, track);
				}
			}
		}

		private SourceActivityCard CreateSourceActivityCard(string source)
		{
			SourceActivityCard card = new SourceActivityCard();
			card.Surface = new Border
			{
				CornerRadius = new CornerRadius(14.0),
				Padding = new Thickness(16.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
			};
			ApplySourceColor(card.Surface, source);
			StackPanel stackPanel = new StackPanel();
			card.Body = stackPanel;
			card.Surface.Child = stackPanel;
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
			};
			FrameworkElement frameworkElement = SourceLogos.Create(source);
			frameworkElement.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
			stackPanel2.Children.Add(frameworkElement);
			card.Name = TextLine(source, 17.0, false);
			card.Name.FontWeight = FontWeights.SemiBold;
			card.Name.MaxWidth = 210.0;
			card.Name.TextWrapping = TextWrapping.NoWrap;
			card.Name.TextTrimming = TextTrimming.CharacterEllipsis;
			card.Name.VerticalAlignment = VerticalAlignment.Center;
			stackPanel2.Children.Add(card.Name);
			System.Windows.Controls.Button button = ActionButton("", () =>
			{
				OpenSourceNameEditor(source);
			});
			button.Content = UiIcons.Create("Edit", Brush("Muted"), 17.0);
			card.Rename = button;
			double num = (button.MinHeight = 34.0);
			double width = (button.Height = num);
			button.Width = width;
			button.Padding = new Thickness(5.0);
			button.Margin = new Thickness(6.0, 0.0, 0.0, 0.0);
			button.Background = System.Windows.Media.Brushes.Transparent;
			button.BorderThickness = new Thickness(0.0);
			button.ToolTip = "Изменить название только для этого источника";
			AutomationProperties.SetName(button, "Изменить название активности в Discord: " + source);
			stackPanel2.Children.Add(button);
			stackPanel.Children.Add(stackPanel2);
			Grid grid = new Grid();
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(88.0)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			Grid grid2 = new Grid
			{
				Width = 72.0,
				Height = 72.0,
				VerticalAlignment = VerticalAlignment.Top,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left
			};
			grid2.Children.Add(new Border
			{
				Background = Brush("Raised"),
				CornerRadius = new CornerRadius(8.0),
				Child = SourceLogos.Create(source)
			});
			card.Cover = new System.Windows.Controls.Image
			{
				Stretch = Stretch.UniformToFill,
				Clip = new RectangleGeometry(new Rect(0.0, 0.0, 72.0, 72.0), 8.0, 8.0)
			};
			grid2.Children.Add(card.Cover);
			grid.Children.Add(grid2);
			StackPanel stackPanel3 = new StackPanel();
			Grid.SetColumn(stackPanel3, 1);
			grid.Children.Add(stackPanel3);
			card.State = TextLine("", 12.0, true);
			stackPanel3.Children.Add(card.State);
			card.Title = TextLine("", 19.0, false);
			card.Title.FontWeight = FontWeights.SemiBold;
			card.Title.MaxHeight = 56.0;
			card.Title.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel3.Children.Add(card.Title);
			card.Artist = TextLine("", 13.0, true);
			card.Artist.MaxHeight = 38.0;
			card.Artist.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel3.Children.Add(card.Artist);
			card.Progress = new System.Windows.Controls.ProgressBar
			{
				Minimum = 0.0,
				Maximum = 1.0,
				Height = 4.0,
				Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
				Foreground = new SolidColorBrush(SourceLogos.Accent(source)),
				Background = Brush("Line"),
				Style = (Style)FindResource("DashboardProgress")
			};
			stackPanel3.Children.Add(card.Progress);
			card.Time = TextLine("", 11.0, true);
			stackPanel3.Children.Add(card.Time);
			stackPanel.Children.Add(grid);
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
			};
			wrapPanel.Children.Add(DashboardAction("Показывать в Discord", () =>
			{
				if (card.Track != null)
				{
					PinDashboardSource(card.Track);
				}
			}));
			stackPanel.Children.Add(wrapPanel);
			return card;
		}

		private void PinDashboardSource(Track track)
		{
			if (Settings.Load().Hides(track.App, track.Source.Name))
			{
				Notify("Этот источник отключён в настройках музыки.", true);
				return;
			}
			Engine.PinMusicSource(track.Source.Name);
			RefreshSources();
			Notify("Выбран источник: " + track.Source.Name + ".");
			UpdateDashboardSources();
		}

		private void UpdateSourceCardTime(SourceActivityCard card)
		{
			Track track = card.Track;
			bool flag = track != null && track.Duration > 0.0;
			System.Windows.Controls.ProgressBar progressBar = card.Progress;
			Visibility visibility = (card.Time.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible));
			progressBar.Visibility = visibility;
			if (flag)
			{
				double num = Position(track);
				card.Progress.Value = Math.Max(0.0, Math.Min(1.0, num / track.Duration));
				SetIfChanged(card.Time, FormatTime(num) + " / " + FormatTime(track.Duration));
			}
		}

		private async void LoadSourceCardImage(SourceActivityCard card, Track track)
		{
			card.ImageKey = track.Key;
			int version = ++card.ImageVersion;
			card.Cover.Source = null;
			if (track.Thumbnail == null)
			{
				return;
			}
			try
			{
				byte[] bytes = await Task.Run(() => Media.ReadThumbnail(track));
				if (!quitting && version == card.ImageVersion)
				{
					card.Cover.Source = Decode(bytes);
					FadeArtwork(card.Cover);
				}
			}
			catch (Exception)
			{
			}
		}

		private void SaveDashboardName()
		{
			string text = dashboardNameInput.Text.Trim();
			Settings settings = Settings.Load();
			settings.SourceActivityNames[dashboardNameSource ?? "Музыка"] = text;
			settings.Save();
			drafts.Music.SourceActivityNames = new Dictionary<string, string>(settings.SourceActivityNames, StringComparer.OrdinalIgnoreCase);
			bool flag = loading;
			loading = true;
			try
			{
			}
			finally
			{
				loading = flag;
			}
			PersistDrafts();
			dashboardPublished = settings;
			CloseDashboardNameEditor();
			Engine.Reload();
			RefreshLive();
			Notify((text.Length == 0) ? "Восстановлено название источника в Discord." : ("Название для " + dashboardNameSource + " сохранено."));
		}

		private void UpdateActivityMode()
		{
			editorSurface.Visibility = ((!activityEditing) ? Visibility.Collapsed : Visibility.Visible);
			activityDashboard.Visibility = (activityEditing ? Visibility.Collapsed : Visibility.Visible);
			bool flag = section == "Активность";
			if (communityFooter != null)
			{
				communityFooter.Visibility = ((!flag || activityEditing) ? Visibility.Collapsed : Visibility.Visible);
			}
			FrameworkElement frameworkElement = Controls["tabs"];
			Visibility visibility = (footer.Visibility = ((!flag || !activityEditing) ? Visibility.Collapsed : Visibility.Visible));
			frameworkElement.Visibility = visibility;
			if (flag)
			{
				subtitle.Text = (activityEditing ? "Изменения видны в предпросмотре" : "Текущий трек и активность в Discord");
			}
			Reflow();
		}

		private void BackToActivity()
		{
			activityEditing = false;
			dashboardPublished = Settings.Load();
			UpdateActivityMode();
			((ScrollViewer)Controls["scroll"]).ScrollToTop();
			RefreshPreview();
			RevealPanel(Pages["Активность"]);
		}

		private void ResizeDashboard(bool narrow)
		{
			if (dashboardArtwork != null)
			{
				double num = (narrow ? 88 : 120);
				dashboardArtColumn.Width = new GridLength(num);
				dashboardArtwork.Height = num;
				System.Windows.Controls.Image image = trackCover;
				double width = (trackCover.Height = num);
				image.Width = width;
				trackCover.Clip = new RectangleGeometry(new Rect(0.0, 0.0, num, num), 10.0, 10.0);
				trackTitle.FontSize = (narrow ? 21 : 26);
				trackTitle.LineHeight = (narrow ? 26 : 32);
                trackTitle.MaxHeight=68;
			}
		}

		private void UpdateDashboardTrack(Track track)
		{
			if (dashboardProgress != null)
			{
				Engine.PreviewSnapshot previewSnapshot = Engine.Preview;
				string text = ((previewSnapshot != null && previewSnapshot.Track != null && track != null && track.IsPlaying && previewSnapshot.Track.Key == track.Key) ? previewSnapshot.Lyric : null);
				SetIfChanged(dashboardLyric, text ?? "");
				dashboardLyric.Visibility = (string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible);
				bool flag = track != null && track.Duration > 0.0;
				System.Windows.Controls.ProgressBar progressBar = dashboardProgress;
				Visibility visibility = (dashboardTime.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible));
				progressBar.Visibility = visibility;
				if (flag)
				{
					double num = Math.Max(0.0, Math.Min(track.Duration, Engine.MusicPosition(track)));
					dashboardProgress.Value = num / track.Duration;
					SetIfChanged(dashboardTime, FormatTime(num) + " / " + FormatTime(track.Duration));
				}
			}
		}

		private void BuildMusic()
		{
			MusicHeading("Как выглядит активность", true);
			MusicChoice("musicType", "Тип активности", new string[4] { "Автоматически", "Слушает", "Смотрит", "Играет" }, new string[4] { "auto", "listening", "watching", "playing" }, drafts.Music.MusicType, (string v) =>
			{
				drafts.Music.MusicType = v;
			});
			StackPanel stackPanel = new StackPanel();
			System.Windows.Controls.TextBox textBox = Field(stackPanel, "musicName", "Название активности", drafts.Music.ActivityName, (string v) =>
			{
				drafts.Music.ActivityName = v;
			});
			stackPanel.Children.Remove(textBox);
			MusicRow("Название активности", textBox);
			MusicSwitch("musicInvisible", "Сделать название невидимым", null, drafts.Music.InvisibleActivityName, (bool v) =>
			{
				drafts.Music.InvisibleActivityName = v;
			});
			MusicChoice("list", "В списке участников", new string[4] { "Источник", "Исполнитель", "Название трека", "Название активности" }, new string[4] { "source", "artist", "title", "app" }, drafts.Music.InList, (string v) =>
			{
				drafts.Music.InList = v;
			});
			MusicHeading("Поведение");
			MusicSwitch("preferPlayingMedia", "Приоритет видео и музыки", "Воспроизводимое медиа важнее автоматических статусов приложений, включая Claude Code.", drafts.Music.PreferPlayingMedia, value =>
			{
				drafts.Music.PreferPlayingMedia = value;
			});
			MusicSwitch("paused", "Показывать на паузе", "Оставлять активность, когда музыка остановлена", drafts.Music.ShowPaused, (bool v) =>
			{
				drafts.Music.ShowPaused = v;
			});
			MusicSwitch("lyrics", "Строка песни в Discord", "Если для трека есть синхронизированный текст", drafts.Music.Lyrics, (bool v) =>
			{
				drafts.Music.Lyrics = v;
			});
			MusicHeading("Обложка");
			MusicChoice("coverSource", "Изображение", new string[4] { "Из плеера", "Поиск обложки альбома", "Своя картинка", "Без обложки" }, new string[4] { "player", "itunes", "picture", "none" }, drafts.Music.CoverSource, (string v) =>
			{
				drafts.Music.CoverSource = v;
			});
			System.Windows.Controls.Button button = ActionButton("Выбрать свою картинку…", () =>
			{
				PickPicture(false);
			});
			button.Style = (Style)FindResource("Quiet");
			button.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			button.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
			musicPage.Children.Add(button);
			MusicHeading("Источники");
			musicPage.Children.Add(sourceRows);
			RefreshSources();
			System.Windows.Controls.Button button2 = ActionButton("Обновить источники", RefreshSources);
			button2.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			button2.Margin = new Thickness(0.0, 8.0, 0.0, 4.0);
			musicPage.Children.Add(button2);
			Controls["refreshSources"] = button2;
			StackPanel stackPanel2 = (StackPanel)More(musicPage, "Дополнительно").Content;
			Check(stackPanel2, "album", "Скрыть название альбома", drafts.Music.HideAlbum, (bool v) =>
			{
				drafts.Music.HideAlbum = v;
			});
			Check(stackPanel2, "coverSearch", "Искать обложку, если плеер её не передал", drafts.Music.CoverSearch, (bool v) =>
			{
				drafts.Music.CoverSearch = v;
			});
			stackPanel2.Children.Add(TextLine("Источники определяются через медиасессии Windows. Отключённый источник не публикуется в Discord.", 12.0, true));
		}

		private void BuildOwn()
		{
			SectionHeading(ownPage, "Редактор статуса");
			Field(ownPage, "presetName", "Название статуса", drafts.PresetName, (string v) =>
			{
				drafts.PresetName = v;
			}, 64);
			Choice(ownPage, "ownType", "Тип активности", new string[3] { "Слушает", "Смотрит", "Играет" }, new string[3] { "listening", "watching", "playing" }, drafts.Own.OwnType, (string v) =>
			{
				drafts.Own.OwnType = v;
			});
			Field(ownPage, "ownName", "Название приложения", drafts.Own.ActivityName, (string v) =>
			{
				drafts.Own.ActivityName = v;
			});
			Check(ownPage, "ownInvisible", "Невидимое имя", drafts.Own.InvisibleActivityName, (bool v) =>
			{
				drafts.Own.InvisibleActivityName = v;
			});
			Field(ownPage, "ownTitle", "Основной текст", drafts.Own.OwnTitle, (string v) =>
			{
				drafts.Own.OwnTitle = v;
			});
			Field(ownPage, "ownLine", "Дополнительный текст", drafts.Own.OwnLine2, (string v) =>
			{
				drafts.Own.OwnLine2 = v;
			});
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(0.0, 22.0, 0.0, 0.0)
			};
			ownPage.Children.Add(stackPanel);
			Controls["ownTimingSection"] = stackPanel;
			SectionHeading(stackPanel, "Таймер");
			Choice(stackPanel, "timing", "Режим таймера", new string[3] { "Прошедшее время", "Из текущей музыки", "Задать позицию и длительность" }, new string[3] { "elapsed", "music", "manual" }, drafts.Own.OwnTiming, (string v) =>
			{
				drafts.Own.OwnTiming = v;
				UpdateTimingFields();
			});
			StackPanel stackPanel2 = new StackPanel();
			stackPanel.Children.Add(stackPanel2);
			Controls["elapsedFields"] = stackPanel2;
			Field(stackPanel2, "minutes", "Начать с отметки, минут (0–6000)", drafts.Own.OwnMinutes.ToString(), (string v) =>
			{
				int result;
				if (int.TryParse(v, out result))
				{
					drafts.Own.OwnMinutes = result;
				}
			}, 5);
			StackPanel stackPanel3 = new StackPanel();
			stackPanel.Children.Add(stackPanel3);
			Controls["manualFields"] = stackPanel3;
			Field(stackPanel3, "position", "Позиция, секунды", drafts.Own.OwnPosition.ToString(), (string v) =>
			{
				int result;
				if (int.TryParse(v, out result))
				{
					drafts.Own.OwnPosition = result;
				}
			}, 6);
			Field(stackPanel3, "duration", "Длительность, секунды", drafts.Own.OwnDuration.ToString(), (string v) =>
			{
				int result;
				if (int.TryParse(v, out result))
				{
					drafts.Own.OwnDuration = result;
				}
			}, 6);
			TextBlock textBlock = TextLine("Позиция и длительность берутся из текущего трека.", 13.0, true);
			textBlock.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
			stackPanel.Children.Add(textBlock);
			Controls["musicTimingHint"] = textBlock;
			UpdateTimingFields();
			StackPanel stackPanel4 = new StackPanel
			{
				Margin = new Thickness(0.0, 20.0, 0.0, 12.0)
			};
			ownPage.Children.Add(stackPanel4);
			Controls["ownImageSection"] = stackPanel4;
			SectionHeading(stackPanel4, "Изображение", "PNG, JPEG и GIF. Анимированные изображения доступны бесплатно.");
			WrapPanel wrapPanel = new WrapPanel();
			wrapPanel.Children.Add(ActionButton("Выбрать файл…", () =>
			{
				PickPicture(true);
			}));
			wrapPanel.Children.Add(ActionButton("Убрать", () =>
			{
				drafts.Picture = null;
				Changed();
			}));
			stackPanel4.Children.Add(wrapPanel);
			StackPanel stackPanel5 = new StackPanel
			{
				Margin = new Thickness(0.0, 22.0, 0.0, 0.0)
			};
			ownPage.Children.Add(stackPanel5);
			SectionHeading(stackPanel5, "Кнопки своего статуса");
			StackPanel stackPanel6 = new StackPanel();
			stackPanel5.Children.Add(stackPanel6);
			stackPanel6.Children.Add(TextLine("«Получить Nowcast» открывает сайт, обложка — сообщество в Discord. Для второй кнопки заполни оба поля.", 13.0, true));
			StackPanel stackPanel7 = new StackPanel();
			stackPanel6.Children.Add(stackPanel7);
			stackPanel7.Visibility = ((!drafts.Own.LocalPro) ? Visibility.Collapsed : Visibility.Visible);
			Field(stackPanel7, "imageUrl", "Ссылка изображения (пустая — без ссылки в Pro)", drafts.Own.OwnImageUrl, (string v) =>
			{
				drafts.Own.OwnImageUrl = v;
			}, 256);
			Field(stackPanel7, "b1label", "Кнопка 1 — название", drafts.Own.Button1Label, (string v) =>
			{
				drafts.Own.Button1Label = v;
			}, 32);
			Field(stackPanel7, "b1url", "Кнопка 1 — URL", drafts.Own.Button1Url, (string v) =>
			{
				drafts.Own.Button1Url = v;
			}, 512);
			Field(stackPanel6, "b2label", "Кнопка 2 — название", drafts.Own.Button2Label, (string v) =>
			{
				drafts.Own.Button2Label = v;
			}, 32);
			Field(stackPanel6, "b2url", "Кнопка 2 — URL", drafts.Own.Button2Url, (string v) =>
			{
				drafts.Own.Button2Url = v;
			}, 512);
			Controls["proLinksSection"] = stackPanel6;
		}

		private void ResizeDiscordPreview(bool spacious)
		{
			if (discordArtwork != null)
			{
				double num = (spacious ? 76 : 64);
				Grid grid = discordArtwork;
				Grid grid2 = discordArtwork;
				System.Windows.Controls.Image image = cover;
				double num2 = (cover.Height = num);
				double num4 = (image.Width = num2);
				double width = (grid2.Height = num4);
				grid.Width = width;
				discordArtworkColumn.Width = new GridLength(num + 12.0);
				cover.Clip = new RectangleGeometry(new Rect(0.0, 0.0, num, num), 8.0, 8.0);
			}
		}

		private void BuildPreview()
		{
			previewColumn.VerticalAlignment = VerticalAlignment.Top;
			Grid.SetColumn(previewColumn, 2);
			activityLayout.Children.Add(previewColumn);
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			previewColumn.Children.Add(grid);
			TextBlock textBlock = TextLine("Профиль Discord · Бета", 16.0, false);
			textBlock.FontWeight = FontWeights.SemiBold;
			grid.Children.Add(textBlock);
			previewState = TextLine("", 11.0, true);
			previewState.VerticalAlignment = VerticalAlignment.Center;
			Grid.SetColumn(previewState, 1);
			grid.Children.Add(previewState);
			previewColumn.Children.Add(preview);
			StackPanel stackPanel = BuildDiscordIdentity();
			previewHeader.FontSize = 12.0;
			previewHeader.FontWeight = FontWeights.SemiBold;
			previewHeader.Foreground = Brush("Muted");
			previewHeader.Margin = new Thickness(0.0, 0.0, 0.0, 8.0);
			stackPanel.Children.Add(previewHeader);
			Grid grid2 = new Grid();
			discordArtworkColumn = new ColumnDefinition();
			grid2.ColumnDefinitions.Add(discordArtworkColumn);
			grid2.ColumnDefinitions.Add(new ColumnDefinition());
			stackPanel.Children.Add(grid2);
			Grid grid3 = (discordArtwork = new Grid
			{
				VerticalAlignment = VerticalAlignment.Top,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left
			});
			ResizeDiscordPreview(false);
			grid3.Children.Add(new Border
			{
				Background = Brush("Raised"),
				CornerRadius = new CornerRadius(8.0),
				Child = new TextBlock
				{
					Text = "\ue8d6",
					FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),
					FontSize = 22.0,
					Foreground = Brush("Muted"),
					HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				}
			});
			grid3.Children.Add(cover);
			grid2.Children.Add(grid3);
			StackPanel stackPanel2 = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			Grid.SetColumn(stackPanel2, 1);
			grid2.Children.Add(stackPanel2);
			previewTitle.FontSize = 16.0;
			previewTitle.LineHeight = 21.0;
			previewTitle.TextAlignment = TextAlignment.Left;
			previewTitle.FontWeight = FontWeights.SemiBold;
			previewTitle.TextWrapping = TextWrapping.Wrap;
			previewTitle.MaxHeight = 40.0;
			previewTitle.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel2.Children.Add(previewTitle);
			previewArtist.FontSize = 12.0;
			previewArtist.LineHeight = 18.0;
			previewArtist.Foreground = Brush("Muted");
			previewArtist.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
			previewArtist.TextTrimming = TextTrimming.CharacterEllipsis;
			previewArtist.MaxHeight = 36.0;
			stackPanel2.Children.Add(previewArtist);
			previewExtra.FontSize = 11.0;
			previewExtra.LineHeight = 16.0;
			previewExtra.Foreground = Brush("Muted");
			previewExtra.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
			stackPanel2.Children.Add(previewExtra);
			previewTimeline.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			previewTimeline.ColumnDefinitions.Add(new ColumnDefinition());
			previewTimeline.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			previewTimeline.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			stackPanel2.Children.Add(previewTimeline);
			TextBlock[] array = new TextBlock[2] { previewElapsedTime, previewTotalTime };
			foreach (TextBlock obj in array)
			{
				obj.FontSize = 11.0;
				obj.FontFamily = new System.Windows.Media.FontFamily("Consolas");
				obj.Foreground = Brush("Muted");
				obj.VerticalAlignment = VerticalAlignment.Center;
				obj.TextWrapping = TextWrapping.NoWrap;
			}
			previewTimeline.Children.Add(previewElapsedTime);
			Grid.SetColumn(previewTotalTime, 2);
			previewTimeline.Children.Add(previewTotalTime);
			progress.Foreground = Brush("Accent");
			progress.Background = Brush("Line");
			progress.Margin = new Thickness(8.0, 0.0, 8.0, 0.0);
			progress.VerticalAlignment = VerticalAlignment.Center;
			Grid.SetColumn(progress, 1);
			previewTimeline.Children.Add(progress);
			previewTime.FontSize = 11.0;
			previewTime.Foreground = Brush("Muted");
			previewTime.Margin = new Thickness(0.0, 5.0, 0.0, 0.0);
			stackPanel2.Children.Add(previewTime);
			previewButtons.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
			stackPanel.Children.Add(previewButtons);
			previewCaption.FontSize = 12.0;
			previewCaption.Foreground = Brush("Muted");
			previewCaption.Margin = new Thickness(0.0, 9.0, 0.0, 0.0);
			stackPanel.Children.Add(previewCaption);
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 7.0, 0.0, 0.0)
			};
			System.Windows.Controls.Button button = ActionButton("Настроить оформление", () =>
			{
				SelectSection("Оформление");
			});
			button.ToolTip = "Подготовить аватар и баннер для Discord";
			button.Margin = new Thickness(0.0, 4.0, 6.0, 0.0);
			pause.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
			wrapPanel.Children.Add(button);
			wrapPanel.Children.Add(pause);
			previewColumn.Children.Add(wrapPanel);
		}

		private void BuildApps()
		{
			StackPanel stackPanel = Page("Приложения");
			BuildCatalog(stackPanel);
			StackPanel stackPanel2 = (StackPanel)More(stackPanel, "Свои правила и приоритеты").Content;
			stackPanel2.Children.Add(TextLine("Приоритет: ручной статус → свои правила → каталог → расписание Pro → музыка. В каталоге предпочтение у активного окна.", 13.0, true));
			StackPanel stackPanel3 = new StackPanel
			{
				MaxWidth = 620.0,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
				Margin = new Thickness(0.0, 8.0, 0.0, 16.0)
			};
			Field(stackPanel3, "process", "Имя процесса без .exe (например FL64 или Code)", "", (string v) =>
			{
			}, 80);
			Field(stackPanel3, "appName", "Название в активности", "", (string v) =>
			{
			}, 64);
			stackPanel3.Children.Add(ActionButton("Добавить правило", () =>
			{
				string text = ((System.Windows.Controls.TextBox)Controls["process"]).Text.Trim();
				string text2 = ((System.Windows.Controls.TextBox)Controls["appName"]).Text.Trim();
				if (!Regex.IsMatch(text, "^[\\w .-]{1,80}$") || text2.Length < 2)
				{
					throw new InvalidDataException("Укажи имя процесса без пути и название от 2 символов.");
				}
				Library.Data.Applications.Add(new AppRule
				{
					Process = System.IO.Path.GetFileNameWithoutExtension(text),
					Name = text2
				});
				Library.Write();
				RefreshApps();
			}));
			((System.Windows.Controls.Button)stackPanel3.Children[stackPanel3.Children.Count - 1]).Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
			stackPanel2.Children.Add(stackPanel3);
			stackPanel2.Children.Add(appRows);
			RefreshApps();
		}

		private void RefreshApps()
		{
			appRows.Children.Clear();
			AppRule[] array = Library.Data.Applications.ToArray();
			foreach (AppRule appRule in array)
			{
				AppRule r = appRule;
				WrapPanel wrapPanel = new WrapPanel
				{
					Margin = new Thickness(0.0, 8.0, 0.0, 8.0)
				};
				System.Windows.Controls.CheckBox checkBox = new System.Windows.Controls.CheckBox
				{
					Content = r.Name + "  /  " + r.Process,
					IsChecked = r.Enabled,
					MinWidth = 220.0
				};
				wrapPanel.Children.Add(checkBox);
				checkBox.Checked += delegate
				{
					r.Enabled = true;
					Guard(Library.Write);
				};
				checkBox.Unchecked += delegate
				{
					r.Enabled = false;
					Guard(Library.Write);
				};
				wrapPanel.Children.Add(ActionButton("Выше", () =>
				{
					int num = Library.Data.Applications.IndexOf(r);
					if (num > 0)
					{
						Library.Data.Applications.RemoveAt(num);
						Library.Data.Applications.Insert(num - 1, r);
						Library.Write();
						RefreshApps();
					}
				}));
				wrapPanel.Children.Add(ActionButton("Удалить…", () =>
				{
					if (new DeletePresetDialog(this, "Удалить правило?", "Правило «" + r.Name + "» будет удалено. Программа останется в каталоге.", "Удалить правило").ShowDialog() == true)
					{
						Library.Data.Applications.Remove(r);
						Library.Write();
						RefreshApps();
					}
				}));
				appRows.Children.Add(wrapPanel);
			}
		}

		private static bool GuidId(Dictionary<string, object> row, string key)
		{
			Guid result;
			return Guid.TryParseExact(NowcastAccountClient.Value(row, key), "D", out result);
		}

		private static bool HasMore(Dictionary<string, object> data)
		{
			object value;
			if (data == null || !data.TryGetValue("pagination", out value))
			{
				return false;
			}
			Dictionary<string, object> dictionary = value as Dictionary<string, object>;
			object value2;
			if (dictionary != null && dictionary.TryGetValue("has_more", out value2))
			{
				return object.Equals(value2, true);
			}
			return false;
		}

		private void BuildAuthorPage()
		{
			StackPanel stackPanel = Page("Автор");
			System.Windows.Controls.Button button = ActionButton("← Назад", () =>
			{
				authorVersion++;
				SelectSection(authorOrigin ?? "Каталог");
				((ScrollViewer)Controls["scroll"]).ScrollToVerticalOffset(authorReturnScroll);
			});
			button.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			stackPanel.Children.Add(button);
			UIElementCollection children = stackPanel.Children;
			StackPanel stackPanel2 = new StackPanel
			{
				Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
			};
			StackPanel element = stackPanel2;
			authorBody = stackPanel2;
			children.Add(element);
		}

		private void OpenAuthor(string id)
		{
			authorOrigin = section;
			authorReturnScroll = ((ScrollViewer)Controls["scroll"]).VerticalOffset;
			authorId = id;
			SelectSection("Автор");
			LoadAuthor(1);
		}

		private async void LoadAuthor(int page)
		{
			int version = ++authorVersion;
			authorBody.Children.Clear();
			authorBody.Children.Add(TextLine("Загрузка профиля…", 14.0, true));
			try
			{
				Dictionary<string, object> dictionary = await accountClient.Author(authorId, page, CancellationToken.None);
				if (version != authorVersion || section != "Автор")
				{
					return;
				}
				Dictionary<string, object> dictionary2 = dictionary["author"] as Dictionary<string, object>;
				if (!GuidId(dictionary2, "id"))
				{
					throw new IOException();
				}
				authorPage = page;
				authorBody.Children.Clear();
				Grid layout = new Grid();
				layout.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = GridLength.Auto
				});
				layout.ColumnDefinitions.Add(new ColumnDefinition());
				layout.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
				layout.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
				authorBody.Children.Add(layout);
				StackPanel stackPanel = new StackPanel();
				Border frame = new Border
				{
					Child = stackPanel,
					Width = 302.0,
					VerticalAlignment = VerticalAlignment.Top,
					HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
					CornerRadius = new CornerRadius(14.0)
				};
				frame.SizeChanged += delegate
				{
					frame.Clip = new RectangleGeometry(new Rect(0.0, 0.0, frame.ActualWidth, frame.ActualHeight), 14.0, 14.0);
				};
				layout.Children.Add(frame);
				System.Windows.Media.Color color = ProfileColor(NowcastAccountClient.Value(dictionary2, "accent"), "#353744");
				Border banner = new Border
				{
					Height = 106.0,
					Background = new LinearGradientBrush(color, System.Windows.Media.Color.FromRgb(32, 35, 48), 32.0)
				};
				stackPanel.Children.Add(banner);
				StackPanel stackPanel2 = new StackPanel
				{
					Margin = new Thickness(16.0, -32.0, 16.0, 19.0)
				};
				stackPanel.Children.Add(stackPanel2);
				string text = NowcastAccountClient.Value(dictionary2, "username");
				string text2 = DisplayMediaText(NowcastAccountClient.Value(dictionary2, "display_name"), text);
				TextBlock textBlock = TextLine(string.IsNullOrEmpty(text2) ? "?" : StringInfo.GetNextTextElement(text2).ToUpperInvariant(), 26.0, false);
				textBlock.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
				textBlock.VerticalAlignment = VerticalAlignment.Center;
				Border avatar = new Border
				{
					Width = 76.0,
					Height = 76.0,
					CornerRadius = new CornerRadius(38.0),
					Background = Brush("Raised"),
					BorderThickness = new Thickness(5.0),
					HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
					Child = textBlock
				};
				stackPanel2.Children.Add(avatar);
				TextBlock textBlock2 = TextLine(text2, 24.0, false);
				textBlock2.FontWeight = FontWeights.Bold;
				textBlock2.Margin = new Thickness(0.0, 7.0, 0.0, 2.0);
				TextBlock textBlock3 = TextLine("@" + text, 13.0, false);
				TextBlock textBlock4 = TextLine(NowcastAccountClient.Value(dictionary2, "bio"), 14.0, false);
				Border border = frame;
				System.Windows.Media.Brush background = (avatar.BorderBrush = PaintProfile(color, textBlock2, textBlock3, textBlock4));
				border.Background = background;
				stackPanel2.Children.Add(textBlock2);
				stackPanel2.Children.Add(textBlock3);
				if (!string.IsNullOrWhiteSpace(textBlock4.Text))
				{
					textBlock4.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
					stackPanel2.Children.Add(textBlock4);
				}
				object value;
				Dictionary<string, object> data = (dictionary2.TryGetValue("discord", out value) ? (value as Dictionary<string, object>) : null);
				string discordId = NowcastAccountClient.Value(data, "id");
				if (Regex.IsMatch(discordId, "\\A[0-9]{16,21}\\z"))
				{
					System.Windows.Controls.Button button = ActionButton("Открыть Discord ↗", () =>
					{
						Open("https://discord.com/users/" + discordId);
					});
					button.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
					button.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
					stackPanel2.Children.Add(button);
				}
				StackPanel works = new StackPanel();
				layout.Children.Add(works);
				Action reflow = () =>
				{
					bool flag = layout.ActualWidth >= 660.0;
					Grid.SetRow(works, (!flag) ? 1 : 0);
					Grid.SetColumn(works, flag ? 1 : 0);
					Grid.SetColumnSpan(works, flag ? 1 : 2);
					works.Margin = (flag ? new Thickness(24.0, 0.0, 0.0, 0.0) : new Thickness(0.0, 20.0, 0.0, 0.0));
				};
				layout.SizeChanged += delegate
				{
					reflow();
				};
				reflow();
				TextBlock textBlock5 = TextLine("Опубликованные работы", 20.0, false);
				textBlock5.FontWeight = FontWeights.SemiBold;
				textBlock5.Margin = new Thickness(0.0, 0.0, 0.0, 12.0);
				works.Children.Add(textBlock5);
				WrapPanel wrapPanel = new WrapPanel();
				Grid.SetIsSharedSizeScope(wrapPanel, true);
				works.Children.Add(wrapPanel);
				foreach (Dictionary<string, object> item in MarketRows(dictionary, "listings"))
				{
					StackPanel stackPanel3 = new StackPanel
					{
						Width = 296.0,
						Margin = new Thickness(0.0, 0.0, 12.0, 14.0)
					};
					stackPanel3.Children.Add(BuildCatalogCard(item));
					wrapPanel.Children.Add(stackPanel3);
					if (MarketKind(item) == "profile" || !item.ContainsKey("preset") || item["preset"] == null)
					{
						continue;
					}
					TextBlock feedback = TextLine("", 13.0, true);
					System.Windows.Controls.Button add = ActionButton("Добавить в мои статусы", () =>
					{
					});
					add.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
					add.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
					add.Click += async delegate
					{
						if (!add.IsEnabled)
						{
							return;
						}
						add.IsEnabled = false;
						try
						{
							TextBlock textBlock6 = feedback;
							textBlock6.Text = ((await SaveMarketStatus(item)) ? "Добавлено в «Мои статусы»." : "Уже в «Моих статусах».");
						}
						catch (Exception ex2)
						{
							feedback.Text = ex2.Message;
						}
						finally
						{
							add.IsEnabled = true;
						}
					};
					stackPanel3.Children.Add(add);
					stackPanel3.Children.Add(feedback);
				}
				if (wrapPanel.Children.Count == 0)
				{
					works.Children.Add(TextLine("Пока нет опубликованных работ.", 14.0, true));
				}
				WrapPanel wrapPanel2 = new WrapPanel();
				if (page > 1)
				{
					wrapPanel2.Children.Add(DashboardAction("← Предыдущие", () =>
					{
						LoadAuthor(authorPage - 1);
					}));
				}
				if (HasMore(dictionary))
				{
					wrapPanel2.Children.Add(DashboardAction("Следующие →", () =>
					{
						LoadAuthor(authorPage + 1);
					}));
				}
				works.Children.Add(wrapPanel2);
				Task<BitmapImage> av = LoadAccountArtwork(dictionary2, "avatar", 128);
				Task<List<DiscordBannerMotion.Frame>> bg = LoadAuthorBanner(dictionary2);
				await Task.WhenAll(av, bg);
				if (version == authorVersion)
				{
					if (av.Result != null)
					{
						avatar.Child = null;
						avatar.Background = new ImageBrush(av.Result)
						{
							Stretch = Stretch.UniformToFill
						};
					}
					if (bg.Result != null)
					{
						new CatalogBannerPlayer(banner).Set(bg.Result);
					}
				}
			}
			catch (Exception)
			{
				if (version == authorVersion && !(section != "Автор"))
				{
					authorBody.Children.Clear();
					authorBody.Children.Add(TextLine("Публичный профиль недоступен. Проверь подключение или вернись в каталог.", 14.0, true));
					authorBody.Children.Add(DashboardAction("Повторить", () =>
					{
						LoadAuthor(page);
					}));
				}
			}
		}

		private static async Task<List<DiscordBannerMotion.Frame>> LoadAuthorBanner(Dictionary<string, object> profile)
		{
			int num = 1;
			try
			{
				byte[] bytes = await NowcastAccountClient.Avatar(NowcastAccountClient.Value(profile, "banner"));
				return (bytes != null) ? (await Task.Run(() => CatalogBannerPlayer.Decode(bytes))) : null;
			}
			catch (Exception ex)
			{
				Log.Write("Author banner: " + ex.GetType().Name);
				return null;
			}
		}

		private async void LoadOwnerWorks()
		{
			int version = ++ownerVersion;
			ownerWorks.Children.Clear();
			if (!GuidId(accountProfile, "id") || Program.Offline)
			{
				ownerWorks.Visibility = Visibility.Collapsed;
				((Border)ownerWorks.Parent).Visibility = Visibility.Collapsed;
				return;
			}
			ownerWorks.Visibility = Visibility.Visible;
			((Border)ownerWorks.Parent).Visibility = Visibility.Visible;
			string owner = NowcastAccountClient.Value(accountProfile, "id");
			try
			{
				Dictionary<string, object> data = await accountClient.MarketCatalog(true, CancellationToken.None);
				if (version != ownerVersion || owner != NowcastAccountClient.Value(accountProfile, "id"))
				{
					return;
				}
				SectionHeading(ownerWorks, "Мои публикации");
				foreach (Dictionary<string, object> item in MarketRows(data, "restrictions"))
				{
					string text = ((NowcastAccountClient.Value(item, "operation") == "status_ban") ? "Публикации заблокированы" : "Блокировка снята");
					ownerWorks.Children.Add(TextLine(text + " · " + NowcastAccountClient.Value(item, "date") + " МСК", 14.0, false));
					ownerWorks.Children.Add(TextLine(NowcastAccountClient.Value(item, "note"), 13.0, true));
				}
				bool flag = false;
				foreach (Dictionary<string, object> item2 in MarketRows(data, "mine"))
				{
					string text2 = NowcastAccountClient.Value(item2, "state");
					flag |= text2 == "published";
					if (item2.ContainsKey("username"))
					{
						ownerWorks.Children.Add(BuildCatalogCard(item2, true));
					}
					string text3 = NowcastAccountClient.Value(item2, "decision_note");
					if (text3.Length > 0)
					{
						ownerWorks.Children.Add(TextLine(text3, 13.0, true));
					}
					DockPanel dockPanel = new DockPanel
					{
						LastChildFill = true,
						Margin = new Thickness(0.0, 5.0, 0.0, 2.0)
					};
					Shell shell = this;
					string text4;
					switch (text2)
					{
					default:
						text4 = "Снято";
						break;
					case "rejected":
						text4 = "Отклонено";
						break;
					case "pending":
						text4 = "На проверке";
						break;
					case "published":
						text4 = "Опубликовано";
						break;
					}
					TextBlock child = shell.TextLine(text4, 12.0, false);
					Border element = new Border
					{
						Background = Brush("StudioTint"),
						CornerRadius = new CornerRadius(8.0),
						Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
						Child = child
					};
					DockPanel.SetDock(element, Dock.Right);
					dockPanel.Children.Add(element);
					TextBlock textBlock = TextLine(NowcastAccountClient.Value(item2, "title"), 15.0, false);
					textBlock.VerticalAlignment = VerticalAlignment.Center;
					if (!item2.ContainsKey("username"))
					{
						dockPanel.Children.Add(textBlock);
					}
					ownerWorks.Children.Add(dockPanel);
				}
				if (!MarketRows(data, "mine").Any())
				{
					ownerWorks.Children.Add(TextLine("Пока нет публикаций.", 14.0, true));
				}
				if (flag)
				{
					ownerWorks.Children.Add(DashboardAction("Открыть публичный профиль →", () =>
					{
						OpenAuthor(owner);
					}));
				}
			}
			catch (Exception)
			{
				if (version == ownerVersion)
				{
					ownerWorks.Children.Add(TextLine("Заявки временно недоступны.", 13.0, true));
				}
			}
		}

		private void BuildBadges()
		{
			StackPanel stackPanel = Page("Значки");
			stackPanel.MaxWidth = 1000.0;
			stackPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			SectionHeading(stackPanel, "Игровая активность", "Перебор игр для «Универсала» или удержание выбранных игр для «Времени в играх».");
			TextBlock textBlock = TextLine("Discord сам решает, что засчитать. Локальный счётчик показывает обработку, а не выданные значки. Обновление значков может задерживаться. Не запускай этот режим рядом с играми с античитом.", 13.0, true);
			textBlock.MaxWidth = 740.0;
			textBlock.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			textBlock.Margin = new Thickness(0.0, 0.0, 0.0, 16.0);
			stackPanel.Children.Add(textBlock);
			BadgeOptions badgeOptions = new BadgeOptions();
			try
			{
				BadgeRunner = new BadgeSession(BadgeFolder);
				badgeCatalogue = new BadgeCatalogue(BadgeFolder);
				string text = System.IO.Path.Combine(BadgeFolder, "options.json");
				if (File.Exists(text) && new FileInfo(text).Length < 100000)
				{
					BadgeOptions badgeOptions2 = new JavaScriptSerializer().Deserialize<BadgeOptions>(File.ReadAllText(text));
					if (badgeOptions2 != null)
					{
						badgeOptions = badgeOptions2;
					}
				}
			}
			catch (Exception ex)
			{
				stackPanel.Children.Add(TextLine(ex.Message, 14.0, false));
				return;
			}
			foreach (string item in badgeOptions.Selected ?? new List<string>())
			{
				badgeSelection.Add(item);
			}
			StackPanel stackPanel2 = new StackPanel
			{
				MinWidth = 500.0,
				MaxWidth = 640.0,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				Width = double.NaN
			};
			stackPanel.Children.Add(stackPanel2);
			stackPanel2.Children.Add(TextLine("Режим", 13.0, true));
			badgeMode = new System.Windows.Controls.ComboBox
			{
				Margin = new Thickness(0.0, 6.0, 0.0, 12.0)
			};
			badgeMode.Items.Add("Перебор игр");
			badgeMode.Items.Add("Накопление часов");
			badgeMode.SelectedIndex = (badgeOptions.Hours ? 1 : 0);
			stackPanel2.Children.Add(badgeMode);
			Controls["badgeMode"] = badgeMode;
			Grid grid = new Grid();
			for (int i = 0; i < 2; i++)
			{
				grid.ColumnDefinitions.Add(new ColumnDefinition());
			}
			for (int j = 0; j < 2; j++)
			{
				grid.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
			}
			stackPanel2.Children.Add(grid);
			badgeParallel = BadgeNumber(grid, 0, 0, "Одновременно · 1–20", badgeOptions.Parallel, "badgeParallel");
			badgeHold = BadgeNumber(grid, 0, 1, "Удержание игры, секунды", badgeOptions.HoldSeconds, "badgeHold");
			badgeLimit = BadgeNumber(grid, 1, 0, "Обработать игр за сессию", badgeOptions.Limit, "badgeLimit");
			badgeDuration = BadgeNumber(grid, 1, 1, "Остановить через минут · 0 = вручную", badgeOptions.DurationMinutes, "badgeDuration");
			badgeSkip = new System.Windows.Controls.CheckBox
			{
				Content = "Пропускать обработанные игры",
				IsChecked = badgeOptions.SkipHistory
			};
			stackPanel2.Children.Add(badgeSkip);
			badgeAdult = new System.Windows.Controls.CheckBox
			{
				Content = "Исключать игры 18+",
				IsChecked = badgeOptions.ExcludeAdult
			};
			stackPanel2.Children.Add(badgeAdult);
			System.Windows.Controls.CheckBox[] array = new System.Windows.Controls.CheckBox[2] { badgeSkip, badgeAdult };
			foreach (System.Windows.Controls.CheckBox checkBox in array)
			{
				System.Windows.Controls.CheckBox c = checkBox;
				c.Loaded += delegate
				{
					MoveSwitch(c, false);
				};
				c.Checked += delegate
				{
					MoveSwitch(c, true);
				};
				c.Unchecked += delegate
				{
					MoveSwitch(c, true);
				};
			}
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 12.0, 0.0, 12.0)
			};
			badgeLoad = ActionButton("Загрузить каталог", () =>
			{
				LoadBadgeCatalogue(false);
			}, true);
			wrapPanel.Children.Add(badgeLoad);
			badgeRefresh = ActionButton("Обновить список", () =>
			{
				LoadBadgeCatalogue(true);
			});
			badgeRefresh.Visibility = Visibility.Collapsed;
			wrapPanel.Children.Add(badgeRefresh);
			badgeCancelLoad = ActionButton("Отменить", () =>
			{
				if (badgeLoadCancellation != null)
				{
					badgeLoadCancellation.Cancel();
				}
			});
			badgeCancelLoad.Visibility = Visibility.Collapsed;
			wrapPanel.Children.Add(badgeCancelLoad);
			stackPanel.Children.Add(wrapPanel);
			badgeNote = TextLine("Каталог ещё не загружен. Загружается публичный список Discord; токен не нужен.", 13.0, true);
			badgeNote.Margin = new Thickness(0.0, 0.0, 0.0, 12.0);
			stackPanel.Children.Add(badgeNote);
			badgeSearch = new System.Windows.Controls.TextBox
			{
				MaxLength = 120,
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
			};
			AutomationProperties.SetName(badgeSearch, "Поиск игры");
			stackPanel.Children.Add(TextLine("Поиск игры", 13.0, true));
			stackPanel.Children.Add(badgeSearch);
			badgeList = new System.Windows.Controls.ListBox
			{
				Height = 220.0,
				Visibility = Visibility.Collapsed,
				Background = Brush("Surface"),
				Foreground = Brush("Ink"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				SelectionMode = System.Windows.Controls.SelectionMode.Multiple,
				HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch
			};
			StyleBadgeList(badgeList);
			VirtualizingPanel.SetIsVirtualizing(badgeList, true);
			VirtualizingPanel.SetVirtualizationMode(badgeList, VirtualizationMode.Recycling);
			ScrollViewer.SetCanContentScroll(badgeList, true);
			stackPanel.Children.Add(badgeList);
			Controls["badgeList"] = badgeList;
			badgeEmpty = TextLine("По фильтрам ничего не найдено.", 13.0, true);
			badgeEmpty.Margin = new Thickness(0.0, 5.0, 0.0, 8.0);
			badgeEmpty.Visibility = Visibility.Collapsed;
			stackPanel.Children.Add(badgeEmpty);
			badgeSelected = TextLine("Выбрано: " + badgeSelection.Count + " / 20. Нажимай строки для выбора; выбор нужен для режима часов.", 12.0, true);
			badgeSelected.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			stackPanel.Children.Add(badgeSelected);
			badgeList.SelectionChanged += (object sender, SelectionChangedEventArgs e) =>
			{
				if (!badgeSelecting)
				{
					foreach (BadgeGame removedItem in e.RemovedItems)
					{
						badgeSelection.Remove(removedItem.Id);
					}
					foreach (BadgeGame addedItem in e.AddedItems)
					{
						if (badgeSelection.Count < 20)
						{
							badgeSelection.Add(addedItem.Id);
						}
						else
						{
							badgeSelecting = true;
							badgeList.SelectedItems.Remove(addedItem);
							badgeSelecting = false;
						}
					}
					badgeSelected.Text = "Выбрано: " + badgeSelection.Count + " / 20. Выбор сохраняется при поиске.";
				}
			};
			badgeSearch.TextChanged += delegate
			{
				badgeSearchTimer.Stop();
				badgeSearchTimer.Start();
			};
			badgeSearchTimer.Tick += delegate
			{
				badgeSearchTimer.Stop();
				FilterBadgeGames();
			};
			badgeAdult.Checked += delegate
			{
				FilterBadgeGames();
			};
			badgeAdult.Unchecked += delegate
			{
				FilterBadgeGames();
			};
			Border border = new Border
			{
				Background = Brush("Surface"),
				CornerRadius = new CornerRadius(8.0),
				Padding = new Thickness(18.0),
				Margin = new Thickness(0.0, 20.0, 0.0, 16.0)
			};
			StackPanel stackPanel3 = (StackPanel)(border.Child = new StackPanel());
			stackPanel.Children.Add(border);
			badgeState = TextLine("Сессия не запущена", 16.0, false);
			badgeCounts = TextLine("Локальная история: " + BadgeRunner.History.Copy().Count + " игр", 13.0, true);
			badgeActive = TextLine("Активных процессов нет", 13.0, true);
			badgeActive.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
			badgeProgress = new System.Windows.Controls.ProgressBar
			{
				Style = (Style)FindResource("DashboardProgress"),
				Visibility = Visibility.Collapsed,
				Height = 4.0,
				Minimum = 0.0,
				Maximum = 1.0,
				Foreground = Brush("Accent"),
				Background = Brush("Line"),
				Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
			};
			stackPanel3.Children.Add(badgeState);
			stackPanel3.Children.Add(badgeCounts);
			stackPanel3.Children.Add(badgeActive);
			stackPanel3.Children.Add(badgeProgress);
			Controls["badgeState"] = badgeState;
			WrapPanel wrapPanel2 = new WrapPanel();
			badgeStart = ActionButton("Запустить", () =>
			{
				StartBadgeSession();
			}, true);
			badgePause = ActionButton("Пауза", () =>
			{
				if (BadgeRunner.IsPaused)
				{
					BadgeRunner.Resume();
				}
				else
				{
					BadgeRunner.Pause();
				}
				RefreshBadges();
			});
			badgeStop = ActionButton("Остановить", () =>
			{
				StopBadgeSession();
			});
			wrapPanel2.Children.Add(badgeStart);
			wrapPanel2.Children.Add(badgePause);
			wrapPanel2.Children.Add(badgeStop);
			StackPanel stackPanel4 = new StackPanel();
			TextBlock textBlock2 = TextLine("", 13.0, true);
			textBlock2.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text")
			{
				Source = badgeState
			});
			textBlock2.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
			stackPanel4.Children.Add(textBlock2);
			stackPanel4.Children.Add(wrapPanel2);
			badgeFooter.Child = stackPanel4;
			badgeFooter.BorderBrush = Brush("Line");
			badgeFooter.BorderThickness = new Thickness(0.0, 1.0, 0.0, 0.0);
			badgeFooter.Padding = new Thickness(0.0, 16.0, 0.0, 0.0);
			Grid.SetRow(badgeFooter, 3);
			body.Children.Add(badgeFooter);
			WrapPanel wrapPanel3 = new WrapPanel
			{
				Margin = new Thickness(0.0, 20.0, 0.0, 16.0)
			};
			wrapPanel3.Children.Add(ActionButton("Импорт истории…", () =>
			{
				if (BadgeRunner.Busy)
				{
					throw new InvalidOperationException("Сначала останови сессию.");
				}
				Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
				{
					Filter = UiLanguage.T("История JSON|*.json")
				};
				if (openFileDialog.ShowDialog(this) == true)
				{
					BadgeRunner.History.Import(openFileDialog.FileName);
					RefreshBadges();
				}
			}));
			wrapPanel3.Children.Add(ActionButton("Экспорт истории…", () =>
			{
				Microsoft.Win32.SaveFileDialog saveFileDialog = new Microsoft.Win32.SaveFileDialog
				{
					Filter = UiLanguage.T("История JSON|*.json"),
					FileName = "nowcast-badges-history.json"
				};
				if (saveFileDialog.ShowDialog(this) == true)
				{
					BadgeRunner.History.Export(saveFileDialog.FileName);
				}
			}));
			wrapPanel3.Children.Add(ActionButton("Очистить историю…", () =>
			{
				if (BadgeRunner.Busy)
				{
					throw new InvalidOperationException("Сначала останови сессию.");
				}
				if (new DeletePresetDialog(this, "Очистить историю?", "Будет очищена только локальная история обработанных игр. Значки Discord не изменятся.", "Очистить историю").ShowDialog() == true)
				{
					BadgeRunner.History.Clear();
					RefreshBadges();
				}
			}));
			stackPanel.Children.Add(wrapPanel3);
			stackPanel.Children.Add(TextLine("На основе mimic-discord · MIT, Timon2306. Создаются только собственные процессы в папке Nowcast. Кнопка остановки доступна и в трее. Таймер не считает время на паузе. При закрытии крестиком режим продолжает работу в трее; «Выйти» завершает все его процессы.", 12.0, true));
			badgeMode.SelectionChanged += delegate
			{
				UpdateBadgeMode();
			};
			UpdateBadgeMode();
			RefreshBadges();
		}

		private System.Windows.Controls.TextBox BadgeNumber(Grid grid, int row, int column, string label, int value, string key)
		{
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(0.0, 0.0, (column == 0) ? 16 : 0, 12.0)
			};
			Grid.SetRow(stackPanel, row);
			Grid.SetColumn(stackPanel, column);
			grid.Children.Add(stackPanel);
			TextBlock textBlock = TextLine(label, 12.0, true);
			textBlock.Margin = new Thickness(0.0, 0.0, 0.0, 6.0);
			stackPanel.Children.Add(textBlock);
			System.Windows.Controls.TextBox textBox = new System.Windows.Controls.TextBox
			{
				Text = value.ToString(),
				MaxLength = 6
			};
			AutomationProperties.SetName(textBox, label);
			stackPanel.Children.Add(textBox);
			Controls[key] = textBox;
			return textBox;
		}

		private void UpdateBadgeMode()
		{
			bool flag = badgeMode.SelectedIndex == 1;
			System.Windows.Controls.TextBox textBox = badgeParallel;
			System.Windows.Controls.TextBox textBox2 = badgeHold;
			System.Windows.Controls.TextBox textBox3 = badgeLimit;
			bool flag2 = (badgeSkip.IsEnabled = !flag);
			bool flag4 = (textBox3.IsEnabled = flag2);
			bool isEnabled = (textBox2.IsEnabled = flag4);
			textBox.IsEnabled = isEnabled;
		}

		internal void SetBadgeGames(List<BadgeGame> games)
		{
			badgeGames = games;
			FilterBadgeGames();
		}

		private void FilterBadgeGames()
		{
			if (badgeList == null)
			{
				return;
			}
			string query = badgeSearch.Text.Trim();
			badgeSelecting = true;
			try
			{
				List<BadgeGame> list = badgeGames.Where((BadgeGame g) => (badgeAdult.IsChecked != true || !g.Adult) && (query.Length == 0 || g.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList();
				badgeList.ItemsSource = list;
				badgeList.Height = Math.Min(238, list.Count * 37 + 4);
				badgeList.Visibility = ((list.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
				badgeEmpty.Visibility = ((list.Count != 0 || badgeGames.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
				badgeRefresh.Visibility = ((badgeGames.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
				badgeLoad.Visibility = ((badgeGames.Count > 0) ? Visibility.Collapsed : Visibility.Visible);
				foreach (BadgeGame item in list)
				{
					if (badgeSelection.Contains(item.Id))
					{
						badgeList.SelectedItems.Add(item);
					}
				}
			}
			finally
			{
				badgeSelecting = false;
			}
		}

		private async void LoadBadgeCatalogue(bool refresh)
		{
			if (badgeLoading || BadgeRunner == null)
			{
				return;
			}
			if (Program.Offline)
			{
				badgeNote.Text = "Проверочный режим: сетевой каталог не загружается.";
				return;
			}
			badgeLoading = true;
			System.Windows.Controls.Button button = badgeLoad;
			bool isEnabled = (badgeRefresh.IsEnabled = false);
			button.IsEnabled = isEnabled;
			badgeCancelLoad.Visibility = Visibility.Visible;
			badgeNote.Text = "Загрузка каталога…";
			badgeLoadCancellation = new CancellationTokenSource();
			try
			{
				List<BadgeGame> list = await badgeCatalogue.Load(refresh, badgeLoadCancellation.Token);
				if (!quitting)
				{
					SetBadgeGames(list);
					badgeNote.Text = badgeCatalogue.Note + " · Windows-игр: " + list.Count;
				}
			}
			catch (OperationCanceledException)
			{
				badgeNote.Text = "Загрузка отменена.";
			}
			catch (Exception ex2)
			{
				badgeNote.Text = "Каталог недоступен: " + ex2.Message;
			}
			finally
			{
				badgeLoadCancellation.Dispose();
				badgeLoadCancellation = null;
				badgeLoading = false;
				System.Windows.Controls.Button button2 = badgeLoad;
				isEnabled = (badgeRefresh.IsEnabled = true);
				button2.IsEnabled = isEnabled;
				badgeCancelLoad.Visibility = Visibility.Collapsed;
			}
		}

		private BadgeOptions ReadBadgeOptions()
		{
			int result;
			int result2;
			int result3;
			int result4;
			if (!int.TryParse(badgeParallel.Text, out result) || !int.TryParse(badgeHold.Text, out result2) || !int.TryParse(badgeLimit.Text, out result3) || !int.TryParse(badgeDuration.Text, out result4))
			{
				throw new InvalidDataException("Параметры сессии должны быть целыми числами.");
			}
			BadgeOptions badgeOptions = new BadgeOptions();
			badgeOptions.Hours = badgeMode.SelectedIndex == 1;
			badgeOptions.Parallel = result;
			badgeOptions.HoldSeconds = result2;
			badgeOptions.Limit = result3;
			badgeOptions.DurationMinutes = result4;
			badgeOptions.SkipHistory = badgeSkip.IsChecked == true;
			badgeOptions.ExcludeAdult = badgeAdult.IsChecked == true;
			badgeOptions.Selected = badgeSelection.ToList();
			badgeOptions.Validate();
			return badgeOptions;
		}

		private async void StartBadgeSession()
		{
			if (badgeStarting || BadgeRunner.Busy)
			{
				return;
			}
			badgeStarting = true;
			badgeStart.IsEnabled = false;
			badgeError = null;
			try
			{
				BadgeOptions options = ReadBadgeOptions();
				if (badgeGames.Count == 0)
				{
					throw new InvalidOperationException("Сначала загрузи каталог игр.");
				}
				BadgeGame[] games = badgeGames.ToArray();
				await Task.Run(() =>
				{
					Atomic.Write(System.IO.Path.Combine(BadgeFolder, "options.json"), new JavaScriptSerializer().Serialize(options));
					BadgeRunner.Start(games, options);
				});
				RefreshBadges();
			}
			catch (Exception ex)
			{
				badgeError = ex.Message;
				badgeState.Text = ex.Message;
			}
			finally
			{
				badgeStarting = false;
				badgeStart.IsEnabled = !BadgeRunner.Busy;
			}
		}

		private async void StopBadgeSession()
		{
			if (BadgeRunner != null)
			{
				badgeStop.IsEnabled = false;
				await BadgeRunner.StopAsync();
				if (!quitting)
				{
					RefreshBadges();
				}
			}
		}

		private void RefreshBadges()
		{
			if (BadgeRunner != null && badgeState != null)
			{
				BadgeSnapshot snapshot = BadgeRunner.Snapshot;
				bool busy = BadgeRunner.Busy;
				SetIfChanged(badgeState, badgeError ?? snapshot.Message);
				string text = FormatTime(snapshot.Elapsed) + ((snapshot.Remaining > 0.0) ? (" · осталось " + FormatTime(snapshot.Remaining)) : "");
				SetIfChanged(badgeCounts, "Обработано: " + snapshot.Completed + " / " + snapshot.Total + " · ошибок/пропусков: " + snapshot.Failed + " · " + text + "\nЛокальная история: " + BadgeRunner.History.Count + " игр. Зачёт в Discord не подтверждён.");
				SetIfChanged(badgeActive, (snapshot.Active.Length == 0) ? "Активных процессов нет" : string.Join("\n", snapshot.Active));
				badgeProgress.Visibility = ((snapshot.Total <= 0) ? Visibility.Collapsed : Visibility.Visible);
				badgeProgress.Value = ((snapshot.Total == 0) ? 0.0 : Math.Min(1.0, (double)snapshot.Completed / (double)snapshot.Total));
				badgeStart.IsEnabled = !busy && !badgeStarting;
				System.Windows.Controls.Button button = badgePause;
				bool isEnabled = (badgeStop.IsEnabled = busy);
				button.IsEnabled = isEnabled;
				badgePause.Content = (BadgeRunner.IsPaused ? "Продолжить" : "Пауза");
				System.Windows.Controls.ComboBox comboBox = badgeMode;
				isEnabled = (badgeList.IsEnabled = !busy);
				comboBox.IsEnabled = isEnabled;
				bool flag3 = badgeMode.SelectedIndex == 1;
				System.Windows.Controls.TextBox textBox = badgeParallel;
				System.Windows.Controls.TextBox textBox2 = badgeHold;
				System.Windows.Controls.TextBox textBox3 = badgeLimit;
				bool flag4 = (badgeSkip.IsEnabled = !busy && !flag3);
				bool flag6 = (textBox3.IsEnabled = flag4);
				isEnabled = (textBox2.IsEnabled = flag6);
				textBox.IsEnabled = isEnabled;
				System.Windows.Controls.TextBox textBox4 = badgeDuration;
				isEnabled = (badgeAdult.IsEnabled = !busy);
				textBox4.IsEnabled = isEnabled;
			}
		}

		private void BuildPreviewSection(string sectionName)
		{
			StackPanel stackPanel = Page(sectionName);
			Grid grid = new Grid
			{
				Height = 160.0,
				ClipToBounds = true
			};
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				Opacity = 0.38,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			if (sectionName == "Каталог")
			{
				for (int i = 0; i < 3; i++)
				{
					stackPanel2.Children.Add(BuildMarketEmptyIllustration());
				}
			}
			else
			{
				stackPanel2.Children.Add(new Border
				{
					Width = 245.0,
					Height = 104.0,
					CornerRadius = new CornerRadius(12.0),
					Background = Brush("Raised"),
					BorderBrush = Brush("Line"),
					BorderThickness = new Thickness(1.0)
				});
			}
			grid.Children.Add(stackPanel2);
			TextBlock textBlock = TextLine("Скоро", 24.0, false);
			textBlock.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
			textBlock.VerticalAlignment = VerticalAlignment.Center;
			textBlock.FontWeight = FontWeights.SemiBold;
			grid.Children.Add(textBlock);
			stackPanel.Children.Add(new Border
			{
				MaxWidth = 760.0,
				Background = Brush("Surface"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(12.0),
				Child = grid
			});
		}

		private static void StyleBadgeList(System.Windows.Controls.ListBox list)
		{
			list.ItemContainerStyle = (Style)XamlReader.Parse("\n<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'\n       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ListBoxItem'>\n  <Setter Property='Template'>\n    <Setter.Value>\n      <ControlTemplate TargetType='ListBoxItem'>\n        <Border x:Name='Row' Background='#16181C' Padding='10,7' BorderThickness='1' BorderBrush='Transparent'>\n          <DockPanel>\n            <TextBlock x:Name='Check' Width='24' Text='✓' Foreground='#B8DCFF' Visibility='Hidden'/>\n            <TextBlock Text='{Binding}' Foreground='#F0F2F6' TextTrimming='CharacterEllipsis'/>\n          </DockPanel>\n        </Border>\n        <ControlTemplate.Triggers>\n          <Trigger Property='IsMouseOver' Value='True'>\n            <Setter TargetName='Row' Property='Background' Value='#292D34'/>\n          </Trigger>\n          <Trigger Property='IsSelected' Value='True'>\n            <Setter TargetName='Row' Property='Background' Value='#29435E'/>\n            <Setter TargetName='Check' Property='Visibility' Value='Visible'/>\n          </Trigger>\n          <Trigger Property='IsKeyboardFocusWithin' Value='True'>\n            <Setter TargetName='Row' Property='BorderBrush' Value='#B8DCFF'/>\n          </Trigger>\n        </ControlTemplate.Triggers>\n      </ControlTemplate>\n    </Setter.Value>\n  </Setter>\n</Style>");
		}

		private void BuildCatalog(StackPanel parent)
		{
			try
			{
				catalogOptions = AppCatalog.Read();
			}
			catch (Exception ex)
			{
				parent.Children.Add(TextLine("Не удалось открыть каталог: " + ex.Message, 14.0, true));
				return;
			}
			SectionHeading(parent, "Каталог приложений", "Выбери программы для автоматической активности. Доступные данные указаны под названием.");
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
			};
			parent.Children.Add(wrapPanel);
			wrapPanel.Children.Add(ActionButton("Подключить подробную активность…", () =>
			{
				OpenIntegrations();
			}));
			System.Windows.Controls.Button element = ActionButton("Показывать запущенное приложение", () =>
			{
				Settings settings = Settings.Load();
				settings.Own = false;
				settings.Save();
				Engine.Reload();
				Notify("Активность выбирается по запущенным приложениям. Свой статус сохранён.");
			});
			wrapPanel.Children.Add(element);
			System.Windows.Controls.CheckBox privacy = new System.Windows.Controls.CheckBox
			{
				Content = "Показывать названия открытых окон в активности",
				IsChecked = catalogOptions.ShareWindowTitles,
				Margin = new Thickness(0.0, 0.0, 0.0, 10.0),
				ToolTip = "Может раскрыть имя проекта, документа или файла. Пароли, терминалы и почтовые приложения исключены."
			};
			privacy.Loaded += delegate
			{
				MoveSwitch(privacy, false);
			};
			privacy.Checked += delegate
			{
				if (privacy.IsLoaded)
				{
					MoveSwitch(privacy, true);
				}
			};
			privacy.Unchecked += delegate
			{
				if (privacy.IsLoaded)
				{
					MoveSwitch(privacy, true);
				}
			};
			bool restoringPrivacy = false;
			Action savePrivacy = () =>
			{
				if (restoringPrivacy)
				{
					return;
				}
				bool shareWindowTitles = catalogOptions.ShareWindowTitles;
				try
				{
					catalogOptions.ShareWindowTitles = privacy.IsChecked == true;
					AppCatalog.Save(catalogOptions);
					Engine.Reload();
				}
				catch (Exception ex2)
				{
					catalogOptions.ShareWindowTitles = shareWindowTitles;
					restoringPrivacy = true;
					privacy.IsChecked = shareWindowTitles;
					restoringPrivacy = false;
					Notify("Не удалось сохранить настройку: " + ex2.Message, true);
				}
			};
			privacy.Checked += delegate
			{
				savePrivacy();
			};
			privacy.Unchecked += delegate
			{
				savePrivacy();
			};
			parent.Children.Add(TextLine("Поиск программы", 12.0, true));
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 6.0, 0.0, 12.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(210.0)
			});
			parent.Children.Add(grid);
			catalogSearch = new System.Windows.Controls.TextBox
			{
				MaxLength = 80,
				Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
				ToolTip = "Найти программу"
			};
			AutomationProperties.SetName(catalogSearch, "Поиск программы");
			grid.Children.Add(catalogSearch);
			Controls["catalogSearch"] = catalogSearch;
			catalogCategory = new System.Windows.Controls.ComboBox();
			catalogCategory.Items.Add("Все категории");
			foreach (string item in AppCatalog.All.Select((CatalogApp a) => a.Category).Distinct())
			{
				catalogCategory.Items.Add(item);
			}
			catalogCategory.SelectedIndex = 0;
			Grid.SetColumn(catalogCategory, 1);
			grid.Children.Add(catalogCategory);
			AutomationProperties.SetName(catalogCategory, "Категория приложений");
			WrapPanel wrapPanel2 = new WrapPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
			};
			parent.Children.Add(wrapPanel2);
			wrapPanel2.Children.Add(ActionButton("Включить все", () =>
			{
				CommitCatalog(AppCatalog.All.Select((CatalogApp a) => a.Id).ToList());
				RefreshCatalog();
			}));
			wrapPanel2.Children.Add(ActionButton("Включить запущенные", () =>
			{
				List<AppProcess> running = AppCatalog.Scan(AppCatalog.All.SelectMany((CatalogApp a) => a.Processes));
				CommitCatalog(catalogOptions.Enabled.Concat(from a in AppCatalog.All
					where running.Any((AppProcess p) => a.Processes.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
					select a.Id).Distinct().ToList());
				RefreshCatalog();
			}));
			wrapPanel2.Children.Add(ActionButton("Выключить каталог", () =>
			{
				CommitCatalog(new List<string>());
				RefreshCatalog();
			}));
			catalogCount = TextLine("", 12.0, true);
			catalogCount.Margin = new Thickness(0.0, 0.0, 0.0, 8.0);
			parent.Children.Add(catalogCount);
			catalogRows = new StackPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
			};
			parent.Children.Add(catalogRows);
			Controls["catalogRows"] = catalogRows;
			WrapPanel wrapPanel3 = new WrapPanel
			{
				Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
			};
			catalogPrevious = ActionButton("Назад", () =>
			{
				if (catalogPage > 0)
				{
					catalogPage--;
					RefreshCatalog();
				}
			});
			catalogNext = ActionButton("Дальше", () =>
			{
				catalogPage++;
				RefreshCatalog();
			});
			catalogPageLabel = TextLine("", 12.0, true);
			catalogPageLabel.Margin = new Thickness(2.0, 10.0, 12.0, 8.0);
			wrapPanel3.Children.Add(catalogPrevious);
			wrapPanel3.Children.Add(catalogPageLabel);
			wrapPanel3.Children.Add(catalogNext);
			parent.Children.Add(wrapPanel3);
			catalogEmpty = TextLine("Ничего не найдено. Измени запрос или выбери другую категорию.", 14.0, true);
			catalogEmpty.Margin = new Thickness(0.0, 16.0, 0.0, 24.0);
			parent.Children.Add(catalogEmpty);
			Controls["catalogEmpty"] = catalogEmpty;
			catalogState = TextLine("", 12.0, true);
			catalogState.Margin = new Thickness(0.0, 10.0, 0.0, 20.0);
			parent.Children.Add(catalogState);
			privacy.Margin = new Thickness(0.0, 8.0, 0.0, 18.0);
			parent.Children.Add(privacy);
			catalogSearch.TextChanged += delegate
			{
				catalogPage = 0;
				RefreshCatalog();
			};
			catalogCategory.SelectionChanged += delegate
			{
				catalogPage = 0;
				RefreshCatalog();
			};
			RefreshCatalog();
		}

		private void CommitCatalog(List<string> enabled)
		{
			CatalogOptions options = new CatalogOptions
			{
				Enabled = enabled,
				ShareWindowTitles = catalogOptions.ShareWindowTitles
			};
			AppCatalog.Save(options);
			catalogOptions = options;
			Engine.Reload();
		}

		private void RefreshCatalog()
		{
			if (catalogRows == null)
			{
				return;
			}
			catalogRows.Children.Clear();
			string query = catalogSearch.Text.Trim();
			string category = catalogCategory.SelectedItem as string;
			CatalogApp[] shown = AppCatalog.All.Where((CatalogApp a) => (catalogCategory.SelectedIndex == 0 || a.Category == category) && (query.Length == 0 || a.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || a.Processes.Any((string p) => p.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))).ToArray();
			int num = Math.Max(1, (shown.Length + 7 - 1) / 7);
			catalogPage = Math.Max(0, Math.Min(catalogPage, num - 1));
			catalogPrevious.IsEnabled = catalogPage > 0;
			catalogNext.IsEnabled = catalogPage + 1 < num;
			System.Windows.Controls.Button button = catalogPrevious;
			System.Windows.Controls.Button button2 = catalogNext;
			Visibility visibility = (catalogPageLabel.Visibility = ((num <= 1) ? Visibility.Collapsed : Visibility.Visible));
			Visibility visibility3 = (button2.Visibility = visibility);
			button.Visibility = visibility3;
			catalogPageLabel.Text = catalogPage + 1 + " из " + num;
			foreach (CatalogApp item2 in shown.Skip(catalogPage * 7).Take(7))
			{
				CatalogApp item = item2;
				StackPanel stackPanel = new StackPanel();
				stackPanel.Children.Add(TextLine(item2.Name, 14.0, false));
				stackPanel.Children.Add(TextLine(DetailBridge.Capability(item2), 12.0, true));
				System.Windows.Controls.CheckBox box = new System.Windows.Controls.CheckBox
				{
					Content = stackPanel,
					Tag = CatalogLogos.Create(item2.Id),
					ToolTip = item2.Category + "\n" + DetailBridge.Status(item2),
					IsChecked = catalogOptions.Enabled.Contains(item2.Id),
					Style = (Style)FindResource("SourceSwitch"),
					Margin = new Thickness(0.0, 5.0, 8.0, 5.0),
					MinHeight = 52.0
				};
				AutomationProperties.SetName(box, "Активность " + item2.Name);
				box.Loaded += delegate
				{
					MoveSwitch(box, false);
				};
				bool restoring = false;
				Action commit = () =>
				{
					if (restoring)
					{
						return;
					}
					try
					{
						List<string> list = new List<string>(catalogOptions.Enabled);
						if (box.IsChecked == true)
						{
							if (!list.Contains(item.Id))
							{
								list.Add(item.Id);
							}
						}
						else
						{
							list.Remove(item.Id);
						}
						CommitCatalog(list);
						MoveSwitch(box, true);
						UpdateCatalogCount(shown.Length);
					}
					catch (Exception ex)
					{
						restoring = true;
						box.IsChecked = catalogOptions.Enabled.Contains(item.Id);
						restoring = false;
						Notify("Не удалось сохранить каталог: " + ex.Message, true);
					}
				};
				box.Checked += delegate
				{
					commit();
				};
				box.Unchecked += delegate
				{
					commit();
				};
				catalogRows.Children.Add(box);
			}
			UpdateCatalogCount(shown.Length);
			catalogEmpty.Visibility = ((shown.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
			catalogRows.Visibility = ((shown.Length == 0) ? Visibility.Collapsed : Visibility.Visible);
		}

		private void UpdateCatalogCount(int shown)
		{
			catalogCount.Text = AppCatalog.All.Length + " программ · включено " + AppCatalog.All.Count((CatalogApp a) => catalogOptions.Enabled.Contains(a.Id)) + " · показано " + shown;
		}

		private WrapPanel BuildCatalogFilters()
		{
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
			};
			System.Windows.Controls.TextBox search = new System.Windows.Controls.TextBox
			{
				Width = 205.0,
				MaxLength = 100,
				MinHeight = 34.0,
				VerticalContentAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 12.0, 4.0)
			};
			System.Windows.Controls.Label element = new System.Windows.Controls.Label
			{
				Content = "Поиск",
				Target = search,
				VerticalContentAlignment = VerticalAlignment.Center,
				Foreground = Brush("Ink"),
				Margin = new Thickness(0.0, 0.0, 4.0, 4.0)
			};
			AutomationProperties.SetName(search, "Поиск по названию или автору");
			search.ToolTip = "Название набора или @ник автора";
			wrapPanel.Children.Add(element);
			wrapPanel.Children.Add(search);
			List<System.Windows.Controls.Button> choices = new List<System.Windows.Controls.Button>();
			DispatcherTimer delay = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(300.0)
			};
			Action apply = () =>
			{
				delay.Stop();
				catalogQuery = search.Text.Trim();
				marketPage = 1;
				if (marketLoading)
				{
					marketReloadRequested = true;
				}
				else
				{
					OpenMarketPage();
				}
			};
			delay.Tick += delegate
			{
				apply();
			};
			search.TextChanged += delegate
			{
				delay.Stop();
				delay.Start();
			};
			string[] array = new string[4] { "", "profile", "preset", "bundle" };
			foreach (string text in array)
			{
				string kind = text;
				System.Windows.Controls.Button button = ActionButton((kind == "") ? "Все" : MarketKindLabel(kind), () =>
				{
					catalogKind = kind;
					foreach (System.Windows.Controls.Button item in choices)
					{
						item.BorderBrush = Brush(((string)item.Tag == kind) ? "Signal" : "Line");
					}
					apply();
				});
				button.Tag = kind;
				button.BorderBrush = Brush((kind == "") ? "Signal" : "Line");
				choices.Add(button);
				wrapPanel.Children.Add(button);
			}
			return wrapPanel;
		}

		private ListBoxItem BuildCatalogTile(Dictionary<string, object> row)
		{
			Grid grid = BuildCatalogCard(row, false, true);
			ListBoxItem listBoxItem = new ListBoxItem
			{
				Width = 310.0,
				VerticalAlignment = VerticalAlignment.Top,
				Tag = row,
				Content = grid
			};
			AutomationProperties.SetName(listBoxItem, AutomationProperties.GetName(grid));
			return listBoxItem;
		}

		private FrameworkElement PublicationClock(int position, int duration)
		{
			position = Math.Max(0, Math.Min(position, duration));
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
			};
			TextBlock element = TextLine(FormatTime(position), 12.0, true);
			TextBlock element2 = TextLine(FormatTime(duration), 12.0, true);
			DockPanel.SetDock(element, Dock.Left);
			dockPanel.Children.Add(element);
			DockPanel.SetDock(element2, Dock.Right);
			dockPanel.Children.Add(element2);
			Grid grid = new Grid
			{
				Height = 4.0,
				Margin = new Thickness(9.0, 0.0, 9.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			grid.Children.Add(new Border
			{
				Background = Brush("Line"),
				CornerRadius = new CornerRadius(2.0)
			});
			Grid element3 = new Grid
			{
				ColumnDefinitions = 
				{
					new ColumnDefinition
					{
						Width = new GridLength(position, GridUnitType.Star)
					},
					new ColumnDefinition
					{
						Width = new GridLength(duration - position, GridUnitType.Star)
					}
				},
				Children = { (UIElement)new Border
				{
					Background = Brush("Ink"),
					CornerRadius = new CornerRadius(2.0)
				} }
			};
			grid.Children.Add(element3);
			dockPanel.Children.Add(grid);
			return dockPanel;
		}

		private Grid BuildCatalogCard(Dictionary<string, object> row, bool owner = false, bool linkAuthor = false)
		{
			string kind = MarketKind(row);
			string id = NowcastAccountClient.Value(row, "id");
			string text = NowcastAccountClient.Value(row, "title");
			string text2 = NowcastAccountClient.Value(row, "username");
			string text3 = NowcastAccountClient.Value(row, "description");
			StackPanel stackPanel = new StackPanel();
			Border card = new Border
			{
				CornerRadius = new CornerRadius(13.0),
				Child = stackPanel
			};
			card.SizeChanged += delegate
			{
				card.Clip = new RectangleGeometry(new Rect(0.0, 0.0, card.ActualWidth, card.ActualHeight), 13.0, 13.0);
			};
			Grid tile = new Grid();
			tile.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto,
				SharedSizeGroup = "CatalogCardHeight"
			});
			tile.Children.Add(card);
			TextBlock textBlock = TextLine(text, 20.0, false);
			textBlock.FontWeight = FontWeights.Bold;
			TextBlock textBlock2 = TextLine("@" + text2, 13.0, false);
			TextBlock textBlock3 = TextLine(text3, 13.0, false);
			SolidColorBrush solidColorBrush = PaintProfile(ProfileColor(NowcastAccountClient.Value(row, "accent"), "#26262D"), textBlock, textBlock2, textBlock3);
			card.Background = solidColorBrush;
			Border banner = new Border
			{
				Height = 96.0,
				Background = new LinearGradientBrush(solidColorBrush.Color, System.Windows.Media.Color.FromRgb(39, 40, 52), 25.0)
			};
			TextBlock initials = TextLine((text2.Length == 0) ? "?" : StringInfo.GetNextTextElement(text2).ToUpperInvariant(), 23.0, false);
			initials.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
			initials.VerticalAlignment = VerticalAlignment.Center;
			Border avatar = new Border
			{
				Width = 72.0,
				Height = 72.0,
				CornerRadius = new CornerRadius(36.0),
				BorderBrush = solidColorBrush,
				BorderThickness = new Thickness(5.0),
				Background = Brush("Raised"),
				Child = initials,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				Margin = new Thickness(12.0, -29.0, 0.0, 0.0)
			};
			if (kind != "preset")
			{
				stackPanel.Children.Add(banner);
				stackPanel.Children.Add(avatar);
			}
			StackPanel stackPanel2 = new StackPanel
			{
				Margin = new Thickness(16.0, 8.0, 16.0, 16.0)
			};
			stackPanel.Children.Add(stackPanel2);
			stackPanel2.Children.Add(textBlock);
			if (linkAuthor && GuidId(row, "author_id"))
			{
				string author = NowcastAccountClient.Value(row, "author_id");
				Hyperlink hyperlink = new Hyperlink(new Run("@" + text2))
				{
					Foreground = textBlock2.Foreground,
					ToolTip = "Профиль автора",
					TextDecorations = null
				};
				hyperlink.Click += (object sender, RoutedEventArgs e) =>
				{
					e.Handled = true;
					OpenAuthor(author);
				};
				textBlock2.Text = "";
				textBlock2.Inlines.Add(hyperlink);
				textBlock2.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			}
			stackPanel2.Children.Add(textBlock2);
			if (text3.Length > 0)
			{
				textBlock3.Margin = new Thickness(0.0, 9.0, 0.0, 0.0);
				stackPanel2.Children.Add(textBlock3);
			}
			Border statusImage = new Border
			{
				Width = 52.0,
				Height = 52.0,
				CornerRadius = new CornerRadius(8.0),
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				Visibility = Visibility.Collapsed
			};
			object value;
			Dictionary<string, object> preset = (row.TryGetValue("preset", out value) ? (value as Dictionary<string, object>) : null);
			if (kind != "profile" && preset != null)
			{
				DockPanel dockPanel = new DockPanel();
				DockPanel.SetDock(statusImage, Dock.Left);
				dockPanel.Children.Add(statusImage);
				StackPanel stackPanel3 = new StackPanel();
				string text4 = NowcastAccountClient.Value(preset, "Type");
				string text5 = NowcastAccountClient.Value(preset, "ActivityName");
				UIElementCollection children = stackPanel3.Children;
				Shell shell = this;
				string text6;
				if (text4 == "watching")
				{
					text6 = "Смотрит";
				}
				else
				{
					text6 = ((text4 == "playing") ? "Играет" : "Слушает");
				}
				children.Add(shell.TextLine(text6 + ((text5.Length > 0) ? (" " + text5) : ""), 12.0, true));
				TextBlock textBlock4 = TextLine(NowcastAccountClient.Value(preset, "Title"), 15.0, false);
				textBlock4.FontWeight = FontWeights.SemiBold;
				stackPanel3.Children.Add(textBlock4);
				string text7 = NowcastAccountClient.Value(preset, "Line2");
				if (text7.Length > 0)
				{
					stackPanel3.Children.Add(TextLine(text7, 13.0, false));
				}
				dockPanel.Children.Add(stackPanel3);
				StackPanel stackPanel4 = new StackPanel();
				stackPanel4.Children.Add(dockPanel);
				int result;
				int result2;
				if (NowcastAccountClient.Value(preset, "Timing") == "manual" && preset.ContainsKey("Duration") && preset.ContainsKey("Position") && int.TryParse(Convert.ToString(preset["Duration"]), out result) && result > 0 && int.TryParse(Convert.ToString(preset["Position"]), out result2))
				{
					stackPanel4.Children.Add(PublicationClock(result2, result));
				}
				stackPanel2.Children.Add(new Border
				{
					Background = Brush("Surface"),
					Padding = new Thickness(12.0),
					Margin = new Thickness(0.0, 12.0, 0.0, 0.0),
					CornerRadius = new CornerRadius(9.0),
					Child = stackPanel4
				});
			}
			bool loaded = false;
			AutomationProperties.SetName(tile, text + ", " + MarketKindLabel(kind) + ", @" + text2);
			tile.Loaded += async delegate
			{
				if (loaded)
				{
					return;
				}
				loaded = true;
				await catalogImages.WaitAsync();
				try
				{
					if (!tile.IsLoaded)
					{
						loaded = false;
					}
					else
					{
						if (kind != "preset" && object.Equals(row.ContainsKey("has_avatar") ? row["has_avatar"] : null, true))
						{
							BitmapImage bitmapImage = await LoadMarketArtwork(id, "avatar", 128, owner);
							if (bitmapImage != null)
							{
								avatar.Background = new ImageBrush(bitmapImage)
								{
									Stretch = Stretch.UniformToFill
								};
								initials.Visibility = Visibility.Collapsed;
							}
						}
						if (kind != "preset" && object.Equals(row.ContainsKey("has_banner") ? row["has_banner"] : null, true))
						{
							List<DiscordBannerMotion.Frame> list = await LoadCatalogBanner(id, "banner", owner);
							if (list != null)
							{
								new CatalogBannerPlayer(banner).Set(list);
							}
						}
						if (kind != "profile" && preset != null && object.Equals(row.ContainsKey("has_preset_picture") ? row["has_preset_picture"] : null, true))
						{
							List<DiscordBannerMotion.Frame> list2 = await LoadCatalogBanner(id, "preset_picture", owner);
							if (list2 != null)
							{
								new CatalogBannerPlayer(statusImage).Set(list2);
								statusImage.Visibility = Visibility.Visible;
							}
						}
					}
				}
				finally
				{
					catalogImages.Release();
				}
			};
			return tile;
		}

		private static FrameworkElement CommunityIcon(bool telegram)
		{
			string text = (telegram ? "M11.944 0A12 12 0 0 0 0 12a12 12 0 0 0 12 12 12 12 0 0 0 12-12A12 12 0 0 0 12 0a12 12 0 0 0-.056 0zm4.962 7.224c.1-.002.321.023.465.14a.506.506 0 0 1 .171.325c.016.093.036.306.02.472-.18 1.898-.962 6.502-1.36 8.627-.168.9-.499 1.201-.82 1.23-.696.065-1.225-.46-1.9-.902-1.056-.693-1.653-1.124-2.678-1.8-1.185-.78-.417-1.21.258-1.91.177-.184 3.247-2.977 3.307-3.23.007-.032.014-.15-.056-.212s-.174-.041-.249-.024c-.106.024-1.793 1.14-5.061 3.345-.48.33-.913.49-1.302.48-.428-.008-1.252-.241-1.865-.44-.752-.245-1.349-.374-1.297-.789.027-.216.325-.437.893-.663 3.498-1.524 5.83-2.529 6.998-3.014 3.332-1.386 4.025-1.627 4.476-1.635z" : "M20.317 4.3698a19.7913 19.7913 0 00-4.8851-1.5152.0741.0741 0 00-.0785.0371c-.211.3753-.4447.8648-.6083 1.2495-1.8447-.2762-3.68-.2762-5.4868 0-.1636-.3933-.4058-.8742-.6177-1.2495a.077.077 0 00-.0785-.037 19.7363 19.7363 0 00-4.8852 1.515.0699.0699 0 00-.0321.0277C.5334 9.0458-.319 13.5799.0992 18.0578a.0824.0824 0 00.0312.0561c2.0528 1.5076 4.0413 2.4228 5.9929 3.0294a.0777.0777 0 00.0842-.0276c.4616-.6304.8731-1.2952 1.226-1.9942a.076.076 0 00-.0416-.1057c-.6528-.2476-1.2743-.5495-1.8722-.8923a.077.077 0 01-.0076-.1277c.1258-.0943.2517-.1923.3718-.2914a.0743.0743 0 01.0776-.0105c3.9278 1.7933 8.18 1.7933 12.0614 0a.0739.0739 0 01.0785.0095c.1202.099.246.1981.3728.2924a.077.077 0 01-.0066.1276 12.2986 12.2986 0 01-1.873.8914.0766.0766 0 00-.0407.1067c.3604.698.7719 1.3628 1.225 1.9932a.076.076 0 00.0842.0286c1.961-.6067 3.9495-1.5219 6.0023-3.0294a.077.077 0 00.0313-.0552c.5004-5.177-.8382-9.6739-3.5485-13.6604a.061.061 0 00-.0312-.0286zM8.02 15.3312c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9555-2.4189 2.157-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.9555 2.4189-2.1569 2.4189zm7.9748 0c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9554-2.4189 2.1569-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.946 2.4189-2.1568 2.4189Z");
			Geometry geometry = Geometry.Parse("F0 " + text);
			geometry.Freeze();
			Canvas canvas = new Canvas
			{
				Width = 24.0,
				Height = 24.0
			};
			canvas.Children.Add(new System.Windows.Shapes.Path
			{
				Data = geometry,
				Fill = new SolidColorBrush(telegram ? System.Windows.Media.Color.FromRgb(42, 171, 238) : System.Windows.Media.Color.FromRgb(120, 137, byte.MaxValue))
			});
			return new Viewbox
			{
				Width = 21.0,
				Height = 21.0,
				Child = canvas,
				IsHitTestVisible = false,
				VerticalAlignment = VerticalAlignment.Center
			};
		}

		private System.Windows.Controls.Button CommunityLink(bool telegram, bool iconOnly)
		{
			string text = (telegram ? "Новости в Telegram" : "Поддержка в Discord");
			string url = (telegram ? "https://github.com/e3x4i/discord-nowcast-fix" : "https://github.com/e3x4i/discord-nowcast-fix");
			System.Windows.Controls.Button button = ActionButton("", () =>
			{
				Open(url);
			});
			button.ToolTip = text + "\n" + url;
			AutomationProperties.SetName(button, text);
			StackPanel stackPanel = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center
			};
			stackPanel.Children.Add(CommunityIcon(telegram));
			if (!iconOnly)
			{
				TextBlock textBlock = TextLine(text, 12.0, false);
				textBlock.VerticalAlignment = VerticalAlignment.Center;
				textBlock.Margin = new Thickness(9.0, 0.0, 0.0, 0.0);
				stackPanel.Children.Add(textBlock);
				button.Padding = new Thickness(12.0, 9.0, 12.0, 9.0);
			}
			else
			{
				button.Style = (Style)FindResource("Quiet");
				double num = (button.MinHeight = 38.0);
				double width = (button.Height = num);
				button.Width = width;
				button.Padding = new Thickness(8.0);
				button.Margin = new Thickness(2.0, 0.0, 2.0, 0.0);
				button.HorizontalContentAlignment = System.Windows.HorizontalAlignment.Center;
			}
			button.Content = stackPanel;
			return button;
		}

		private void BuildCommunityDock(Grid sidebar)
		{
			StackPanel stackPanel = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal
			};
			System.Windows.Controls.Button button = CommunityLink(false, true);
			System.Windows.Controls.Button button2 = CommunityLink(true, true);
			stackPanel.Children.Add(button);
			stackPanel.Children.Add(button2);
			communityFooter = new Border
			{
				Child = stackPanel,
				CornerRadius = new CornerRadius(12.0),
				Background = Brush("Surface"),
				Padding = new Thickness(4.0),
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
				Visibility = Visibility.Collapsed
			};
			Grid.SetRow(communityFooter, 4);
			body.Children.Add(communityFooter);
			Controls["communityFooter"] = communityFooter;
			Controls["communityDiscord"] = button;
			Controls["communityTelegram"] = button2;
		}

		private void OpenIntegrations()
		{
			BuildIntegrationsDialog().ShowDialog();
		}

		internal Window BuildIntegrationsDialog()
		{
			Window window = UiLanguage.CreateWindow();
			window.Owner = this;
			window.Title = UiLanguage.T("Подключить подробную активность");
			window.Width = 680.0;
			window.Height = 760.0;
			window.MinWidth = 560.0;
			window.MinHeight = 480.0;
			window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
			window.Background = Background;
			window.Foreground = Brush("Ink");
			window.ShowInTaskbar = false;
			window.Background = Background;
			window.FontFamily = FontFamily;
			window.FontSize = FontSize;
			window.UseLayoutRounding = true;
			window.SnapsToDevicePixels = true;
			window.Resources.MergedDictionaries.Add(Resources);
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(24.0)
			};
			window.Content = new ScrollViewer
			{
				Content = stackPanel,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto
			};
			SectionHeading(stackPanel, "Подробные данные из приложения", "Выбери программу и настрой адаптер. Discord получает две строки и значок.");
			System.Windows.Controls.ComboBox select = new System.Windows.Controls.ComboBox
			{
				Margin = new Thickness(0.0, 18.0, 0.0, 14.0),
				ItemsSource = AppCatalog.All.Where((CatalogApp a) => DetailBridge.AdapterIds.Contains(a.Id)).ToArray()
			};
			stackPanel.Children.Add(select);
			TextBlock status = TextLine("", 13.0, false);
			stackPanel.Children.Add(status);
			StackPanel gamePanel = new StackPanel
			{
				Margin = new Thickness(0.0, 18.0, 0.0, 0.0)
			};
			stackPanel.Children.Add(gamePanel);
			gamePanel.Children.Add(TextLine("1. Укажи папку игры", 16.0, false));
			gamePanel.Children.Add(TextLine("В Steam: ПКМ по игре → Управление → Просмотреть локальные файлы. Скопируй адрес из строки Проводника и вставь сюда.", 13.0, true));
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 6.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			gamePanel.Children.Add(grid);
			System.Windows.Controls.TextBox pathBox = new System.Windows.Controls.TextBox
			{
				MaxLength = 2048,
				MinWidth = 180.0,
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
				ToolTip = "Например D:\\SteamLibrary\\steamapps\\common\\dota 2 beta"
			};
			AutomationProperties.SetName(pathBox, "Путь к папке игры");
			grid.Children.Add(pathBox);
			System.Windows.Controls.Button button = ActionButton("Обзор…", () =>
			{
				using (FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
				{
					Description = "Выбери папку установленной игры"
				})
				{
					if (Directory.Exists(pathBox.Text))
					{
						folderBrowserDialog.SelectedPath = pathBox.Text;
					}
					if (folderBrowserDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
					{
						pathBox.Text = folderBrowserDialog.SelectedPath;
					}
				}
			});
			button.Margin = new Thickness(0.0);
			Grid.SetColumn(button, 1);
			grid.Children.Add(button);
			gamePanel.Children.Add(TextLine("Можно вставить путь в кавычках, к корню игры или её вложенной папке cfg. При подключении программа в каталоге и автовыбор включатся автоматически.", 12.0, true));
			TextBlock message = TextLine("", 13.0, true);
			message.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
			System.Windows.Controls.Button connectGame = ActionButton("Подключить", () =>
			{
				try
				{
					CatalogApp catalogApp = (CatalogApp)select.SelectedItem;
					message.Text = IntegrationSetup.ConnectGame(catalogApp.Id, pathBox.Text);
					pathBox.Text = IntegrationSetup.SavedGamePath(catalogApp.Id);
					Engine.Reload();
					if (catalogRows != null)
					{
						catalogOptions = AppCatalog.Read();
						RefreshCatalog();
					}
					status.Text = DetailBridge.Status(catalogApp);
				}
				catch (Exception ex)
				{
					message.Text = "Не удалось подключить: " + ex.Message;
				}
			});
			connectGame.Style = (Style)FindResource("Primary");
			connectGame.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			connectGame.Margin = new Thickness(0.0, 12.0, 0.0, 8.0);
			gamePanel.Children.Add(connectGame);
			StackPanel launchPanel = new StackPanel
			{
				Margin = new Thickness(0.0, 16.0, 0.0, 0.0)
			};
			gamePanel.Children.Add(launchPanel);
			launchPanel.Children.Add(TextLine("2. Скопируй параметр запуска", 16.0, false));
			Grid grid2 = new Grid
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 4.0)
			};
			grid2.ColumnDefinitions.Add(new ColumnDefinition());
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			launchPanel.Children.Add(grid2);
			System.Windows.Controls.TextBox flag = new System.Windows.Controls.TextBox
			{
				Text = "-gamestateintegration",
				IsReadOnly = true,
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
			};
			AutomationProperties.SetName(flag, "Параметр запуска Dota 2");
			grid2.Children.Add(flag);
			System.Windows.Controls.Button button2 = ActionButton("Копировать", () =>
			{
				try
				{
					System.Windows.Clipboard.SetText(flag.Text);
					message.Text = "Параметр скопирован. Вставь его в Steam → Dota 2 → Свойства → Общие → Параметры запуска.";
				}
				catch (COMException)
				{
					message.Text = "Буфер обмена занят. Выдели параметр слева и нажми Ctrl+C.";
				}
			});
			button2.Margin = new Thickness(0.0);
			Grid.SetColumn(button2, 1);
			grid2.Children.Add(button2);
			stackPanel.Children.Add(message);
			TextBlock instructions = TextLine("", 13.0, true);
			instructions.Margin = new Thickness(0.0, 18.0, 0.0, 18.0);
			stackPanel.Children.Add(instructions);
			System.Windows.Controls.Button button3 = ActionButton("", () =>
			{
				try
				{
					CatalogApp catalogApp = (CatalogApp)select.SelectedItem;
					message.Text = IntegrationSetup.Connect(catalogApp.Id);
					Engine.Reload();
					status.Text = DetailBridge.Status(catalogApp);
				}
				catch (Exception ex)
				{
					message.Text = "Не удалось подключить: " + ex.Message;
				}
			});
			button3.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			stackPanel.Children.Add(button3);
			Dictionary<string, string> enteredPaths = new Dictionary<string, string>();
			string previous = null;
			select.SelectionChanged += delegate
			{
				if (previous != null && IntegrationSetup.IsGame(previous))
				{
					enteredPaths[previous] = pathBox.Text;
				}
				CatalogApp catalogApp = (CatalogApp)select.SelectedItem;
				previous = catalogApp.Id;
				bool flag2 = IntegrationSetup.IsGame(catalogApp.Id);
				gamePanel.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
				button3.Visibility = (flag2 ? Visibility.Collapsed : Visibility.Visible);
				launchPanel.Visibility = ((!(catalogApp.Id == "dota-2")) ? Visibility.Collapsed : Visibility.Visible);
				pathBox.Text = (enteredPaths.ContainsKey(catalogApp.Id) ? enteredPaths[catalogApp.Id] : IntegrationSetup.SavedGamePath(catalogApp.Id));
				connectGame.Content = "Подключить " + catalogApp.Name;
				status.Text = DetailBridge.Status(catalogApp);
				instructions.Text = IntegrationSetup.Instructions(catalogApp.Id);
				button3.Content = ((catalogApp.Id == "claude-code" || catalogApp.Id == "vs-code" || catalogApp.Id == "cursor" || catalogApp.Id == "vscodium") ? "Подключить" : "Подготовить файлы…");
				message.Text = "";
			};
			DispatcherTimer timer = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(2.0)
			};
			timer.Tick += delegate
			{
				CatalogApp catalogApp = select.SelectedItem as CatalogApp;
				if (catalogApp != null)
				{
					status.Text = DetailBridge.Status(catalogApp);
				}
			};
			window.Loaded += delegate
			{
				timer.Start();
			};
			window.Closed += delegate
			{
				timer.Stop();
			};
			select.SelectedIndex = 0;
			return window;
		}

		private void BuildLastOwnCard(StackPanel layout)
		{
			StackPanel stackPanel = new StackPanel();
			Border border = new Border
			{
				Child = stackPanel,
				Background = Brush("Surface"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(14.0),
				Padding = new Thickness(16.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
			};
			Controls["lastOwnCard"] = border;
			layout.Children.Add(border);
			Grid grid = new Grid();
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			TextBlock textBlock = TextLine("Свой статус", 15.0, false);
			textBlock.FontWeight = FontWeights.SemiBold;
			grid.Children.Add(textBlock);
			lastOwnState = TextLine("", 11.0, true);
			Grid.SetColumn(lastOwnState, 1);
			grid.Children.Add(lastOwnState);
			stackPanel.Children.Add(grid);
			Grid grid2 = new Grid
			{
				Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
			};
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition());
			stackPanel.Children.Add(grid2);
			lastOwnImage = new System.Windows.Controls.Image
			{
				Width = 88.0,
				Height = 88.0,
				Stretch = Stretch.Uniform,
				Clip = new RectangleGeometry(new Rect(0.0, 0.0, 88.0, 88.0), 9.0, 9.0)
			};
			lastOwnArtwork = new Border
			{
				Child = lastOwnImage,
				Width = 88.0,
				Height = 88.0,
				Background = Brush("Raised"),
				CornerRadius = new CornerRadius(9.0),
				Margin = new Thickness(0.0, 0.0, 16.0, 0.0),
				VerticalAlignment = VerticalAlignment.Top,
				Visibility = Visibility.Collapsed
			};
			grid2.Children.Add(lastOwnArtwork);
			StackPanel stackPanel2 = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			Grid.SetColumn(stackPanel2, 1);
			grid2.Children.Add(stackPanel2);
			lastOwnTitle = TextLine("", 18.0, false);
			lastOwnTitle.FontWeight = FontWeights.SemiBold;
			lastOwnTitle.MaxHeight = 50.0;
			lastOwnTitle.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel2.Children.Add(lastOwnTitle);
			lastOwnLine = TextLine("", 12.0, true);
			lastOwnLine.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
			lastOwnLine.MaxHeight = 36.0;
			lastOwnLine.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel2.Children.Add(lastOwnLine);
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
			};
			lastOwnUse = DashboardAction("Показать в Discord", () =>
			{
				Settings settings = Settings.Load();
				if (string.IsNullOrWhiteSpace(settings.OwnTitle) || settings.OwnTitle.Trim().Length < 2)
				{
					SelectTab("Свой статус");
				}
				else
				{
					settings.Own = true;
					settings.Save();
					dashboardPublished = settings;
					Engine.Show();
					Engine.Reload();
					RefreshLive();
				}
			});
			Controls["lastOwnUse"] = lastOwnUse;
			wrapPanel.Children.Add(lastOwnUse);
			wrapPanel.Children.Add(DashboardAction("Редактировать", () =>
			{
				SelectTab("Свой статус");
			}));
			lastOwnMusic = DashboardAction("Вернуться к музыке", () =>
			{
				Settings settings = Settings.Load();
				settings.Own = false;
				settings.Save();
				dashboardPublished = settings;
				Engine.Reload();
				RefreshLive();
			});
			wrapPanel.Children.Add(lastOwnMusic);
			stackPanel.Children.Add(wrapPanel);
		}

		private void UpdateLastOwnCard(Settings saved)
		{
			if (lastOwnTitle != null)
			{
				bool flag = !string.IsNullOrWhiteSpace(saved.OwnTitle) && saved.OwnTitle.Trim().Length >= 2;
				UpdateLastOwnArtwork(flag);
				SetIfChanged(lastOwnTitle, flag ? saved.OwnTitle : UiLanguage.T("Создай свой первый статус"));
				SetIfChanged(lastOwnLine, flag ? saved.OwnLine2 : "Текст, картинка и ссылки — отдельно от музыки.");
				lastOwnLine.Visibility = (string.IsNullOrWhiteSpace(lastOwnLine.Text) ? Visibility.Collapsed : Visibility.Visible);
				TextBlock t = lastOwnState;
				string value;
				if (saved.ShowsOwn)
				{
					value = "Выбран в Discord";
				}
				else
				{
					value = (flag ? "Последний сохранённый" : "Не настроен");
				}
				SetIfChanged(t, value);
				lastOwnUse.Content = (flag ? "Показать в Discord" : "Создать статус");
				lastOwnUse.Visibility = (saved.ShowsOwn ? Visibility.Collapsed : Visibility.Visible);
				lastOwnMusic.Visibility = ((!saved.ShowsOwn) ? Visibility.Collapsed : Visibility.Visible);
			}
		}

		private async void UpdateLastOwnArtwork(bool available)
		{
			string text = "";
			try
			{
				FileInfo fileInfo = new FileInfo(Settings.OwnPicturePath);
				if (available && fileInfo.Exists && fileInfo.Length <= 2097152)
				{
					text = fileInfo.LastWriteTimeUtc.Ticks + ":" + fileInfo.Length;
				}
			}
			catch (IOException)
			{
			}
			if (text == lastOwnImageKey)
			{
				return;
			}
			lastOwnImageKey = text;
			int version = ++lastOwnImageVersion;
			lastOwnImage.Source = null;
			lastOwnArtwork.Visibility = Visibility.Collapsed;
			if (text.Length == 0)
			{
				return;
			}
			try
			{
				BitmapImage source = await Task.Run(() =>
				{
					byte[] array = File.ReadAllBytes(Settings.OwnPicturePath);
					if (array.Length > 2097152)
					{
						throw new InvalidDataException("Status artwork too large");
					}
					if (GifImage.IsGif(array))
					{
						GifImage.Validate(array);
					}
					using (MemoryStream streamSource = new MemoryStream(array))
					{
						BitmapImage bitmapImage = new BitmapImage();
						bitmapImage.BeginInit();
						bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
						bitmapImage.DecodePixelWidth = 176;
						bitmapImage.StreamSource = streamSource;
						bitmapImage.EndInit();
						bitmapImage.Freeze();
						return bitmapImage;
					}
				});
				if (!quitting && version == lastOwnImageVersion)
				{
					lastOwnImage.Source = source;
					lastOwnArtwork.Visibility = Visibility.Visible;
				}
			}
			catch (Exception ex2)
			{
				Log.Write("Saved status artwork unavailable: " + ex2.GetType().Name);
			}
		}

		private void BuildBundleChooser(StackPanel fields)
		{
			TextBlock textBlock = TextLine("Что входит в набор", 13.0, true);
			textBlock.Margin = new Thickness(0.0, 12.0, 0.0, 6.0);
			fields.Children.Add(textBlock);
			WrapPanel wrapPanel = new WrapPanel();
			fields.Children.Add(wrapPanel);
			string[][] array = new string[3][]
			{
				new string[2] { "profile", "Профиль" },
				new string[2] { "preset", "Свой статус" },
				new string[2] { "bundle", "Профиль + статус" }
			};
			foreach (string[] array2 in array)
			{
				string key = array2[0];
				System.Windows.Controls.Button button = ActionButton(array2[1], () =>
				{
					marketBundleKind = key;
					RefreshBundleEditor();
				});
				button.Margin = new Thickness(0.0, 0.0, 6.0, 6.0);
				button.Padding = new Thickness(9.0, 7.0, 9.0, 7.0);
				wrapPanel.Children.Add(button);
				marketKindButtons[key] = button;
			}
			marketStatusFields = new StackPanel
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 12.0)
			};
			fields.Children.Add(marketStatusFields);
			marketStatusFields.Children.Add(TextLine("Выбери из «Моих статусов»", 13.0, true));
			marketStatusChoice = new System.Windows.Controls.ComboBox
			{
				Margin = new Thickness(0.0, 6.0, 0.0, 8.0),
				MinHeight = 38.0
			};
			AutomationProperties.SetName(marketStatusChoice, "Сохранённый свой статус");
			marketStatusChoice.SelectionChanged += delegate
			{
				RefreshBundleEditor();
			};
			marketStatusFields.Children.Add(marketStatusChoice);
			marketStatusFields.Children.Add(TextLine("В набор войдут текст, изображение, таймер и кнопки выбранного статуса. Он не включится при добавлении в библиотеку.", 11.0, true));
		}

		private void ReloadMarketStatusChoices()
		{
			string selected = ((marketStatusChoice.SelectedItem is Preset) ? ((Preset)marketStatusChoice.SelectedItem).Id : null);
			Preset[] array = Library.Data.Presets.Where((Preset p) => !Library.IsLocked(p)).ToArray();
			marketStatusChoice.ItemsSource = array;
			marketStatusChoice.SelectedItem = array.FirstOrDefault((Preset p) => p.Id == selected) ?? array.FirstOrDefault();
			RefreshBundleEditor();
		}

		private void BuildStatusOfferPreview(StackPanel preview)
		{
			offerStatusPreview = new StackPanel
			{
				Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
			};
			preview.Children.Add(offerStatusPreview);
			offerStatusPreview.Children.Add(TextLine("СВОЙ СТАТУС", 11.0, true));
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			offerStatusImage = new System.Windows.Controls.Image
			{
				Width = 72.0,
				Height = 72.0,
				Stretch = Stretch.Uniform,
				Margin = new Thickness(0.0, 0.0, 12.0, 0.0)
			};
			grid.Children.Add(offerStatusImage);
			StackPanel stackPanel = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			Grid.SetColumn(stackPanel, 1);
			grid.Children.Add(stackPanel);
			offerStatusTitle = TextLine("Выбери сохранённый статус", 16.0, false);
			offerStatusTitle.FontWeight = FontWeights.SemiBold;
			stackPanel.Children.Add(offerStatusTitle);
			offerStatusLine = TextLine("", 12.0, true);
			stackPanel.Children.Add(offerStatusLine);
			offerStatusPreview.Children.Add(new Border
			{
				Child = grid,
				Padding = new Thickness(14.0),
				Background = Brush("Workspace"),
				CornerRadius = new CornerRadius(10.0),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0)
			});
		}

		private void RefreshBundleEditor()
		{
			bool flag = marketBundleKind != "preset";
			bool flag2 = marketBundleKind != "profile";
			foreach (KeyValuePair<string, System.Windows.Controls.Button> marketKindButton in marketKindButtons)
			{
				marketKindButton.Value.Background = Brush((marketKindButton.Key == marketBundleKind) ? "StudioChip" : "Raised");
				marketKindButton.Value.BorderBrush = Brush((marketKindButton.Key == marketBundleKind) ? "Signal" : "Line");
			}
			if (marketProfileFields != null)
			{
				marketProfileFields.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
			}
			if (marketStatusFields != null)
			{
				marketStatusFields.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
			}
			if (offerPreviewCard != null)
			{
				offerPreviewCard.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
			}
			if (offerStatusPreview == null)
			{
				return;
			}
			offerStatusPreview.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
			Preset preset = marketStatusChoice.SelectedItem as Preset;
			offerStatusTitle.Text = ((preset == null) ? UiLanguage.T("Сначала сохрани свой статус в «Моих статусах»") : preset.Title);
			offerStatusLine.Text = ((preset == null) ? "Затем вернись сюда и выбери его для набора." : preset.Line2);
			string text = ((preset == null) ? "" : (preset.Id + ":" + Library.Revision));
			if (text != offerStatusImageKey)
			{
				offerStatusImageKey = text;
				ImageBrush imageBrush = null;
				try
				{
					imageBrush = ((preset == null || preset.Picture == null) ? null : (OfferArtwork(Convert.FromBase64String(preset.Picture)) as ImageBrush));
				}
				catch (FormatException)
				{
				}
				offerStatusImage.Source = ((imageBrush == null) ? null : imageBrush.ImageSource);
			}
			offerStatusImage.Visibility = ((offerStatusImage.Source == null) ? Visibility.Collapsed : Visibility.Visible);
		}

		private static string MarketKind(Dictionary<string, object> row)
		{
			string text = NowcastAccountClient.Value(row, "kind");
			if (!(text == "preset") && !(text == "bundle"))
			{
				return "profile";
			}
			return text;
		}

		private static string MarketKindLabel(string kind)
		{
			if (!(kind == "preset"))
			{
				if (!(kind == "bundle"))
				{
					return "Профиль";
				}
				return "Профиль + статус";
			}
			return "Свой статус";
		}

		private void BuildMarketPartChoices()
		{
			marketTakeProfile = new System.Windows.Controls.CheckBox
			{
				Content = "Применить оформление профиля",
				Margin = new Thickness(0.0, 5.0, 0.0, 5.0)
			};
			marketTakeStatus = new System.Windows.Controls.CheckBox
			{
				Content = "Добавить в «Мои статусы»",
				Margin = new Thickness(0.0, 5.0, 0.0, 10.0)
			};
			System.Windows.Controls.CheckBox[] array = new System.Windows.Controls.CheckBox[2] { marketTakeProfile, marketTakeStatus };
			foreach (System.Windows.Controls.CheckBox checkBox in array)
			{
				System.Windows.Controls.CheckBox control = checkBox;
				control.Loaded += delegate
				{
					MoveSwitch(control, false);
				};
				control.Checked += delegate
				{
					MoveSwitch(control, true);
					if (marketApply != null)
					{
						marketApply.IsEnabled = !marketWriting;
					}
				};
				control.Unchecked += delegate
				{
					MoveSwitch(control, true);
					if (marketApply != null)
					{
						marketApply.IsEnabled = !marketWriting && (marketTakeProfile.IsChecked == true || marketTakeStatus.IsChecked == true);
					}
				};
			}
			marketDetail.Children.Add(marketTakeProfile);
			marketDetail.Children.Add(marketTakeStatus);
		}

		private void ConfigureMarketParts(Dictionary<string, object> row)
		{
			string text = MarketKind(row);
			bool flag = row != null;
			bool flag2 = flag && text != "preset";
			bool flag3 = flag && text != "profile";
			if (marketApply != null)
			{
				System.Windows.Controls.Button button = marketApply;
				string content;
				if (text == "profile")
				{
					content = "Применить оформление";
				}
				else
				{
					content = ((text == "preset") ? "Сохранить статус" : "Добавить выбранное");
				}
				button.Content = content;
			}
			marketTakeProfile.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
			marketTakeProfile.IsChecked = flag2;
			marketTakeStatus.Visibility = ((!flag3) ? Visibility.Collapsed : Visibility.Visible);
			marketTakeStatus.IsChecked = flag3;
		}

		private async Task<bool> SaveMarketStatus(Dictionary<string, object> row)
		{
			Preset preset = await PrepareMarketStatus(row);
			if (Library.Data.Presets.Exists((Preset p) => p.Id == preset.Id))
			{
				return false;
			}
			Library.Save(preset);
			RefreshPresets();
			return true;
		}

		private async Task<Preset> PrepareMarketStatus(Dictionary<string, object> row)
		{
			string text = NowcastAccountClient.Value(row, "id");
			string localId = "market-" + text;
			Preset preset = Library.Data.Presets.FirstOrDefault((Preset p) => p.Id == localId);
			if (preset != null)
			{
				return preset;
			}
			if (Library.Data.Presets.Count >= Library.Limit)
			{
				throw new IOException("В «Моих статусах» нет свободного места. Освободи место и повтори добавление.");
			}
			object value;
			if (!row.TryGetValue("preset", out value) || !(value is Dictionary<string, object>))
			{
				throw new IOException("В этом наборе нет своего статуса.");
			}
			JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
			Preset preset2 = javaScriptSerializer.Deserialize<Preset>(javaScriptSerializer.Serialize(value));
			preset2.Id = localId;
			preset2.Picture = null;
			if (row.TryGetValue("has_preset_picture", out value) && object.Equals(value, true))
			{
				byte[] array = await NowcastAccountClient.MarketArtwork(text, "preset_picture");
				if (array == null)
				{
					throw new IOException("Не удалось получить изображение статуса.");
				}
				preset2.Picture = Convert.ToBase64String(array);
			}
			preset2.Validate();
			return preset2;
		}

		private async Task SetOfferBannerPlayback(byte[] bytes)
		{
			offerBannerPlayback.Set(null);
			if (bytes == null || !GifImage.IsGif(bytes))
			{
				return;
			}
			try
			{
				List<DiscordBannerMotion.Frame> value = await Task.Run(() => CatalogBannerPlayer.Decode(bytes));
				if (!quitting && bytes == marketBannerUpload)
				{
					offerBannerPlayback.Set(value);
				}
			}
			catch (Exception ex)
			{
				Notify(ex.Message, true);
			}
		}

		private void OpenMarketOffer()
		{
			if (accountProfile == null)
			{
				ChangeAccountSession();
				return;
			}
			ReloadMarketStatusChoices();
			marketOfferOpen = true;
			RenderMarketLayout(false);
			RepaintMarketOffer();
			((ScrollViewer)Controls["scroll"]).ScrollToTop();
			marketNameInput.Focus();
		}

		private void CloseMarketOffer()
		{
			marketOfferOpen = false;
			RenderMarketLayout(accountProfile == null);
			((ScrollViewer)Controls["scroll"]).ScrollToTop();
		}

		private void BuildMarketOfferEditor(StackPanel page)
		{
			marketOfferButton = ActionButton("Создать набор", OpenMarketOffer, true);
			marketToolbar.Children.Insert(0, marketOfferButton);
			StackPanel stackPanel = new StackPanel();
			marketOffer = new Border
			{
				Child = stackPanel,
				Padding = new Thickness(20.0),
				CornerRadius = new CornerRadius(14.0),
				Background = Brush("Surface"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				MaxWidth = 1040.0,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
				Margin = new Thickness(0.0, 0.0, 0.0, 16.0)
			};
			page.Children.Add(marketOffer);
			System.Windows.Controls.Button button = DashboardAction("← Назад к каталогу", CloseMarketOffer);
			button.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			stackPanel.Children.Add(button);
			TextBlock textBlock = TextLine("Новый набор", 24.0, false);
			textBlock.FontWeight = FontWeights.SemiBold;
			textBlock.Margin = new Thickness(0.0, 12.0, 0.0, 5.0);
			stackPanel.Children.Add(textBlock);
			TextBlock textBlock2 = TextLine("Собери оформление и посмотри, как оно будет выглядеть. После отправки набор проверит модератор.", 13.0, true);
			textBlock2.Margin = new Thickness(0.0, 0.0, 0.0, 22.0);
			stackPanel.Children.Add(textBlock2);
			BuildMarketQuotaHint(stackPanel);
			Grid layout = new Grid();
			layout.ColumnDefinitions.Add(new ColumnDefinition());
			layout.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(28.0)
			});
			layout.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(1.35, GridUnitType.Star)
			});
			layout.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			layout.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			stackPanel.Children.Add(layout);
			marketSubmitFields = new StackPanel();
			layout.Children.Add(marketSubmitFields);
			marketNameInput = ProfileInput(marketSubmitFields, "Название набора", 60);
			marketNameInput.ToolTip = "Например: Ночной город";
			BuildBundleChooser(marketSubmitFields);
			marketProfileFields = new StackPanel();
			marketSubmitFields.Children.Add(marketProfileFields);
			marketDescriptionInput = ProfileInput(marketProfileFields, "Описание профиля", 190);
			marketDescriptionInput.AcceptsReturn = true;
			marketDescriptionInput.TextWrapping = TextWrapping.Wrap;
			marketDescriptionInput.MinHeight = 80.0;
			marketProfileFields.Children.Add(TextLine("Необязательно · до 190 символов", 11.0, true));
			StackPanel stackPanel2 = new StackPanel();
			marketAccent = ProfileInput(stackPanel2, "Цвет профиля", 7);
			marketAccent.Text = "#3D394C";
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			grid.Children.Add(stackPanel2);
			System.Windows.Controls.Button button2 = BuildProfilePalette(marketAccent, "#3D394C");
			button2.VerticalAlignment = VerticalAlignment.Bottom;
			button2.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
			Grid.SetColumn(button2, 1);
			grid.Children.Add(button2);
			marketProfileFields.Children.Add(grid);
			Grid grid2 = new Grid
			{
				Margin = new Thickness(0.0, 18.0, 0.0, 8.0)
			};
			grid2.ColumnDefinitions.Add(new ColumnDefinition());
			grid2.ColumnDefinitions.Add(new ColumnDefinition());
			Border border = BuildOfferAttachment("Аватар", false, out marketAvatarName);
			Border element = BuildOfferAttachment("Баннер", true, out marketBannerName);
			border.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			Grid.SetColumn(element, 1);
			grid2.Children.Add(border);
			grid2.Children.Add(element);
			marketProfileFields.Children.Add(grid2);
			System.Windows.Controls.Button button3 = DashboardAction("Убрать изображения", ClearMarketArt);
			button3.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			marketProfileFields.Children.Add(button3);
			marketProfileFields.Children.Add(TextLine("Свои изображения · необязательно · суммарно до 1,9 МБ", 11.0, true));
			StackPanel preview = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Top
			};
			TextBlock textBlock3 = TextLine("ПРЕДПРОСМОТР", 11.0, true);
			textBlock3.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
			preview.Children.Add(textBlock3);
			offerPreviewTitle = TextLine("Твой новый набор", 17.0, false);
			offerPreviewTitle.FontWeight = FontWeights.SemiBold;
			offerPreviewTitle.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
			preview.Children.Add(offerPreviewTitle);
			StackPanel stackPanel3 = new StackPanel();
			offerPreviewCard = new Border
			{
				MaxWidth = 340.0,
				Child = stackPanel3,
				CornerRadius = new CornerRadius(12.0),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0)
			};
			preview.Children.Add(offerPreviewCard);
			BuildStatusOfferPreview(preview);
			offerPreviewBanner = new Border
			{
				Height = 112.0,
				CornerRadius = new CornerRadius(11.0, 11.0, 0.0, 0.0)
			};
			stackPanel3.Children.Add(offerPreviewBanner);
			offerBannerPlayback = new CatalogBannerPlayer(offerPreviewBanner);
			StackPanel stackPanel4 = new StackPanel
			{
				Margin = new Thickness(16.0, -24.0, 16.0, 16.0)
			};
			stackPanel3.Children.Add(stackPanel4);
			offerPreviewInitial = new TextBlock
			{
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				FontSize = 20.0
			};
			offerPreviewAvatar = new Border
			{
				Width = 58.0,
				Height = 58.0,
				CornerRadius = new CornerRadius(29.0),
				BorderThickness = new Thickness(3.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				Child = offerPreviewInitial,
				Margin = new Thickness(0.0, 0.0, 0.0, 9.0)
			};
			stackPanel4.Children.Add(offerPreviewAvatar);
			offerPreviewName = TextLine("Твой профиль", 18.0, false);
			offerPreviewName.FontWeight = FontWeights.SemiBold;
			stackPanel4.Children.Add(offerPreviewName);
			offerPreviewBio = TextLine("", 13.0, true);
			offerPreviewBio.Margin = new Thickness(0.0, 7.0, 0.0, 0.0);
			stackPanel4.Children.Add(offerPreviewBio);
			TextBlock textBlock4 = TextLine("Примерка на твоём профиле Nowcast. Без выбранного аватара набор сохранит аватар того, кто его применит.", 11.0, true);
			textBlock4.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
			preview.Children.Add(textBlock4);
			layout.Children.Add(preview);
			Action reflow = () =>
			{
				bool flag = marketOffer.ActualWidth >= 790.0;
				layout.ColumnDefinitions[1].Width = new GridLength(flag ? 28 : 0);
				layout.ColumnDefinitions[2].Width = (flag ? new GridLength(1.35, GridUnitType.Star) : new GridLength(0.0));
				Grid.SetColumn(preview, flag ? 2 : 0);
				Grid.SetRow(preview, 0);
				Grid.SetRow(marketSubmitFields, (!flag) ? 1 : 0);
				preview.Margin = new Thickness(0.0, 0.0, 0.0, (!flag) ? 20 : 0);
				preview.MaxWidth = double.PositiveInfinity;
				preview.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
			};
			marketOffer.SizeChanged += delegate
			{
				reflow();
			};
			reflow();
			StackPanel stackPanel5 = new StackPanel
			{
				Margin = new Thickness(0.0, 22.0, 0.0, 0.0)
			};
			stackPanel5.Children.Add(new Border
			{
				Height = 1.0,
				Background = Brush("Line"),
				Margin = new Thickness(0.0, 0.0, 0.0, 16.0)
			});
			marketOfferFeedback = TextLine("", 12.0, true);
			marketOfferFeedback.Visibility = Visibility.Collapsed;
			marketOfferFeedback.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(237, 127, 136));
			marketOfferFeedback.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
			stackPanel5.Children.Add(marketOfferFeedback);
			marketSubmit = ActionButton("Опубликовать набор", SubmitMarketSet, true);
			marketSubmit.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			stackPanel5.Children.Add(marketSubmit);
			TextBlock textBlock5 = TextLine("Набор появится в каталоге после одобрения. Отправка не меняет твой профиль.", 11.0, true);
			textBlock5.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			stackPanel5.Children.Add(textBlock5);
			stackPanel.Children.Add(stackPanel5);
			marketNameInput.TextChanged += delegate
			{
				RepaintMarketOffer();
			};
			marketDescriptionInput.TextChanged += delegate
			{
				RepaintMarketOffer();
			};
			marketAccent.TextChanged += delegate
			{
				RepaintMarketOffer();
			};
			ClearMarketArt();
			RefreshBundleEditor();
		}

		private Border BuildOfferAttachment(string title, bool banner, out TextBlock filename)
		{
			StackPanel stackPanel = new StackPanel();
			stackPanel.Children.Add(TextLine(title, 13.0, false));
			System.Windows.Controls.Button button = DashboardAction("Выбрать файл…", () =>
			{
				ChooseMarketArt(banner);
			});
			button.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			button.Margin = new Thickness(0.0, 7.0, 0.0, 6.0);
			stackPanel.Children.Add(button);
			filename = TextLine("Файл не выбран", 11.0, true);
			filename.TextWrapping = TextWrapping.NoWrap;
			filename.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel.Children.Add(filename);
			return new Border
			{
				Child = stackPanel,
				Padding = new Thickness(12.0),
				CornerRadius = new CornerRadius(9.0),
				Background = Brush("Workspace"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0)
			};
		}

		private static System.Windows.Media.Brush OfferArtwork(byte[] bytes)
		{
			if (bytes == null)
			{
				return null;
			}
			try
			{
				using (MemoryStream streamSource = new MemoryStream(bytes))
				{
					BitmapImage bitmapImage = new BitmapImage();
					bitmapImage.BeginInit();
					bitmapImage.DecodePixelWidth = 640;
					bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
					bitmapImage.StreamSource = streamSource;
					bitmapImage.EndInit();
					bitmapImage.Freeze();
					return new ImageBrush(bitmapImage)
					{
						Stretch = Stretch.UniformToFill
					};
				}
			}
			catch (Exception)
			{
				return null;
			}
		}

		private void RepaintMarketOffer()
		{
			if (offerPreviewCard != null)
			{
				if (marketOfferFeedback != null && ProfileAccent.IsMatch(marketAccent.Text) && !string.IsNullOrWhiteSpace(marketNameInput.Text))
				{
					marketOfferFeedback.Text = "";
					marketOfferFeedback.Visibility = Visibility.Collapsed;
				}
				SolidColorBrush solidColorBrush = PaintProfile(ProfileColor(marketAccent.Text, "#3D394C"), offerPreviewName, offerPreviewBio);
				offerPreviewCard.Background = solidColorBrush;
				offerPreviewBanner.Background = offerBannerBrush ?? ((accountBannerImage == null) ? Brush("Raised") : new ImageBrush(accountBannerImage)
				{
					Stretch = Stretch.UniformToFill
				});
				offerPreviewAvatar.BorderBrush = solidColorBrush;
				offerPreviewAvatar.Background = offerAvatarBrush ?? ((accountAvatar == null) ? Brush("Raised") : accountAvatar.Background);
				string text = DisplayMediaText(NowcastAccountClient.Value(accountProfile, "display_name"), "Твой профиль");
				offerPreviewName.Text = text;
				offerPreviewInitial.Text = StringInfo.GetNextTextElement(text).ToUpperInvariant();
				offerPreviewInitial.Visibility = ((offerPreviewAvatar.Background is ImageBrush) ? Visibility.Collapsed : Visibility.Visible);
				offerPreviewTitle.Text = (string.IsNullOrWhiteSpace(marketNameInput.Text) ? "Твой новый набор" : marketNameInput.Text.Trim());
				offerPreviewBio.Text = marketDescriptionInput.Text;
				offerPreviewBio.Visibility = (string.IsNullOrWhiteSpace(offerPreviewBio.Text) ? Visibility.Collapsed : Visibility.Visible);
			}
		}

		private void BuildMarketPage()
		{
			StackPanel stackPanel = Page("Каталог");
			marketToolbar = new WrapPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 7.0)
			};
			stackPanel.Children.Add(marketToolbar);
			marketToolbar.Children.Add(marketLogin = ActionButton("Войти", ChangeAccountSession, true));
			marketLogin.MinWidth = 104.0;
			marketToolbar.Children.Add(marketReload = ActionButton("Обновить", OpenMarketPage));
			marketModeration = ActionButton("Модерация ↗", () =>
			{
				Open("https://accounts.discord-nowcast.ru/accounts/admin");
			});
			marketToolbar.Children.Add(marketModeration);
			marketToolbar.Children.Add(marketPrev = DashboardAction("← Предыдущие", () =>
			{
				if (!marketLoading && marketPage > 1)
				{
					marketPage--;
					OpenMarketPage();
				}
			}));
			marketToolbar.Children.Add(marketNext = DashboardAction("Следующие →", () =>
			{
				if (!marketLoading && marketHasMore)
				{
					marketPage++;
					OpenMarketPage();
				}
			}));
			marketStatus = TextLine("", 13.0, true);
			Style style = new Style(typeof(TextBlock), marketStatus.Style);
			DataTrigger dataTrigger = new DataTrigger
			{
				Binding = new System.Windows.Data.Binding("Text")
				{
					RelativeSource = RelativeSource.Self
				},
				Value = ""
			};
			dataTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
			style.Triggers.Add(dataTrigger);
			marketStatus.Style = style;
			AutomationProperties.SetLiveSetting(marketStatus, AutomationLiveSetting.Polite);
			stackPanel.Children.Add(marketStatus);
			stackPanel.Children.Add(marketEmpty = BuildMarketEmptyState());
			marketFilters = BuildCatalogFilters();
			stackPanel.Children.Insert(stackPanel.Children.IndexOf(marketStatus), marketFilters);
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 8.0, 0.0, 14.0)
			};
			Grid grid2 = grid;
			marketGallery = grid;
			Grid grid3 = grid2;
			stackPanel.Children.Add(grid3);
			marketList = new System.Windows.Controls.ListBox
			{
				Background = Brush("Surface"),
				Foreground = Brush("Ink"),
				BorderBrush = Brush("Line"),
				MinHeight = 68.0,
				VerticalAlignment = VerticalAlignment.Top
			};
			Style style2 = new Style(typeof(ListBoxItem));
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.HorizontalContentAlignmentProperty, System.Windows.HorizontalAlignment.Stretch));
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.PaddingProperty, new Thickness(6.0)));
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.TemplateProperty, FindResource("MarketListItem")));
			marketList.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)));
			ScrollViewer.SetHorizontalScrollBarVisibility(marketList, ScrollBarVisibility.Disabled);
			ScrollViewer.SetVerticalScrollBarVisibility(marketList, ScrollBarVisibility.Disabled);
			marketList.BorderThickness = new Thickness(0.0);
			marketList.Background = System.Windows.Media.Brushes.Transparent;
			marketList.ItemContainerStyle = style2;
			AutomationProperties.SetName(marketList, "Опубликованные наборы");
			EnablePageWheelForCatalog(marketList);
			marketList.SelectionChanged += delegate
			{
				ListBoxItem listBoxItem = marketList.SelectedItem as ListBoxItem;
				SelectMarketSet((listBoxItem == null) ? null : (listBoxItem.Tag as Dictionary<string, object>));
			};
			Grid.SetIsSharedSizeScope(marketList, true);
			grid3.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			grid3.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			grid3.Children.Add(marketList);
			marketDetail = new StackPanel();
			marketDetail.Margin = new Thickness(0.0, 4.0, 0.0, 10.0);
			Grid.SetRow(marketDetail, 1);
			grid3.Children.Add(marketDetail);
			marketSelectionTitle = TextLine("", 18.0, false);
			marketSelectionTitle.FontWeight = FontWeights.SemiBold;
			marketDetail.Children.Add(marketSelectionTitle);
			BuildMarketPartChoices();
			marketApply = ActionButton("Добавить выбранное", ApplyMarketSet, true);
			marketApply.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			marketDetail.Children.Add(marketApply);
			marketApply.MinWidth = 160.0;
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
			};
			marketReport = ActionButton("Пожаловаться", () =>
			{
				ReviewSelected(false);
			});
			marketRemove = ActionButton("Снять с публикации", () =>
			{
				ReviewSelected(true);
			});
			wrapPanel.Children.Add(marketReport);
			wrapPanel.Children.Add(marketRemove);
			marketDetail.Children.Add(wrapPanel);
			BuildMarketOfferEditor(stackPanel);
			marketMine = new StackPanel
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
			};
			stackPanel.Children.Add(marketMine);
			System.Windows.Controls.Button[] array = new System.Windows.Controls.Button[6] { marketOfferButton, marketReload, marketModeration, marketApply, marketReport, marketRemove };
			foreach (System.Windows.Controls.Button obj in array)
			{
				obj.MinHeight = 38.0;
				obj.Padding = new Thickness(15.0, 6.0, 15.0, 6.0);
				obj.FontWeight = FontWeights.SemiBold;
				obj.Template = (ControlTemplate)FindResource("MarketActionTemplate");
			}
			ClearMarketArt();
			UpdateMarketAccount();
		}

		private Border BuildMarketEmptyState()
		{
			Grid card = new Grid
			{
				Margin = new Thickness(21.0, 20.0, 20.0, 20.0)
			};
			card.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(1.0, GridUnitType.Star)
			});
			card.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			StackPanel stackPanel = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			card.Children.Add(stackPanel);
			TextBlock textBlock = (marketEmptyHeading = TextLine("Пока нет наборов", 24.0, false));
			textBlock.FontWeight = FontWeights.SemiBold;
			stackPanel.Children.Add(textBlock);
			marketEmptyHint = TextLine("", 14.0, true);
			marketEmptyHint.Margin = new Thickness(0.0, 6.0, 12.0, 13.0);
			stackPanel.Children.Add(marketEmptyHint);
			marketEmptyActions = new WrapPanel();
			stackPanel.Children.Add(marketEmptyActions);
			marketEmptyOffer = ActionButton("Предложить набор", () =>
			{
				OpenMarketOffer();
			}, true);
			marketEmptyActions.Children.Add(marketEmptyOffer);
			Grid illustration = BuildMarketEmptyIllustration();
			Grid.SetColumn(illustration, 1);
			card.Children.Add(illustration);
			card.SizeChanged += delegate
			{
				Visibility visibility = ((!(card.ActualWidth >= 455.0)) ? Visibility.Collapsed : Visibility.Visible);
				if (illustration.Visibility != visibility)
				{
					illustration.Visibility = visibility;
				}
			};
			return new Border
			{
				Background = Brush("Surface"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(13.0),
				Child = card,
				Margin = new Thickness(0.0, 0.0, 0.0, 14.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left
			};
		}

		private Grid BuildMarketEmptyIllustration()
		{
			Grid grid = new Grid
			{
				Width = 216.0,
				Height = 122.0,
				Margin = new Thickness(20.0, 0.0, 0.0, 0.0),
				IsHitTestVisible = false
			};
			Border element = new Border
			{
				Width = 145.0,
				Height = 78.0,
				CornerRadius = new CornerRadius(9.0),
				Background = Brush("Workspace"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(0.0, 5.0, 6.0, 0.0)
			};
			grid.Children.Add(element);
			Grid grid2 = new Grid();
			grid.Children.Add(new Border
			{
				Width = 162.0,
				Height = 94.0,
				CornerRadius = new CornerRadius(9.0),
				Background = Brush("Raised"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				Child = grid2,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Bottom,
				Margin = new Thickness(3.0, 0.0, 0.0, 4.0)
			});
			System.Windows.Media.Color startColor = System.Windows.Media.Color.FromRgb(71, 67, 92);
			System.Windows.Media.Color endColor = System.Windows.Media.Color.FromRgb(47, 72, 70);
			grid2.Children.Add(new Border
			{
				Height = 36.0,
				VerticalAlignment = VerticalAlignment.Top,
				Background = new LinearGradientBrush(startColor, endColor, 0.0),
				CornerRadius = new CornerRadius(8.0, 8.0, 0.0, 0.0)
			});
			grid2.Children.Add(new Border
			{
				Width = 32.0,
				Height = 32.0,
				CornerRadius = new CornerRadius(16.0),
				Background = Brush("Workspace"),
				BorderBrush = Brush("Raised"),
				BorderThickness = new Thickness(2.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(9.0, 21.0, 0.0, 0.0),
				Child = UiIcons.Create("Профиль", Brush("Muted"), 15.0)
			});
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(11.0, 56.0, 0.0, 0.0)
			};
			int[] array = new int[2] { 77, 49 };
			foreach (int num in array)
			{
				stackPanel.Children.Add(new Border
				{
					Width = num,
					Height = 4.0,
					CornerRadius = new CornerRadius(2.0),
					Background = Brush("Line"),
					HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
					Margin = new Thickness(0.0, 0.0, 0.0, 5.0)
				});
			}
			grid2.Children.Add(stackPanel);
			return grid;
		}

		private void RenderMarketLayout(bool guest)
		{
			bool flag = marketList.Items.Count > 0;
			bool flag2 = marketLoaded && !flag;
			if (guest)
			{
				marketOfferOpen = false;
			}
			bool flag3 = !guest && marketOfferOpen;
			marketMine.Visibility = (flag3 ? Visibility.Collapsed : Visibility.Visible);
			marketGallery.Visibility = ((!flag || flag3) ? Visibility.Collapsed : Visibility.Visible);
			marketEmpty.Visibility = ((!flag2 || flag3) ? Visibility.Collapsed : Visibility.Visible);
			marketOffer.Visibility = ((!flag3) ? Visibility.Collapsed : Visibility.Visible);
			marketOfferButton.Visibility = ((guest || flag2) ? Visibility.Collapsed : Visibility.Visible);
			marketEmptyOffer.Visibility = (guest ? Visibility.Collapsed : Visibility.Visible);
			marketEmptyHint.Text = (guest ? "Войди, чтобы опубликовать первый набор." : "Опубликуй первый набор в каталоге.");
			marketFilters.Visibility = (flag3 ? Visibility.Collapsed : Visibility.Visible);
			bool flag4 = catalogKind.Length > 0 || catalogQuery.Length > 0;
			marketEmptyHeading.Text = (flag4 ? "Ничего не найдено" : "Пока нет наборов");
			if (flag4)
			{
				marketEmptyHint.Text = "Попробуй другой запрос или выбери все типы.";
			}
			WrapPanel wrapPanel = (flag2 ? marketEmptyActions : marketToolbar);
			if (marketLogin.Parent != wrapPanel)
			{
				((System.Windows.Controls.Panel)marketLogin.Parent).Children.Remove(marketLogin);
				wrapPanel.Children.Insert(0, marketLogin);
			}
			marketLogin.Visibility = ((!guest) ? Visibility.Collapsed : Visibility.Visible);
			bool flag5 = !marketLoading;
			marketPrev.Visibility = ((marketPage <= 1) ? Visibility.Collapsed : Visibility.Visible);
			marketNext.Visibility = ((!marketHasMore) ? Visibility.Collapsed : Visibility.Visible);
			System.Windows.Controls.Button button = marketPrev;
			bool isEnabled = (marketNext.IsEnabled = flag5);
			button.IsEnabled = isEnabled;
			marketReload.Visibility = ((!flag5) ? Visibility.Collapsed : Visibility.Visible);
			marketToolbar.Visibility = ((flag3 || (!flag5 && flag2)) ? Visibility.Collapsed : Visibility.Visible);
		}

		private void EnablePageWheelForCatalog(System.Windows.Controls.ListBox list)
		{
			list.PreviewMouseWheel += (object sender, MouseWheelEventArgs e) =>
			{
				ScrollViewer scrollViewer = Controls["scroll"] as ScrollViewer;
				if (scrollViewer != null && ScrollPageWheel(scrollViewer, e.Delta))
				{
					e.Handled = true;
				}
			};
		}

		private void UpdateMarketAccount()
		{
			if (marketApply == null)
			{
				return;
			}
			bool flag = accountProfile == null;
			RenderMarketLayout(flag);
			string text = NowcastAccountClient.Value(accountProfile, "role");
			bool flag2 = !flag && (text == "admin" || text == "moderator");
			marketModeration.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
			marketRemove.Visibility = ((!flag2 || marketSet == null) ? Visibility.Collapsed : Visibility.Visible);
			marketReport.Visibility = ((flag || marketSet == null || !(NowcastAccountClient.Value(accountProfile, "id") != NowcastAccountClient.Value(marketSet, "author_id"))) ? Visibility.Collapsed : Visibility.Visible);
			System.Windows.Controls.Button button = marketReport;
			bool isEnabled = (marketRemove.IsEnabled = !marketWriting);
			button.IsEnabled = isEnabled;
			marketLogin.IsEnabled = accountOperation == null;
			marketTakeProfile.IsEnabled = !flag;
			if (flag)
			{
				marketTakeProfile.IsChecked = false;
			}
			marketApply.Visibility = ((marketSet == null || (flag && !(MarketKind(marketSet) != "profile"))) ? Visibility.Collapsed : Visibility.Visible);
			marketApply.IsEnabled = !marketWriting && (marketTakeProfile.IsChecked == true || marketTakeStatus.IsChecked == true);
			marketList.IsEnabled = !marketWriting;
			marketSubmitFields.IsEnabled = !flag && !marketWriting;
			RepaintMarketOffer();
			marketSubmit.IsEnabled = !flag && !marketWriting && !MarketQuotaFull;
			string text2 = NowcastAccountClient.Value(accountProfile, "id");
			if (marketAccountKey == text2)
			{
				return;
			}
			marketQuotaLimit = (marketQuotaUsed = null);
			PaintMarketQuota();
			marketAccountKey = text2;
			marketMine.Children.Clear();
			if (marketNameInput != null)
			{
				marketNameInput.Clear();
				marketDescriptionInput.Clear();
				ClearMarketArt();
			}
			marketOfferOpen = false;
			marketLoaded = false;
			if (section == "Каталог")
			{
				SelectMarketSet(marketSet);
				if (marketLoading)
				{
					marketReloadRequested = true;
				}
				else
				{
					OpenMarketPage();
				}
			}
		}

		private async void ReviewSelected(bool remove)
		{
			if (marketWriting || accountProfile == null || marketSet == null)
			{
				return;
			}
			string listingId = NowcastAccountClient.Value(marketSet, "id");
			string owner = NowcastAccountClient.Value(accountProfile, "id");
			string text = (remove ? "Снять с публикации" : "Пожаловаться на набор");
			Window dialog = new Window
			{
				Owner = this,
				Title = text,
				Width = 420.0,
				SizeToContent = SizeToContent.Height,
				ResizeMode = ResizeMode.NoResize,
				WindowStartupLocation = WindowStartupLocation.CenterOwner,
				Background = Brush("Surface"),
				Foreground = Brush("Ink"),
				Resources = Resources
			};
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(22.0)
			};
			stackPanel.Children.Add(TextLine(NowcastAccountClient.Value(marketSet, "title"), 19.0, false));
			stackPanel.Children.Add(TextLine(remove ? "Укажи причину снятия с публикации." : "Опиши причину жалобы. Можно отправить три жалобы за 24 часа.", 14.0, true));
			System.Windows.Controls.TextBox reason = new System.Windows.Controls.TextBox
			{
				MaxLength = 240,
				Height = 72.0,
				AcceptsReturn = true,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0.0, 12.0, 0.0, 14.0)
			};
			AutomationProperties.SetName(reason, "Причина");
			stackPanel.Children.Add(reason);
			WrapPanel wrapPanel = new WrapPanel
			{
				HorizontalAlignment = System.Windows.HorizontalAlignment.Right
			};
			wrapPanel.Children.Add(ActionButton("Отмена", () =>
			{
				dialog.DialogResult = false;
			}));
			System.Windows.Controls.Button send = ActionButton(remove ? "Снять набор" : "Отправить жалобу", () =>
			{
				dialog.DialogResult = true;
			}, true);
			send.IsEnabled = false;
			reason.TextChanged += delegate
			{
				send.IsEnabled = reason.Text.Trim().Length >= (remove ? 1 : 5);
			};
			wrapPanel.Children.Add(send);
			stackPanel.Children.Add(wrapPanel);
			dialog.Content = stackPanel;
			if (dialog.ShowDialog() != true || owner != NowcastAccountClient.Value(accountProfile, "id"))
			{
				return;
			}
			marketWriting = true;
			UpdateMarketAccount();
			try
			{
				await accountClient.ModerateOrReport(listingId, remove, reason.Text.Trim(), CancellationToken.None);
				if (!(owner != NowcastAccountClient.Value(accountProfile, "id")))
				{
					Notify(remove ? "Набор снят с публикации." : "Жалоба отправлена модератору.");
					if (remove)
					{
						marketPage = 1;
						OpenMarketPage();
					}
				}
			}
			catch (Exception ex)
			{
				Notify(ex.GetBaseException().Message, true);
			}
			finally
			{
				marketWriting = false;
				UpdateMarketAccount();
			}
		}

		private async void OpenMarketPage()
		{
			if (marketLoading || Program.Offline)
			{
				return;
			}
			marketLoading = true;
			marketReload.IsEnabled = false;
			marketStatus.Text = "Загрузка каталога…";
			RenderMarketLayout(accountProfile == null);
			string owner = marketAccountKey ?? "";
			try
			{
				Dictionary<string, object> data = await accountClient.MarketCatalog(owner.Length > 0, CancellationToken.None, marketPage, catalogKind, catalogQuery);
				if (quitting || marketReloadRequested || owner != marketAccountKey)
				{
					return;
				}
				string text = NowcastAccountClient.Value(marketSet, "id");
				marketList.Items.Clear();
				foreach (Dictionary<string, object> item in MarketRows(data, "listings"))
				{
					ListBoxItem listBoxItem = BuildCatalogTile(item);
					marketList.Items.Add(listBoxItem);
					if (text == NowcastAccountClient.Value(item, "id"))
					{
						marketList.SelectedItem = listBoxItem;
					}
				}
				if (marketList.SelectedIndex < 0 && marketList.Items.Count > 0)
				{
					marketList.SelectedIndex = 0;
				}
				marketHasMore = HasMore(data);
				marketLoaded = true;
				marketStatus.Text = "";
				RenderMarketMine(data);
			}
			catch (UnauthorizedAccessException)
			{
				if (!(owner != marketAccountKey))
				{
					accountProfile = null;
					RenderAccountDock();
					marketStatus.Text = "Сессия истекла. Войди заново.";
				}
			}
			catch (Exception ex2)
			{
				Log.Write("Catalog load: " + ex2.GetType().Name);
				marketStatus.Text = "Не удалось загрузить каталог. Нажми «Обновить».";
			}
			finally
			{
				marketLoading = false;
				marketReload.IsEnabled = true;
				RenderMarketLayout(accountProfile == null);
				if (marketReloadRequested && !quitting)
				{
					marketReloadRequested = false;
					OpenMarketPage();
				}
			}
		}

		private static IEnumerable<Dictionary<string, object>> MarketRows(Dictionary<string, object> data, string key)
		{
			object value;
			IEnumerable enumerable = ((data != null && data.TryGetValue(key, out value)) ? (value as IEnumerable) : null);
			if (enumerable == null)
			{
				yield break;
			}
			foreach (object item in enumerable)
			{
				Dictionary<string, object> dictionary = item as Dictionary<string, object>;
				if (dictionary != null)
				{
					yield return dictionary;
				}
			}
		}

		private void RenderMarketMine(Dictionary<string, object> data)
		{
			ReadMarketQuota(data);
			marketMine.Children.Clear();
			if (accountProfile == null)
			{
				return;
			}
			foreach (Dictionary<string, object> item in MarketRows(data, "mine"))
			{
				if (marketMine.Children.Count == 0)
				{
					SectionHeading(marketMine, "Мои заявки");
				}
				string text;
				switch (NowcastAccountClient.Value(item, "state"))
				{
				default:
					text = "Снят с публикации";
					break;
				case "rejected":
					text = "Отклонён";
					break;
				case "published":
					text = "Опубликован";
					break;
				case "pending":
					text = "На проверке";
					break;
				}
				string text2 = text;
				string text3 = NowcastAccountClient.Value(item, "decision_note");
				marketMine.Children.Add(TextLine(NowcastAccountClient.Value(item, "title") + " · " + text2 + ((text3.Length > 0) ? (" · " + text3) : ""), 13.0, true));
			}
		}

		private void SelectMarketSet(Dictionary<string, object> set)
		{
			marketSet = set;
			marketDetail.Visibility = ((set == null) ? Visibility.Collapsed : Visibility.Visible);
			marketSelectionTitle.Text = NowcastAccountClient.Value(set, "title");
			ConfigureMarketParts(set);
			UpdateMarketAccount();
		}

		private async Task<List<DiscordBannerMotion.Frame>> LoadCatalogBanner(string id, string slot = "banner", bool owner = false)
		{
			int num = 2;
			try
			{
				byte[] array = ((!owner) ? (await NowcastAccountClient.MarketArtwork(id, slot)) : (await accountClient.OwnerArtwork(id, slot)));
				byte[] data = array;
				if (data == null)
				{
					return null;
				}
				return await Task.Run(() => CatalogBannerPlayer.Decode(data, 1200000));
			}
			catch (Exception ex)
			{
				Log.Write("Catalog banner: " + ex.Message);
				return null;
			}
		}

		private async Task<BitmapImage> LoadMarketArtwork(string id, string slot, int width, bool owner = false)
		{
			int num = 1;
			try
			{
				byte[] array = ((!owner) ? (await NowcastAccountClient.MarketArtwork(id, slot)) : (await accountClient.OwnerArtwork(id, slot)));
				byte[] array2 = array;
				if (array2 == null)
				{
					return null;
				}
				using (MemoryStream streamSource = new MemoryStream(array2))
				{
					BitmapImage bitmapImage = new BitmapImage();
					bitmapImage.BeginInit();
					bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
					bitmapImage.DecodePixelWidth = width;
					bitmapImage.StreamSource = streamSource;
					bitmapImage.EndInit();
					bitmapImage.Freeze();
					return bitmapImage;
				}
			}
			catch (Exception ex)
			{
				Log.Write("Catalog artwork: " + ex.GetType().Name);
				return null;
			}
		}

		private async void ApplyMarketSet()
		{
			Dictionary<string, object> chosen = marketSet;
			string id = NowcastAccountClient.Value(chosen, "id");
			if (marketWriting || accountOperation != null || id.Length == 0)
			{
				return;
			}
			string text = MarketKind(chosen);
			bool takeProfile = accountProfile != null && text != "preset" && marketTakeProfile.IsChecked == true;
			bool takeStatus = text != "profile" && marketTakeStatus.IsChecked == true;
			if (!takeProfile && !takeStatus)
			{
				marketStatus.Text = "Выбери профиль, свой статус или оба варианта.";
			}
			else
			{
				if (takeProfile && LocalizedMessageBox.Show(this, "Применить оформление к профилю Nowcast?" + (takeStatus ? " Свой статус будет добавлен в «Мои статусы» без включения." : ""), "Добавить набор", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
				{
					return;
				}
				await WriteMarket(async (CancellationToken token) =>
				{
					if (takeStatus && !takeProfile)
					{
						TextBlock textBlock = marketStatus;
						textBlock.Text = ((await SaveMarketStatus(chosen)) ? "Добавлено. Применить можно в «Моих статусах»." : "Уже в «Моих статусах».");
					}
					else
					{
						Preset preset = ((!takeStatus) ? null : (await PrepareMarketStatus(chosen)));
						Preset status = preset;
						if (takeProfile)
						{
							Dictionary<string, object> dictionary = await accountClient.ApplyMarketSet(id, token);
							accountProfile = dictionary;
							if (showPublishedAccountProfile != null)
							{
								showPublishedAccountProfile();
							}
							await UpdateAccountAvatar(accountProfile);
						}
						if (status != null && !Library.Data.Presets.Exists((Preset p) => p.Id == status.Id))
						{
							try
							{
								Library.Save(status);
								RefreshPresets();
							}
							catch (Exception)
							{
								throw new IOException(takeProfile ? "Профиль применён. Свой статус не удалось сохранить на компьютере; повтори добавление статуса отдельно." : "Не удалось сохранить свой статус на компьютере.");
							}
						}
						TextBlock textBlock2 = marketStatus;
						string text2 = ((takeProfile & takeStatus) ? "Профиль применён, свой статус добавлен в «Мои статусы»." : (takeProfile ? "Оформление профиля применено." : "Свой статус добавлен в «Мои статусы». Включи его, когда захочешь."));
						textBlock2.Text = text2;
					}
				});
			}
		}

		private async void ChooseMarketArt(bool banner)
		{
			Microsoft.Win32.OpenFileDialog picker = new Microsoft.Win32.OpenFileDialog
			{
				Filter = (banner ? "Баннеры|*.gif;*.png;*.jpg;*.jpeg;*.webp" : "Изображения|*.png;*.jpg;*.jpeg;*.webp")
			};
			if (picker.ShowDialog(this) != true)
			{
				return;
			}
			byte[] array = (banner ? marketAvatarUpload : marketBannerUpload);
			int limit = 1900000 - ((array != null) ? array.Length : 0);
			if (banner && System.IO.Path.GetExtension(picker.FileName).Equals(".gif", StringComparison.OrdinalIgnoreCase) && new FileInfo(picker.FileName).Length > limit)
			{
				try
				{
					byte[] array2 = await Task.Run(() => GifPreparation.Prepare(picker.FileName, 320, 0, 0, CancellationToken.None, limit));
					if (quitting || !marketOfferOpen)
					{
						return;
					}
					marketBannerUpload = array2;
					marketBannerName.Text = "Баннер: " + System.IO.Path.GetFileName(picker.FileName);
				}
				catch (Exception ex)
				{
					Notify(ex.Message, true);
					return;
				}
			}
			else
			{
				using (FileStream fileStream = File.OpenRead(picker.FileName))
				{
					if (fileStream.Length < 1 || fileStream.Length > limit)
					{
						marketStatus.Text = "Общий размер файлов должен быть до 1,9 МБ.";
						return;
					}
					int num = (int)fileStream.Length;
					byte[] array3;
					using (BinaryReader binaryReader = new BinaryReader(fileStream))
					{
						array3 = binaryReader.ReadBytes(num);
						if (array3.Length != num)
						{
							throw new IOException("Не удалось прочитать файл целиком.");
						}
					}
					if (banner)
					{
						marketBannerUpload = array3;
						marketBannerName.Text = "Баннер: " + System.IO.Path.GetFileName(picker.FileName);
					}
					else
					{
						marketAvatarUpload = array3;
						marketAvatarName.Text = "Аватар: " + System.IO.Path.GetFileName(picker.FileName);
					}
				}
			}
			if (banner)
			{
				await SetOfferBannerPlayback(marketBannerUpload);
			}
			offerAvatarBrush = OfferArtwork(marketAvatarUpload);
			offerBannerBrush = OfferArtwork(marketBannerUpload);
			RepaintMarketOffer();
		}

		private void ClearMarketArt()
		{
			marketAvatarUpload = (marketBannerUpload = null);
			TextBlock textBlock = marketAvatarName;
			string text = (marketBannerName.Text = "Файл не выбран");
			textBlock.Text = text;
			if (offerBannerPlayback != null)
			{
				offerBannerPlayback.Set(null);
			}
			offerAvatarBrush = (offerBannerBrush = null);
			RepaintMarketOffer();
		}

		private async void SubmitMarketSet()
		{
			if (marketWriting || accountOperation != null || accountProfile == null)
			{
				return;
			}
			string title = marketNameInput.Text.Trim();
			if (title.Length == 0 || (marketBundleKind != "preset" && !ProfileAccent.IsMatch(marketAccent.Text)))
			{
				marketOfferFeedback.Text = ((title.Length == 0) ? "Добавь название набора." : "Укажи цвет в формате #RRGGBB, например #3D394C.");
				marketOfferFeedback.Visibility = Visibility.Visible;
				return;
			}
			Preset selectedStatus = null;
			if (marketBundleKind != "profile")
			{
				Preset preset = marketStatusChoice.SelectedItem as Preset;
				if (preset == null)
				{
					marketOfferFeedback.Text = "Выбери свой сохранённый статус.";
					marketOfferFeedback.Visibility = Visibility.Visible;
					return;
				}
				Library.EnsureAccessible(preset);
				preset.Validate();
				selectedStatus = new JavaScriptSerializer
				{
					MaxJsonLength = 4000000
				}.Deserialize<Preset>(new JavaScriptSerializer
				{
					MaxJsonLength = 4000000
				}.Serialize(preset));
			}
			bool includeProfile = marketBundleKind != "preset";
			if (((includeProfile && marketAvatarUpload != null) ? marketAvatarUpload.Length : 0) + ((includeProfile && marketBannerUpload != null) ? marketBannerUpload.Length : 0) + ((selectedStatus != null && selectedStatus.Picture != null) ? Convert.FromBase64String(selectedStatus.Picture).Length : 0) > 1900000)
			{
				marketOfferFeedback.Text = "Изображения профиля и статуса суммарно должны быть до 1,9 МБ.";
				marketOfferFeedback.Visibility = Visibility.Visible;
				return;
			}
			string selectedKind = marketBundleKind;
			await WriteMarket(async (CancellationToken token) =>
			{
				await accountClient.SubmitMarketSet(title, includeProfile ? marketDescriptionInput.Text : "", includeProfile ? marketAccent.Text : "#3D394C", includeProfile ? marketAvatarUpload : null, includeProfile ? marketBannerUpload : null, selectedKind, selectedStatus, token);
				marketNameInput.Clear();
				marketDescriptionInput.Clear();
				ClearMarketArt();
				marketOfferOpen = false;
				Notify("Набор опубликован.");
				marketPage = 1;
				if (marketLoading)
				{
					marketReloadRequested = true;
				}
				else
				{
					OpenMarketPage();
				}
			});
		}

		private async Task WriteMarket(Func<CancellationToken, Task> action)
		{
			marketWriting = true;
			UpdateMarketAccount();
			marketStatus.Text = "Сохраняем…";
			try
			{
				await RunAccountOperation(async (CancellationToken token) =>
				{
					try
					{
						await action(token);
					}
					catch (IOException ex)
					{
						marketStatus.Text = ex.Message;
					}
					catch (UnauthorizedAccessException)
					{
						marketStatus.Text = "Сессия истекла. Войди заново.";
						throw;
					}
					catch (Exception)
					{
						marketStatus.Text = "Не удалось сохранить. Попробуй ещё раз.";
						throw;
					}
				});
			}
			finally
			{
				marketWriting = false;
				UpdateMarketAccount();
			}
		}

		private void BuildMarketQuotaHint(StackPanel body)
		{
			marketQuotaHint = TextLine("", 12.0, true);
			marketQuotaHint.Margin = new Thickness(0.0, 0.0, 0.0, 15.0);
			body.Children.Add(marketQuotaHint);
			PaintMarketQuota();
		}

		private void ReadMarketQuota(Dictionary<string, object> data)
		{
			object value;
			Dictionary<string, object> dictionary = ((data != null && data.TryGetValue("quota", out value)) ? (value as Dictionary<string, object>) : null);
			object value2;
			object value3;
			if (dictionary != null && dictionary.TryGetValue("limit", out value2) && dictionary.TryGetValue("used", out value3) && value2 is int && value3 is int)
			{
				marketQuotaLimit = (int)value2;
				marketQuotaUsed = (int)value3;
			}
			PaintMarketQuota();
		}

		private void PaintMarketQuota()
		{
			if (marketQuotaHint != null)
			{
				TextBlock textBlock = marketQuotaHint;
				string text;
				if (!marketQuotaLimit.HasValue || !marketQuotaUsed.HasValue)
				{
					text = "Лимит каталога: Free — 5 наборов, Pro — 10. Профиль + статус считается одним набором.";
				}
				else
				{
					string[] array = new string[6] { "В каталоге: ", null, null, null, null, null };
					int? num = marketQuotaUsed;
					array[1] = num.ToString();
					array[2] = " из ";
					num = marketQuotaLimit;
					array[3] = num.ToString();
					array[4] = ". На проверке тоже занимают место.";
					array[5] = (MarketQuotaFull ? " Лимит достигнут." : "");
					text = string.Concat(array);
				}
				textBlock.Text = text;
				if (marketSubmit != null)
				{
					marketSubmit.IsEnabled = accountProfile != null && !marketWriting && !MarketQuotaFull;
				}
			}
		}

		private void UpdateTimingFields()
		{
			if (Controls.ContainsKey("elapsedFields") && Controls.ContainsKey("manualFields") && Controls.ContainsKey("musicTimingHint"))
			{
				Controls["elapsedFields"].Visibility = ((!(drafts.Own.OwnTiming == "elapsed")) ? Visibility.Collapsed : Visibility.Visible);
				Controls["manualFields"].Visibility = ((!(drafts.Own.OwnTiming == "manual")) ? Visibility.Collapsed : Visibility.Visible);
				Controls["musicTimingHint"].Visibility = ((!(drafts.Own.OwnTiming == "music")) ? Visibility.Collapsed : Visibility.Visible);
			}
		}

		private void MusicHeading(string text, bool first = false)
		{
			if (!first)
			{
				musicPage.Children.Add(new Border
				{
					Height = 1.0,
					Background = Brush("Line"),
					Margin = new Thickness(0.0, 10.0, 0.0, 10.0)
				});
			}
			TextBlock textBlock = TextLine(text, 16.0, false);
			textBlock.FontWeight = FontWeights.SemiBold;
			textBlock.Margin = new Thickness(0.0, 0.0, 0.0, 6.0);
			musicPage.Children.Add(textBlock);
		}

		private void MusicRow(string label, FrameworkElement control, string hint = null)
		{
			bool flag = control is System.Windows.Controls.CheckBox;
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 4.0, 0.0, 8.0)
			};
			StackPanel stackPanel = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			TextBlock element = TextLine(label, flag ? 14 : 13, !flag);
			stackPanel.Children.Add(element);
			if (hint != null)
			{
				stackPanel.Children.Add(TextLine(hint, 12.0, true));
			}
			grid.Children.Add(stackPanel);
			if (flag)
			{
				grid.ColumnDefinitions.Add(new ColumnDefinition());
				grid.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = new GridLength(46.0)
				});
				Grid.SetColumn(control, 1);
				control.VerticalAlignment = VerticalAlignment.Center;
			}
			else
			{
				grid.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
				grid.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
				control.Margin = new Thickness(0.0, 5.0, 0.0, 0.0);
				Grid.SetRow(control, 1);
			}
			grid.Children.Add(control);
			musicPage.Children.Add(grid);
			AutomationProperties.SetName(control, label);
		}

		private System.Windows.Controls.ComboBox MusicChoice(string key, string label, string[] captions, string[] values, string selected, Action<string> changed)
		{
			StackPanel stackPanel = new StackPanel();
			System.Windows.Controls.ComboBox comboBox = Choice(stackPanel, key, label, captions, values, selected, changed);
			stackPanel.Children.Remove(comboBox);
			MusicRow(label, comboBox);
			return comboBox;
		}

		private void MusicSwitch(string key, string label, string hint, bool value, Action<bool> changed)
		{
			StackPanel stackPanel = new StackPanel();
			System.Windows.Controls.CheckBox checkBox = Check(stackPanel, key, "", value, changed);
			stackPanel.Children.Remove(checkBox);
			checkBox.Content = null;
			checkBox.Width = 36.0;
			checkBox.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
			checkBox.Margin = new Thickness(0.0, 4.0, 0.0, 4.0);
			MusicRow(label, checkBox, hint);
		}

		private void UpdateActivityTabs()
		{
			System.Windows.Controls.Button[] array = new System.Windows.Controls.Button[2] { musicTab, ownTab };
			foreach (System.Windows.Controls.Button obj in array)
			{
				bool flag = obj == ((tab == "Музыка") ? musicTab : ownTab);
				obj.Background = (flag ? Brush("Raised") : System.Windows.Media.Brushes.Transparent);
				obj.BorderBrush = (flag ? Brush("Signal") : System.Windows.Media.Brushes.Transparent);
				obj.Foreground = (flag ? Brush("Ink") : Brush("Muted"));
				obj.FontWeight = (flag ? FontWeights.SemiBold : FontWeights.Normal);
			}
		}

		private void BuildRailHeader(Grid rail)
		{
			StackPanel stackPanel = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				Margin = new Thickness(20.0, 23.0, 12.0, 26.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			string uriString = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "icon.png");
			System.Windows.Controls.Image image = new System.Windows.Controls.Image
			{
				Width = 38.0,
				Height = 38.0,
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				Source = new BitmapImage(new Uri(uriString)),
				SnapsToDevicePixels = true
			};
			RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
			stackPanel.Children.Add(image);
			Controls["brandMark"] = image;
			TextBlock textBlock = TextLine("Nowcast", 24.0, false);
			textBlock.FontWeight = FontWeights.SemiBold;
			textBlock.VerticalAlignment = VerticalAlignment.Center;
			stackPanel.Children.Add(textBlock);
			Controls["brandWordmark"] = textBlock;
			rail.Children.Add(stackPanel);
		}

		private void EnablePageWheel(ScrollViewer page)
		{
			page.PreviewMouseWheel += (object sender, MouseWheelEventArgs e) =>
			{
				for (DependencyObject dependencyObject = e.OriginalSource as DependencyObject; dependencyObject != null; dependencyObject = WheelParent(dependencyObject))
				{
					ScrollViewer scrollViewer = dependencyObject as ScrollViewer;
					if (scrollViewer != null && ScrollPageWheel(scrollViewer, e.Delta))
					{
						e.Handled = true;
						return;
					}
					if (dependencyObject == page)
					{
						return;
					}
				}
				if (ScrollPageWheel(page, e.Delta))
				{
					e.Handled = true;
				}
			};
		}

		private static DependencyObject WheelParent(DependencyObject node)
		{
			if (!(node is Visual) && !(node is Visual3D))
			{
				return LogicalTreeHelper.GetParent(node);
			}
			return VisualTreeHelper.GetParent(node);
		}

		internal static bool ScrollPageWheel(ScrollViewer scroll, int delta)
		{
			if (delta == 0 || scroll.ScrollableHeight <= 0.0 || (delta > 0 && scroll.VerticalOffset <= 0.0) || (delta < 0 && scroll.VerticalOffset >= scroll.ScrollableHeight - 0.001))
			{
				return false;
			}
			int wheelScrollLines = SystemParameters.WheelScrollLines;
			if (wheelScrollLines == 0)
			{
				return false;
			}
			if (wheelScrollLines < 0)
			{
				if (delta > 0)
				{
					scroll.PageUp();
				}
				else
				{
					scroll.PageDown();
				}
			}
			else if (scroll.CanContentScroll)
			{
				for (int i = 0; i < Math.Max(1, wheelScrollLines * Math.Abs(delta) / 120); i++)
				{
					if (delta > 0)
					{
						scroll.LineUp();
					}
					else
					{
						scroll.LineDown();
					}
				}
			}
			else
			{
				scroll.ScrollToVerticalOffset(Math.Max(0.0, Math.Min(scroll.ScrollableHeight, scroll.VerticalOffset - (double)delta * ((double)wheelScrollLines * 21.0 / 120.0))));
			}
			return true;
		}

		private void UpdatePositionTimer()
		{
			if (IsVisible && IsActive && WindowState != WindowState.Minimized && section == "Активность" && heldTrack != null && heldTrack.IsPlaying && heldTrack.Duration > 0.0)
			{
				positionTimer.Start();
			}
			else
			{
				positionTimer.Stop();
			}
		}

		private void PaintTrackPosition()
		{
			Track track = heldTrack;
			if (track != null && !(track.Duration <= 0.0))
			{
				UpdateDashboardTrack(track);
				if (!(section != "Активность") && previewUsesMusicClock)
				{
					double num = Math.Max(0.0, Math.Min(track.Duration, Engine.MusicPosition(track)));
					progress.Value = num / track.Duration;
					SetIfChanged(previewElapsedTime, FormatTime(num));
				}
			}
		}

		private bool DiscordMotionVisible()
		{
			if (quitting || !IsActive || !IsVisible || WindowState == WindowState.Minimized || section != "Активность" || !preview.IsVisible || !preview.IsMouseOver)
			{
				return false;
			}
			for (DependencyObject dependencyObject = preview; dependencyObject != null; dependencyObject = WheelParent(dependencyObject))
			{
				ScrollViewer scrollViewer = dependencyObject as ScrollViewer;
				if (scrollViewer != null && !discordCardBanner.TransformToAncestor(scrollViewer).TransformBounds(new Rect(discordCardBanner.RenderSize)).IntersectsWith(new Rect(scrollViewer.RenderSize)))
				{
					return false;
				}
				if (dependencyObject == this)
				{
					break;
				}
			}
			return discordCardBanner.TransformToAncestor(this).TransformBounds(new Rect(discordCardBanner.RenderSize)).IntersectsWith(new Rect(RenderSize));
		}

		private void StopDiscordMotion()
		{
			discordMotionTimer.Stop();
			discordFrame = 0;
			if (discordStill != null)
			{
				discordCardBanner.Background = discordStill;
			}
		}

		private async void StartDiscordMotion()
		{
			if (discordMotionUrl == null || !DiscordMotionVisible())
			{
				return;
			}
			string url = discordMotionUrl;
			try
			{
				if (discordMotionLoad == null)
				{
					discordMotionLoad = DiscordBannerMotion.Load(url);
				}
				List<DiscordBannerMotion.Frame> list = await discordMotionLoad;
				if (!(url != discordMotionUrl) && DiscordMotionVisible() && list.Count >= 2)
				{
					discordFrames = list;
					if (!discordMotionTimer.IsEnabled)
					{
						discordFrame = 0;
						AdvanceDiscordMotion();
						discordMotionTimer.Start();
					}
				}
			}
			catch (Exception ex)
			{
				if (url == discordMotionUrl)
				{
					StopDiscordMotion();
				}
				Log.Write("Discord animation unavailable: " + ex.GetType().Name);
			}
		}

		private void AdvanceDiscordMotion()
		{
			if (!DiscordMotionVisible() || discordFrames == null)
			{
				StopDiscordMotion();
				return;
			}
			DiscordBannerMotion.Frame frame = discordFrames[discordFrame++ % discordFrames.Count];
			discordCardBanner.Background = new ImageBrush(frame.Image)
			{
				Stretch = Stretch.UniformToFill
			};
			discordMotionTimer.Interval = TimeSpan.FromMilliseconds(frame.Delay);
		}

		private StackPanel BuildDiscordIdentity()
		{
			discordBannerFallback = new SolidColorBrush(System.Windows.Media.Color.FromRgb(43, 43, 46));
			Grid grid = new Grid();
			preview.Background = Brush("Workspace");
			preview.CornerRadius = new CornerRadius(14.0);
			preview.BorderBrush = Brush("Line");
			preview.BorderThickness = new Thickness(1.0);
			preview.Child = grid;
			preview.MouseLeave += delegate
			{
				StopDiscordMotion();
			};
			preview.IsVisibleChanged += delegate
			{
				if (!preview.IsVisible)
				{
					StopDiscordMotion();
				}
			};
			preview.Unloaded += delegate
			{
				StopDiscordMotion();
			};
			preview.LayoutUpdated += delegate
			{
				if (discordMotionTimer.IsEnabled && !DiscordMotionVisible())
				{
					StopDiscordMotion();
				}
			};
			Deactivated += delegate
			{
				StopDiscordMotion();
			};
			StateChanged += delegate
			{
				if (WindowState == WindowState.Minimized)
				{
					StopDiscordMotion();
				}
			};
			discordMotionTimer.Tick += delegate
			{
				AdvanceDiscordMotion();
			};
			discordBannerRow = new RowDefinition
			{
				Height = new GridLength(68.0)
			};
			grid.RowDefinitions.Add(discordBannerRow);
			grid.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			grid.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			discordCardBanner = new Border
			{
				CornerRadius = new CornerRadius(13.0, 13.0, 0.0, 0.0),
				Background = discordBannerFallback
			};
			discordCardBanner.SizeChanged += (object sender, SizeChangedEventArgs e) =>
			{
				if (e.WidthChanged)
				{
					ResizeDiscordBanner(e.NewSize.Width);
				}
			};
			grid.Children.Add(discordCardBanner);
			Grid grid2 = new Grid
			{
				Margin = new Thickness(14.0, -24.0, 14.0, 10.0)
			};
			Grid.SetRow(grid2, 1);
			grid.Children.Add(grid2);
			grid2.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			grid2.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition());
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			discordIdentityAvatar = new Border
			{
				Width = 60.0,
				Height = 60.0,
				CornerRadius = new CornerRadius(30.0),
				BorderThickness = new Thickness(4.0),
				BorderBrush = Brush("Workspace"),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				Background = Brush("Raised")
			};
			discordIdentityInitial = new TextBlock
			{
				Foreground = Brush("Signal"),
				FontWeight = FontWeights.SemiBold,
				FontSize = 21.0,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			discordIdentityAvatar.Child = discordIdentityInitial;
			discordCosmetics=new CosmeticsPresenter(discordIdentityAvatar,60);
            grid2.Children.Add(discordCosmetics.AvatarView);
            Grid.SetRowSpan(discordCosmetics.EffectLayer,3);
            grid.Children.Add(discordCosmetics.EffectLayer);
            System.Windows.Controls.Panel.SetZIndex(discordCosmetics.EffectLayer,10);
            Grid.SetRowSpan(discordCosmetics.ProfileFrameLayer,3);grid.Children.Add(discordCosmetics.ProfileFrameLayer);
            System.Windows.Controls.Panel.SetZIndex(discordCosmetics.ProfileFrameLayer,11);
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(0.0, 6.0, 8.0, 0.0)
			};
			Grid.SetRow(stackPanel, 1);
			discordIdentityName = TextLine(UiLanguage.T("Профиль Discord не привязан"), 17.0, false);
			discordIdentityName.FontWeight = FontWeights.SemiBold;
			discordIdentityName.TextWrapping = TextWrapping.NoWrap;
			discordIdentityName.TextTrimming = TextTrimming.CharacterEllipsis;
			discordIdentityDetail = TextLine("", 12.0, true);
			discordIdentityDetail.TextTrimming = TextTrimming.CharacterEllipsis;
			discordIdentityDetail.TextWrapping = TextWrapping.NoWrap;
			discordNowcastStatus = TextLine("", 11.0, true);
			discordNowcastStatus.TextWrapping = TextWrapping.NoWrap;
			discordNowcastStatus.TextTrimming = TextTrimming.CharacterEllipsis;
			discordNowcastStatus.ToolTip = "Статус приложения Nowcast";
			stackPanel.Children.Add(discordIdentityName);
			stackPanel.Children.Add(discordNowcastStatus);
			stackPanel.Children.Add(discordIdentityDetail);
            stackPanel.Children.Add(discordCosmetics.Badges);
			grid2.Children.Add(stackPanel);
			discordProfileLink = ActionButton("Открыть ↗", () =>
			{
				if (discordProfileId != null)
				{
					Open("https://discord.com/users/" + discordProfileId);
				}
				else if (NowcastAccountClient.Includes(accountProfile, "available_providers", "discord"))
				{
					LinkAccountProvider("discord");
				}
				else
				{
					ChangeAccountSession();
				}
			});
			discordProfileLink.Style = (Style)FindResource("Quiet");
			discordProfileLink.VerticalAlignment = VerticalAlignment.Bottom;
			Grid.SetRow(discordProfileLink, 1);
			Grid.SetColumn(discordProfileLink, 1);
			grid2.Children.Add(discordProfileLink);
			StackPanel stackPanel2 = new StackPanel
			{
				Margin = new Thickness(14.0, 0.0, 14.0, 12.0)
			};
			discordNowcastBio = TextLine("", 12.0, true);
			discordNowcastBio.TextWrapping = TextWrapping.Wrap;
			discordNowcastBio.MaxHeight = 58.0;
			discordNowcastBio.TextTrimming = TextTrimming.CharacterEllipsis;
			discordNowcastBio.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
			discordNowcastBio.ToolTip = "Описание профиля Nowcast";
			stackPanel2.Children.Add(discordNowcastBio);
			stackPanel2.Children.Add(new Border
			{
				Height = 1.0,
				Background = Brush("Signal"),
				Opacity = 0.14,
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
			});
			Grid.SetRow(stackPanel2, 2);
			grid.Children.Add(stackPanel2);
			UpdateDiscordIdentity();
			return stackPanel2;
		}

		private void ResizeDiscordBanner(double width)
		{
			double pixels;
			if (discordProfileId == null)
			{
				pixels = 68.0;
			}
			else
			{
				pixels = ((width <= 0.0) ? 100.0 : Math.Max(76.0, Math.Min(118.0, width / 3.2)));
			}
			discordBannerRow.Height = new GridLength(pixels);
		}

		private async void UpdateDiscordIdentity()
		{
			if (discordIdentityName == null)
			{
				return;
			}
			discordCosmetics.Update(DiscordCosmetics.From(accountProfile),cosmeticsState);
            discordIdentityName.Background=DiscordCosmetics.From(accountProfile).NameplateBrush();
            Discord.UserProfile userProfile = NowcastAccountClient.LinkedDiscord(accountProfile);
			string key = ((userProfile == null) ? "" : (userProfile.Id + "|" + userProfile.Name + "|" + userProfile.Username + "|" + userProfile.Avatar + "|" + userProfile.Banner + "|" + userProfile.AccentColor));
			discordProfileId = ((userProfile == null) ? null : userProfile.Id);
			string text;
			if (userProfile != null)
			{
				text = "Открыть ↗";
			}
			else if (accountProfile == null)
			{
				text = "Войти";
			}
			else
			{
				text = (NowcastAccountClient.Includes(accountProfile, "available_providers", "discord") ? "Привязать Discord" : "Обновить");
			}
			if (!object.Equals(discordProfileLink.Content, text))
			{
				discordProfileLink.Content = text;
			}
			discordProfileLink.ToolTip = ((userProfile != null) ? "Открыть профиль в Discord" : text);
			discordProfileLink.IsEnabled = userProfile != null || accountOperation == null;
			string text2 = NowcastAccountClient.Value(accountProfile, "bio").Trim();
			SetIfChanged(discordNowcastBio, (text2.Length == 0) ? "" : ("Nowcast · " + text2));
			discordNowcastBio.Visibility = ((text2.Length == 0) ? Visibility.Collapsed : Visibility.Visible);
			SetIfChanged(discordNowcastStatus, "Настольный Discord · " + ((Engine.DiscordUser == null) ? "нет подключения" : "подключён"));
			if (key == shownDiscordIdentity)
			{
				return;
			}
			StopDiscordMotion();
			discordStill = null;
			discordFrames = null;
			discordMotionLoad = null;
			linkedDiscordAvatar = (linkedDiscordBanner = null);
			discordMotionUrl = null;
			shownDiscordIdentity = key;
			string text3 = ((userProfile == null) ? UiLanguage.T("Профиль Discord не привязан") : DisplayMediaText(userProfile.Name, "Discord"));
			SetIfChanged(discordIdentityName, text3);
			bool flag = userProfile != null && !string.IsNullOrEmpty(userProfile.Username);
			SetIfChanged(discordIdentityDetail, (userProfile == null) ? "" : ("Профиль Discord привязан" + (flag ? (" · @" + userProfile.Username) : "")));
			discordIdentityDetail.Visibility = ((userProfile == null) ? Visibility.Collapsed : Visibility.Visible);
			ResizeDiscordBanner(discordCardBanner.ActualWidth);
			discordIdentityAvatar.Background = Brush("Raised");
			discordIdentityAvatar.BorderBrush = Brush("Workspace");
			preview.Background = Brush("Workspace");
			discordCardBanner.Background = discordBannerFallback;
			if (userProfile != null && userProfile.AccentColor.HasValue)
			{
				int value = userProfile.AccentColor.Value;
				System.Windows.Media.Color accent = System.Windows.Media.Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
				System.Windows.Media.Color color = ((SolidColorBrush)Brush("Workspace")).Color;
				System.Windows.Media.Color color2 = BlendDiscordColor(color, accent, 0.24);
				preview.Background = Brush("Workspace");
				discordIdentityAvatar.BorderBrush = new SolidColorBrush(color2);
				discordCardBanner.Background = new LinearGradientBrush(BlendDiscordColor(color, accent, 0.64), color2, 20.0);
			}
			discordIdentityAvatar.Child = ((userProfile == null) ? UiIcons.Create("Профиль", Brush("Muted"), 23.0) : discordIdentityInitial);
			discordIdentityInitial.Text = StringInfo.GetNextTextElement(text3).ToUpperInvariant();
			discordIdentityInitial.Visibility = Visibility.Visible;
			discordStill = discordCardBanner.Background;
			if (userProfile == null)
			{
				return;
			}
			ShowDiscordBanner(userProfile.Banner, key);
			try
			{
				BitmapImage bitmapImage = await DiscordCardImage(userProfile.Avatar, 160);
				if (bitmapImage != null && !(key != shownDiscordIdentity) && !quitting)
				{
					linkedDiscordAvatar = bitmapImage;
					discordIdentityAvatar.Background = new ImageBrush(bitmapImage)
					{
						Stretch = Stretch.UniformToFill
					};
					if (string.IsNullOrEmpty(NowcastAccountClient.Value(accountProfile, "avatar")))
					{
						accountAvatar.Background = discordIdentityAvatar.Background;
						accountInitial.Visibility = Visibility.Collapsed;
					}
					if (refreshAppearancePreview != null)
					{
						refreshAppearancePreview();
					}
					if (refreshAccountProfileView != null)
					{
						refreshAccountProfileView();
					}
					discordIdentityInitial.Visibility = Visibility.Collapsed;
				}
			}
			catch (Exception ex)
			{
				Log.Write("Discord avatar unavailable: " + ex.GetType().Name);
			}
		}

		private static System.Windows.Media.Color BlendDiscordColor(System.Windows.Media.Color surface, System.Windows.Media.Color accent, double amount)
		{
			return System.Windows.Media.Color.FromRgb((byte)((double)(int)surface.R + (double)(accent.R - surface.R) * amount), (byte)((double)(int)surface.G + (double)(accent.G - surface.G) * amount), (byte)((double)(int)surface.B + (double)(accent.B - surface.B) * amount));
		}

		private async void ShowDiscordBanner(string url, string key)
		{
			if (url == null)
			{
				return;
			}
			try
			{
				BitmapImage bitmapImage = await DiscordCardImage(url, 640);
				if (bitmapImage != null && key == shownDiscordIdentity && !quitting)
				{
					linkedDiscordBanner = bitmapImage;
					discordStill = new ImageBrush(bitmapImage)
					{
						Stretch = Stretch.UniformToFill
					};
					if (refreshAppearancePreview != null)
					{
						refreshAppearancePreview();
					}
					if (refreshAccountProfileView != null)
					{
						refreshAccountProfileView();
					}
					if (!discordMotionTimer.IsEnabled)
					{
						discordCardBanner.Background = discordStill;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Discord banner unavailable: " + ex.GetType().Name);
			}
		}

		private static async Task<BitmapImage> DiscordCardImage(string url, int width)
		{
			if (url == null)
			{
				return null;
			}
			byte[] array = await NowcastAccountClient.Avatar(url);
			if (array == null)
			{
				return null;
			}
			using (MemoryStream streamSource = new MemoryStream(array))
			{
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.DecodePixelWidth = width;
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.StreamSource = streamSource;
				bitmapImage.EndInit();
				bitmapImage.Freeze();
				return bitmapImage;
			}
		}

		private void InstallPageViewport(ScrollViewer scroll)
		{
			pageViewport = new Grid
			{
				ClipToBounds = true
			};
			pageViewport.Children.Add(scroll);
			oldPage = new System.Windows.Controls.Image
			{
				IsHitTestVisible = false,
				Stretch = Stretch.Fill,
				Visibility = Visibility.Collapsed
			};
			pageViewport.Children.Add(oldPage);
			Grid.SetRow(pageViewport, 2);
			body.Children.Add(pageViewport);
		}

		private void StartSectionTransition(string next)
		{
            pageDirection=Array.IndexOf(RailSections,next)>=Array.IndexOf(RailSections,section)?1:-1;
			ClearSectionTransition();
		}

		private void ClearSectionTransition()
		{
			if (oldPage != null)
			{
				oldPage.BeginAnimation(UIElement.OpacityProperty, null);
				oldPage.Source = null;
				oldPage.Visibility = Visibility.Collapsed;
			}
		}

		private void ResizePresetCards(double width)
		{
			double num = Math.Max(1.0, width - 8.0);
			int num2 = ((num >= 1330.0) ? 3 : ((!(num >= 915.0)) ? 1 : 2));
			presetCards.ItemWidth = Math.Min(486.0, Math.Floor(num / (double)num2));
		}

		private void BuildPresets()
		{
			StackPanel stackPanel = Page("Мои статусы");
			SectionHeading(stackPanel, "Сохранённые активности", "Выбор откроет черновик. Чтобы показать его в Discord, нажми «Применить» в редакторе.");
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 20.0)
			};
			wrapPanel.Children.Add(ActionButton("Новый статус", () =>
			{
				drafts.EditingId = "";
				drafts.PresetName = "Новый статус";
				((System.Windows.Controls.TextBox)Controls["presetName"]).Text = drafts.PresetName;
				SelectSection("Активность");
				SelectTab("Свой статус");
			}));
			wrapPanel.Children.Add(ActionButton("Импорт…", () =>
			{
				Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
				{
					Filter = "Nowcast|*.nowcast;*.json"
				};
				if (openFileDialog.ShowDialog(this) == true)
				{
					Library.Save(Library.Import(openFileDialog.FileName));
					RefreshPresets();
					Notify("Статус импортирован. Активность в Discord не изменена.");
				}
			}));
			stackPanel.Children.Add(wrapPanel);
			stackPanel.Children.Add(presetRows);
			RefreshPresets();
		}

		private void RefreshPresets(bool force = true)
		{
			Preset[] second = Library.Data.Presets.ToArray();
			if (!force && displayedPresets != null && displayedPresetLimit == Library.Limit && displayedPresets.SequenceEqual(second))
			{
				return;
			}
			displayedPresets = second;
			displayedPresetLimit = Library.Limit;
			PresetArtwork.StopActive();
			presetRows.Children.Clear();
			presetCards.Children.Clear();
			RefreshPresetSchedule();
			List<Preset> presets = Library.Data.Presets;
			presetRows.Children.Add(TextLine(presets.Count + " сохранено · доступно " + Library.Limit, 13.0, true));
			if (presets.Count == 0)
			{
				TextBlock textBlock = TextLine("Пока нет статусов. Создай статус и сохрани его — он появится здесь.", 16.0, true);
				textBlock.Margin = new Thickness(0.0, 28.0, 0.0, 0.0);
				presetRows.Children.Add(textBlock);
			}
			if (presets.Count > 0)
			{
				presetRows.Children.Add(presetCards);
			}
			Preset[] array = presets.ToArray();
			foreach (Preset preset in array)
			{
				Preset preset2 = preset;
				bool flag = Library.IsLocked(preset2);
				Border border = new Border
				{
					Background = Brush("Surface"),
					CornerRadius = new CornerRadius(12.0),
					Padding = new Thickness(16.0),
					Margin = new Thickness(0.0, 12.0, 12.0, 0.0)
				};
				StackPanel stackPanel = (StackPanel)(border.Child = new StackPanel());
				TextBlock textBlock2 = TextLine(preset2.Name + (flag ? " · сверх лимита" : ""), 18.0, false);
				textBlock2.FontWeight = FontWeights.SemiBold;
				textBlock2.TextWrapping = TextWrapping.NoWrap;
				textBlock2.TextTrimming = TextTrimming.CharacterEllipsis;
				textBlock2.ToolTip = textBlock2.Text;
				stackPanel.Children.Add(textBlock2);
				Grid grid = new Grid
				{
					Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
				};
				grid.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = new GridLength(100.0)
				});
				grid.ColumnDefinitions.Add(new ColumnDefinition());
				stackPanel.Children.Add(grid);
				PresetArtwork artwork = new PresetArtwork(preset2.Picture, Brush("Muted"))
				{
					HorizontalAlignment = System.Windows.HorizontalAlignment.Left
				};
				grid.Children.Add(artwork);
				StackPanel stackPanel2 = new StackPanel
				{
					VerticalAlignment = VerticalAlignment.Center
				};
				Grid.SetColumn(stackPanel2, 1);
				grid.Children.Add(stackPanel2);
				string text;
				if (preset2.Type == "playing")
				{
					text = "Играет в ";
				}
				else
				{
					text = ((preset2.Type == "watching") ? "Смотрит " : "Слушает ");
				}
				UIElementCollection children = stackPanel2.Children;
				Shell shell = this;
				string text2 = text;
				string text3;
				if (preset2.InvisibleName)
				{
					text3 = "⠀";
				}
				else
				{
					text3 = (string.IsNullOrWhiteSpace(preset2.ActivityName) ? "Nowcast" : preset2.ActivityName);
				}
				children.Add(shell.TextLine(text2 + text3, 12.0, true));
				TextBlock textBlock3 = TextLine(preset2.Title, 16.0, false);
				textBlock3.FontWeight = FontWeights.SemiBold;
				textBlock3.MaxHeight = 48.0;
				textBlock3.TextTrimming = TextTrimming.CharacterEllipsis;
				stackPanel2.Children.Add(textBlock3);
				if (!string.IsNullOrWhiteSpace(preset2.Line2))
				{
					TextBlock textBlock4 = TextLine(preset2.Line2, 13.0, true);
					textBlock4.MaxHeight = 40.0;
					textBlock4.TextTrimming = TextTrimming.CharacterEllipsis;
					stackPanel2.Children.Add(textBlock4);
				}
				WrapPanel wrapPanel = new WrapPanel
				{
					Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
				};
				System.Windows.Controls.Button button = ActionButton("Редактировать", () =>
				{
					Library.EnsureAccessible(preset2);
					drafts.Own = preset2.ApplyTo(Clone(Settings.Load()));
					drafts.EditingId = preset2.Id;
					drafts.PresetName = preset2.Name;
					if (preset2.Picture != null)
					{
						drafts.Picture = System.IO.Path.Combine(Log.Folder, "draft-picture");
						File.WriteAllBytes(drafts.Picture, Convert.FromBase64String(preset2.Picture));
					}
					else
					{
						drafts.Picture = null;
					}
					LoadFields();
					dirtyOwn = true;
					PersistDrafts();
					SelectSection("Активность");
					SelectTab("Свой статус");
				});
				button.IsEnabled = !flag;
				wrapPanel.Children.Add(button);
				System.Windows.Controls.Button gif = ActionButton("Воспроизвести GIF", () =>
				{
					artwork.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
				});
				gif.IsEnabled = artwork.IsGif;
				gif.ToolTip = (artwork.IsGif ? "Воспроизвести анимацию в карточке" : "Для этого статуса не выбрана GIF");
				wrapPanel.Children.Add(gif);
				artwork.PlaybackChanged += () =>
				{
					gif.IsEnabled = artwork.IsGif;
					gif.Content = (artwork.IsPlaying ? "Остановить GIF" : "Воспроизвести GIF");
				};
				wrapPanel.Children.Add(ActionButton("Экспорт…", () =>
				{
					Microsoft.Win32.SaveFileDialog saveFileDialog = new Microsoft.Win32.SaveFileDialog
					{
						Filter = "Nowcast|*.nowcast",
						FileName = "preset.nowcast"
					};
					if (saveFileDialog.ShowDialog(this) == true)
					{
						Library.Export(preset2, saveFileDialog.FileName);
					}
				}));
				wrapPanel.Children.Add(ActionButton("Удалить…", () =>
				{
					if (new DeletePresetDialog(this, preset2.Name).ShowDialog() == true)
					{
						int index = Library.Data.Presets.IndexOf(preset2);
						Library.Data.Presets.Remove(preset2);
						try
						{
							Library.Write();
						}
						catch
						{
							Library.Data.Presets.Insert(index, preset2);
							throw;
						}
						RefreshPresets();
					}
				}));
				stackPanel.Children.Add(wrapPanel);
				presetCards.Children.Add(border);
			}
		}

		private Border BuildPresetSchedule(StackPanel parent)
		{
			Border border = new Border
			{
				Background = Brush("Surface"),
				CornerRadius = new CornerRadius(8.0),
				Padding = new Thickness(18.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 18.0),
				Visibility = Visibility.Collapsed
			};
			parent.Children.Add(border);
			StackPanel stackPanel = (StackPanel)(border.Child = new StackPanel());
			SectionHeading(stackPanel, "Расписание · Pro", "Запускает сохранённый статус по местному времени. Интервал может переходить через полночь.");
			WrapPanel notice = new WrapPanel();
			notice.Children.Add(TextLine("Расписание доступно в Pro.", 13.0, true));
			System.Windows.Controls.Button button = ActionButton("Открыть настройки", () =>
			{
				SelectSection("Настройки");
			});
			button.Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
			notice.Children.Add(button);
			stackPanel.Children.Add(notice);
			StackPanel fields = new StackPanel
			{
				MaxWidth = 520.0,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left
			};
			stackPanel.Children.Add(fields);
			Controls["proScheduleSection"] = fields;
			fields.Children.Add(TextLine("Статус", 13.0, true));
			schedulePreset = new System.Windows.Controls.ComboBox
			{
				DisplayMemberPath = "Name",
				Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
				MinWidth = 260.0
			};
			AutomationProperties.SetName(schedulePreset, "Статус для расписания");
			fields.Children.Add(schedulePreset);
			Grid grid = new Grid();
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(12.0)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			fields.Children.Add(grid);
			StackPanel stackPanel2 = new StackPanel();
			StackPanel stackPanel3 = new StackPanel();
			Grid.SetColumn(stackPanel3, 2);
			grid.Children.Add(stackPanel2);
			grid.Children.Add(stackPanel3);
			System.Windows.Controls.TextBox start = ProfileInput(stackPanel2, "Начало (0–23)", 2);
			System.Windows.Controls.TextBox end = ProfileInput(stackPanel3, "Конец (0–23)", 2);
			start.Text = "23";
			end.Text = "8";
			scheduleAdd = ActionButton("Добавить расписание", () =>
			{
				if (localPro)
				{
					Preset selected = schedulePreset.SelectedItem as Preset;
					if (selected == null)
					{
						throw new InvalidDataException("Сначала сохрани и выбери статус.");
					}
					int from;
					int to;
					if (!int.TryParse(start.Text, out from) || !int.TryParse(end.Text, out to) || from < 0 || from > 23 || to < 0 || to > 23 || from == to)
					{
						throw new InvalidDataException("Укажи разные часы начала и конца от 0 до 23.");
					}
					if (Library.Data.Schedules.Any((ScheduleRule r) => r.PresetId == selected.Id && r.StartHour == from && r.EndHour == to))
					{
						throw new InvalidDataException("Это расписание уже добавлено.");
					}
					ScheduleRule item = new ScheduleRule
					{
						PresetId = selected.Id,
						StartHour = from,
						EndHour = to
					};
					Library.Data.Schedules.Add(item);
					try
					{
						Library.Write();
					}
					catch
					{
						Library.Data.Schedules.Remove(item);
						throw;
					}
					RefreshPresetSchedule();
				}
			}, true);
			scheduleAdd.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			scheduleAdd.Margin = new Thickness(0.0, 12.0, 0.0, 8.0);
			fields.Children.Add(scheduleAdd);
			scheduleRows = new StackPanel
			{
				Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
			};
			fields.Children.Add(scheduleRows);
			Action action = () =>
			{
				notice.Visibility = (localPro ? Visibility.Collapsed : Visibility.Visible);
				fields.IsEnabled = localPro;
				fields.Visibility = ((!localPro) ? Visibility.Collapsed : Visibility.Visible);
				RefreshPresetSchedule();
			};
			proSectionUpdates.Add(action);
			action();
			return border;
		}

		private void RefreshPresetSchedule()
		{
			if (schedulePreset == null || scheduleRows == null)
			{
				return;
			}
			Preset selected = schedulePreset.SelectedItem as Preset;
			List<Preset> list = Library.Data.Presets.Where((Preset p) => !Library.IsLocked(p)).ToList();
			schedulePreset.ItemsSource = list;
			schedulePreset.SelectedIndex = ((selected != null) ? Math.Max(0, list.FindIndex((Preset p) => p.Id == selected.Id)) : 0);
			scheduleAdd.IsEnabled = localPro && list.Count > 0;
			scheduleRows.Children.Clear();
			ScheduleRule[] array = Library.Data.Schedules.ToArray();
			if (array.Length == 0)
			{
				scheduleRows.Children.Add(TextLine("Расписаний пока нет.", 13.0, true));
			}
			ScheduleRule[] array2 = array;
			foreach (ScheduleRule rule in array2)
			{
				WrapPanel wrapPanel = new WrapPanel
				{
					Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
				};
				Preset preset = Library.Data.Presets.FirstOrDefault((Preset p) => p.Id == rule.PresetId);
				TextBlock textBlock = TextLine(string.Format("{0} · {1:00}:00–{2:00}:00", (preset == null) ? "Удалённый статус" : preset.Name, rule.StartHour, rule.EndHour), 14.0, false);
				textBlock.Margin = new Thickness(0.0, 9.0, 12.0, 8.0);
				wrapPanel.Children.Add(textBlock);
				System.Windows.Controls.Button button = ActionButton("Удалить…", () =>
				{
					if (new DeletePresetDialog(this, "Удалить расписание?", "Статус сохранится. Запуск по этому расписанию будет отключён.", "Удалить расписание").ShowDialog() == true)
					{
						int index = Library.Data.Schedules.IndexOf(rule);
						Library.Data.Schedules.RemoveAt(index);
						try
						{
							Library.Write();
						}
						catch
						{
							Library.Data.Schedules.Insert(index, rule);
							throw;
						}
						RefreshPresetSchedule();
					}
				});
				button.Style = (Style)FindResource("Quiet");
				wrapPanel.Children.Add(button);
				scheduleRows.Children.Add(wrapPanel);
			}
		}

		private void BuildProfile()
		{
			StackPanel stackPanel = Page("Оформление");
			SectionHeading(stackPanel, "Оформление профиля Discord · Бета", "Подготовь баннер, аватар и описание. Сохрани набор и примени его вручную в настройках профиля Discord.");
			stackPanel.MaxWidth = 760.0;
			stackPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			Dictionary<string, string> dictionary = new Dictionary<string, string>();
			string path = System.IO.Path.Combine(Log.Folder, "profile.json");
			if (File.Exists(path))
			{
				try
				{
					dictionary = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? new Dictionary<string, string>();
				}
				catch (Exception ex)
				{
					Log.Write(ex.Message);
				}
			}
			profileAvatar = (dictionary.ContainsKey("avatar") ? dictionary["avatar"] : "");
			profileBanner = (dictionary.ContainsKey("banner") ? dictionary["banner"] : "");
			StackPanel stackPanel2 = new StackPanel();
			Border previewCard = new Border
			{
				Background = Brush("Sidebar"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(12.0),
				Child = stackPanel2,
				Margin = new Thickness(0.0, 0.0, 0.0, 18.0),
				MaxWidth = 480.0,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				MinWidth = 320.0
			};
			stackPanel.Children.Add(previewCard);
			appearanceImport = ActionButton("Импортировать оформление из Discord", ImportAccountDiscord);
			stackPanel.Children.Add(appearanceImport);
			SectionHeading(stackPanel, "Аватар, баннер и цвет", "Выбери изображения и цвет. Результат сразу появится в предпросмотре.");
			Border banner = new Border
			{
				Height = 140.0,
				CornerRadius = new CornerRadius(11.0, 11.0, 0.0, 0.0)
			};
			stackPanel2.Children.Add(banner);
			StackPanel stackPanel3 = new StackPanel
			{
				Margin = new Thickness(20.0, -32.0, 20.0, 18.0)
			};
			stackPanel2.Children.Add(stackPanel3);
			Border avatar = new Border
			{
				Width = 72.0,
				Height = 72.0,
				CornerRadius = new CornerRadius(36.0),
				BorderBrush = Brush("Sidebar"),
				BorderThickness = new Thickness(4.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
			};
			var appearanceCosmetics=new CosmeticsPresenter(avatar,72);
            stackPanel3.Children.Add(appearanceCosmetics.AvatarView);
            var appearanceLayers=new Grid { ClipToBounds=false };
            previewCard.Child=null;appearanceLayers.Children.Add(stackPanel2);
            appearanceLayers.Children.Add(appearanceCosmetics.EffectLayer);
            appearanceLayers.Children.Add(appearanceCosmetics.ProfileFrameLayer);previewCard.Child=appearanceLayers;
			TextBlock profileName = TextLine("Профиль Discord", 20.0, false);
			profileName.FontWeight = FontWeights.SemiBold;
			stackPanel3.Children.Add(profileName);
            stackPanel3.Children.Add(appearanceCosmetics.Badges);
			TextBlock previewHint = TextLine("Предпросмотр набора · изменения ещё не применены в Discord", 11.0, true);
			stackPanel3.Children.Add(previewHint);
			TextBlock description = TextLine("", 14.0, false);
			description.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
			stackPanel3.Children.Add(description);
			System.Windows.Controls.TextBox bio = Field(stackPanel, "bio", "Описание профиля", dictionary.ContainsKey("bio") ? dictionary["bio"] : "", (string v) =>
			{
			}, 190);
			bio.AcceptsReturn = true;
			bio.TextWrapping = TextWrapping.Wrap;
			bio.MinHeight = 84.0;
			bio.VerticalContentAlignment = VerticalAlignment.Top;
			TextBlock textBlock = TextLine("Цвет профиля", 13.0, true);
			textBlock.Margin = new Thickness(0.0, 10.0, 0.0, 6.0);
			stackPanel.Children.Add(textBlock);
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
			};
			stackPanel.Children.Add(wrapPanel);
			Border colorSample = new Border
			{
				Width = 36.0,
				Height = 36.0,
				CornerRadius = new CornerRadius(7.0),
				BorderThickness = new Thickness(1.0),
				BorderBrush = Brush("Line"),
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
			};
			wrapPanel.Children.Add(colorSample);
			System.Windows.Controls.TextBox colorInput = new System.Windows.Controls.TextBox
			{
				Text = (dictionary.ContainsKey("color") ? dictionary["color"] : "#ADC9BB"),
				MaxLength = 7,
				Width = 105.0,
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			AutomationProperties.SetName(colorInput, "Цвет профиля, HEX");
			Controls["color"] = colorInput;
			wrapPanel.Children.Add(colorInput);
			wrapPanel.Children.Add(BuildProfilePalette(colorInput, "#ADC9BB"));
			wrapPanel.Children.Add(ActionButton("Сбросить", () =>
			{
				colorInput.Text = "#ADC9BB";
			}));
			TextBlock colorHint = TextLine("", 12.0, true);
			stackPanel.Children.Add(colorHint);
			TextBlock avatarFile = TextLine("", 12.0, true);
			TextBlock bannerFile = TextLine("", 12.0, true);
			string shownAvatar = null;
			string shownBanner = null;
			int shownImageVersion = -1;
			System.Windows.Media.Brush savedAvatarBrush = null;
			System.Windows.Media.Brush savedBannerBrush = null;
			refreshAppearancePreview = () =>
			{
                var cosmeticData=accountProfile==null ? cosmeticsState.Imported : DiscordCosmetics.From(accountProfile);
                appearanceCosmetics.Update(cosmeticData,cosmeticsState);
                profileName.Background=(cosmeticData ?? new DiscordCosmetics()).NameplateBrush();
				bool flag = ProfileAccent.IsMatch(colorInput.Text);
				System.Windows.Media.Color color = (flag ? ((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colorInput.Text)) : ((SolidColorBrush)Brush("StudioChip")).Color);
				colorSample.Background = new SolidColorBrush(color);
				colorHint.Text = (flag ? "Цвет виден в основной части карточки под баннером." : "Формат цвета: #RRGGBB.");
				if (shownBanner != profileBanner || shownImageVersion != appearanceImageVersion)
				{
					shownBanner = profileBanner;
					savedBannerBrush = AppearanceImage(profileBanner);
				}
				if (shownAvatar != profileAvatar || shownImageVersion != appearanceImageVersion)
				{
					shownAvatar = profileAvatar;
					savedAvatarBrush = AppearanceImage(profileAvatar);
				}
				shownImageVersion = appearanceImageVersion;
				SolidColorBrush solidColorBrush = PaintProfile(color, profileName, description, previewHint);
				Border border = previewCard;
				System.Windows.Media.Brush background = (avatar.BorderBrush = solidColorBrush);
				border.Background = background;
				previewCard.BorderBrush = Brush("Line");
				banner.Background = savedBannerBrush ?? ((linkedDiscordBanner == null) ? Brush("Raised") : new ImageBrush(linkedDiscordBanner)
				{
					Stretch = Stretch.UniformToFill
				});
				avatar.Background = savedAvatarBrush ?? ((linkedDiscordAvatar == null) ? Brush("StudioChip") : new ImageBrush(linkedDiscordAvatar)
				{
					Stretch = Stretch.UniformToFill
				});
				avatar.Child = ((savedAvatarBrush == null && linkedDiscordAvatar == null) ? UiIcons.Create("Профиль", Brush("Ink"), 26.0) : null);
				description.Text = bio.Text;
				description.Visibility = (string.IsNullOrWhiteSpace(bio.Text) ? Visibility.Collapsed : Visibility.Visible);
				Discord.UserProfile userProfile = NowcastAccountClient.LinkedDiscord(accountProfile);
				profileName.Text = ((userProfile == null) ? "Профиль Discord" : DisplayMediaText(userProfile.Name, "Профиль Discord"));
				TextBlock textBlock2 = avatarFile;
				string text = ((!string.IsNullOrEmpty(profileAvatar)) ? System.IO.Path.GetFileName(profileAvatar) : ((linkedDiscordAvatar == null) ? "не выбран" : "из Discord"));
				textBlock2.Text = "Аватар: " + text;
				bannerFile.Text = "Баннер: " + ((!string.IsNullOrEmpty(profileBanner)) ? System.IO.Path.GetFileName(profileBanner) : ((linkedDiscordBanner == null) ? "не выбран" : "из Discord"));
			};
			bio.TextChanged += delegate
			{
				refreshAppearancePreview();
			};
			colorInput.TextChanged += delegate
			{
				refreshAppearancePreview();
			};
			WrapPanel wrapPanel2 = new WrapPanel
			{
				Margin = new Thickness(0.0, 6.0, 0.0, 6.0)
			};
			wrapPanel2.Children.Add(ActionButton("Аватар…", () =>
			{
				PickProfile(false);
			}));
			wrapPanel2.Children.Add(ActionButton("Баннер…", () =>
			{
				PickProfile(true);
			}));
			wrapPanel2.Children.Add(ActionButton("Убрать аватар", () =>
			{
				profileAvatar = "";
				refreshAppearancePreview();
			}));
			wrapPanel2.Children.Add(ActionButton("Убрать баннер", () =>
			{
				profileBanner = "";
				refreshAppearancePreview();
			}));
			stackPanel.Children.Add(wrapPanel2);
			stackPanel.Children.Add(avatarFile);
			stackPanel.Children.Add(bannerFile);
            SectionHeading(stackPanel,"Украшения профиля","Рамка, публичные значки и тег сервера импортируются через Discord. Свои эффекты видны только в Nowcast.");
            var cosmeticControls=new WrapPanel();
            cosmeticControls.Children.Add(ActionButton("Своя рамка PNG/GIF…",()=>PickCosmetic(false)));
            cosmeticControls.Children.Add(ActionButton("Рамка из Discord",()=> {cosmeticsState.DecorationFile=null;cosmeticsState.CatalogAvatarId=null;cosmeticsState.ShowDecoration=true;cosmeticsState.Save();RefreshCosmetics();}));
            cosmeticControls.Children.Add(ActionButton("Рамка профиля PNG/GIF…",()=>PickCosmetic("profile")));
            cosmeticControls.Children.Add(ActionButton("Убрать рамку профиля",()=> {cosmeticsState.ProfileFrameFile=null;cosmeticsState.CatalogFrameId=null;cosmeticsState.Save();RefreshCosmetics();}));
            cosmeticControls.Children.Add(ActionButton("Эффект PNG/GIF…",()=>PickCosmetic(true)));
            cosmeticControls.Children.Add(ActionButton("Убрать эффект",()=> {cosmeticsState.EffectFile=null;cosmeticsState.CatalogEffectId=null;cosmeticsState.Save();RefreshCosmetics();}));
            stackPanel.Children.Add(cosmeticControls);
            var showFrame=new System.Windows.Controls.CheckBox { Content="Показывать рамку аватара",IsChecked=cosmeticsState.ShowDecoration };
            cosmeticFrameSwitch=showFrame;
            showFrame.Loaded+=delegate {MoveSwitch(showFrame,false);};
            showFrame.Click+=delegate {cosmeticsState.ShowDecoration=showFrame.IsChecked==true;cosmeticsState.Save();MoveSwitch(showFrame,true);RefreshCosmetics();};
            stackPanel.Children.Add(showFrame);
            var showBadges=new System.Windows.Controls.CheckBox { Content="Показывать доступные значки и тег сервера",IsChecked=cosmeticsState.ShowBadges };
            showBadges.Loaded+=delegate {MoveSwitch(showBadges,false);};
            showBadges.Click+=delegate {cosmeticsState.ShowBadges=showBadges.IsChecked==true;cosmeticsState.Save();MoveSwitch(showBadges,true);RefreshCosmetics();};
            stackPanel.Children.Add(showBadges);
            stackPanel.Children.Add(TextLine("Для эффекта выбери прозрачный PNG/GIF до 8 МиБ. Названия значков зависят от публичных данных Discord; Nitro и буст не определяются по ним. Палитра плашки имени импортируется без её анимации.",12,true));
            stackPanel.Children.Add(TextLine("Из Discord автоматически импортируется рамка аватара. Рамку всей карточки и эффект профиля Discord не передаёт при входе: для них выбери файл. Эти украшения сохраняются и отображаются в Nowcast.",12,true));
			refreshAppearancePreview();
			SectionHeading(stackPanel, "Перенос в Discord", "Сохрани набор, затем открой настройки профиля в Discord.");
			WrapPanel wrapPanel3 = new WrapPanel
			{
				Margin = new Thickness(0.0, 7.0, 0.0, 22.0)
			};
			wrapPanel3.Children.Add(ActionButton("Сохранить набор", () =>
			{
				string text = ((System.Windows.Controls.TextBox)Controls["color"]).Text;
				if (!Regex.IsMatch(text, "^#[0-9a-fA-F]{6}$"))
				{
					throw new InvalidDataException("Укажи цвет в формате #RRGGBB.");
				}
				Atomic.Write(path, new JavaScriptSerializer().Serialize(new Dictionary<string, string>
				{
					{
						"bio",
						((System.Windows.Controls.TextBox)Controls["bio"]).Text
					},
					{ "color", text },
					{ "avatar", profileAvatar },
					{ "banner", profileBanner }
				}));
				Notify("Набор сохранён локально.");
			}, true));
			wrapPanel3.Children.Add(ActionButton("Скопировать описание", () =>
			{
				System.Windows.Clipboard.SetText(((System.Windows.Controls.TextBox)Controls["bio"]).Text);
				Notify("Описание скопировано.");
			}));
			wrapPanel3.Children.Add(ActionButton("Файлы набора", () =>
			{
				Open(Log.Folder);
			}));
			stackPanel.Children.Add(wrapPanel3);
			stackPanel.Children.Add(TextLine("В Discord: настройки пользователя → Профили. Вставь описание и выбери сохранённые изображения. Доступность баннера зависит от возможностей аккаунта Discord.", 12.0, true));
			SectionHeading(stackPanel, "Подготовка GIF", "Выбери исходник и сохрани GIF для Nowcast. Для обработки нужен FFmpeg.");
			StackPanel stackPanel4 = new StackPanel();
			stackPanel.Children.Add(stackPanel4);
			BuildGif(stackPanel4);
			Controls["proGifSection"] = stackPanel4;
            BuildStudioAppearance(stackPanel,previewCard,appearanceImport);
		}

		private void PickProfile(bool banner)
		{
			Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
			{
				Filter = UiLanguage.T("Изображения|*.png;*.jpg;*.jpeg;*.gif")
			};
			if (openFileDialog.ShowDialog(this) == true)
			{
				if (new FileInfo(openFileDialog.FileName).Length > 16777216)
				{
					throw new InvalidDataException("Выбери файл до 16 МиБ.");
				}
				string path = (banner ? "profile-banner" : "profile-avatar") + System.IO.Path.GetExtension(openFileDialog.FileName);
				File.Copy(openFileDialog.FileName, System.IO.Path.Combine(Log.Folder, path), true);
				if (banner)
				{
					profileBanner = path;
				}
				else
				{
					profileAvatar = path;
				}
				appearanceImageVersion++;
				if (refreshAppearancePreview != null)
				{
					refreshAppearancePreview();
				}
				Notify("Файл скопирован в папку данных. Сохрани набор.");
			}
		}

		private System.Windows.Media.Brush AppearanceImage(string file)
		{
			if (string.IsNullOrEmpty(file))
			{
				return null;
			}
			try
			{
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.DecodePixelWidth = 900;
				bitmapImage.UriSource = new Uri(System.IO.Path.Combine(Log.Folder, file), UriKind.Absolute);
				bitmapImage.EndInit();
				bitmapImage.Freeze();
				return new ImageBrush(bitmapImage)
				{
					Stretch = Stretch.UniformToFill
				};
			}
			catch (Exception)
			{
				return null;
			}
		}

		private static System.Windows.Media.Color ProfileColor(string hex, string fallback)
		{
			return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(ProfileAccent.IsMatch(hex ?? "") ? hex : fallback);
		}

		private static SolidColorBrush PaintProfile(System.Windows.Media.Color color, params TextBlock[] labels)
		{
			System.Windows.Media.Brush foreground = ((0.2126 * (double)color.ScR + 0.7152 * (double)color.ScG + 0.0722 * (double)color.ScB > 0.179) ? System.Windows.Media.Brushes.Black : System.Windows.Media.Brushes.White);
			for (int i = 0; i < labels.Length; i++)
			{
				labels[i].Foreground = foreground;
			}
			return new SolidColorBrush(color);
		}

		private System.Windows.Controls.Button BuildProfilePalette(System.Windows.Controls.TextBox target, string defaultColor)
		{
			System.Windows.Controls.Button trigger = ActionButton("Палитра…", () =>
			{
			});
			Popup popup = new Popup
			{
				PlacementTarget = trigger,
				Placement = PlacementMode.Bottom,
				AllowsTransparency = true,
				StaysOpen = false,
				VerticalOffset = 5.0
			};
			StackPanel stackPanel = new StackPanel
			{
				Width = 254.0
			};
			Border border = new Border
			{
				Child = stackPanel,
				Padding = new Thickness(12.0),
				CornerRadius = new CornerRadius(10.0),
				Background = Brush("Workspace"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0)
			};
			popup.Child = border;
			KeyboardNavigation.SetTabNavigation(stackPanel, KeyboardNavigationMode.Cycle);
			double hue = 0.0;
			double saturation = 1.0;
			double value = 1.0;
			bool syncing = false;
			SolidColorBrush planeColor = new SolidColorBrush(Colors.Red);
			Grid plane = new Grid
			{
				Height = 136.0,
				Background = planeColor,
				ClipToBounds = true,
				Cursor = System.Windows.Input.Cursors.Cross
			};
			plane.Children.Add(new Border
			{
				Background = new LinearGradientBrush(Colors.White, Colors.Transparent, 0.0),
				IsHitTestVisible = false
			});
			plane.Children.Add(new Border
			{
				Background = new LinearGradientBrush(System.Windows.Media.Color.FromArgb(0, 0, 0, 0), Colors.Black, 90.0),
				IsHitTestVisible = false
			});
			Ellipse cursor = new Ellipse
			{
				Width = 12.0,
				Height = 12.0,
				Stroke = System.Windows.Media.Brushes.White,
				StrokeThickness = 2.0,
				Fill = System.Windows.Media.Brushes.Transparent
			};
			Canvas canvas = new Canvas
			{
				IsHitTestVisible = false
			};
			canvas.Children.Add(cursor);
			plane.Children.Add(canvas);
			stackPanel.Children.Add(plane);
			LinearGradientBrush linearGradientBrush = new LinearGradientBrush
			{
				StartPoint = new System.Windows.Point(0.0, 0.5),
				EndPoint = new System.Windows.Point(1.0, 0.5)
			};
			for (int num = 0; num <= 6; num++)
			{
				linearGradientBrush.GradientStops.Add(new GradientStop(HsvColor(num * 60, 1.0, 1.0), (double)num / 6.0));
			}
			Slider hueSlider = new Slider
			{
				Minimum = 0.0,
				Maximum = 360.0,
				SmallChange = 1.0,
				LargeChange = 20.0,
				IsMoveToPointEnabled = true,
				Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
			};
			AutomationProperties.SetName(hueSlider, "Оттенок");
			stackPanel.Children.Add(new Border
			{
				Background = linearGradientBrush,
				CornerRadius = new CornerRadius(4.0),
				Height = 5.0,
				Margin = new Thickness(1.0, 9.0, 1.0, 0.0)
			});
			stackPanel.Children.Add(hueSlider);
			System.Windows.Controls.TextBox hex = new System.Windows.Controls.TextBox
			{
				MaxLength = 7,
				Margin = new Thickness(0.0, 6.0, 0.0, 8.0)
			};
			AutomationProperties.SetName(hex, "Цвет, HEX");
			stackPanel.Children.Add(hex);
			Action moveCursor = () =>
			{
				Canvas.SetLeft(cursor, Math.Max(0.0, Math.Min(plane.ActualWidth - cursor.Width, saturation * plane.ActualWidth - cursor.Width / 2.0)));
				Canvas.SetTop(cursor, Math.Max(0.0, Math.Min(plane.ActualHeight - cursor.Height, (1.0 - value) * plane.ActualHeight - cursor.Height / 2.0)));
			};
			Action applyPicker = () =>
			{
				System.Windows.Media.Color color2 = HsvColor(hue, saturation, value);
				syncing = true;
				System.Windows.Controls.TextBox textBox = hex;
				string text = (target.Text = string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", color2.R, color2.G, color2.B));
				textBox.Text = text;
				syncing = false;
				planeColor.Color = HsvColor(hue, 1.0, 1.0);
				moveCursor();
			};
			Action<string> readHex = (string text) =>
			{
				if (ProfileAccent.IsMatch(text))
				{
					System.Windows.Media.Color color2 = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(text);
					double num6 = (double)(int)color2.R / 255.0;
					double num7 = (double)(int)color2.G / 255.0;
					double num8 = (double)(int)color2.B / 255.0;
					value = Math.Max(num6, Math.Max(num7, num8));
					double num9 = value - Math.Min(num6, Math.Min(num7, num8));
					saturation = ((value > 0.0) ? (num9 / value) : 0.0);
					if (num9 > 0.0)
					{
						hue = 60.0 * ((value == num6) ? ((num7 - num8) / num9) : ((value == num7) ? ((num8 - num6) / num9 + 2.0) : ((num6 - num7) / num9 + 4.0)));
						if (hue < 0.0)
						{
							hue += 360.0;
						}
					}
					syncing = true;
					hueSlider.Value = hue;
					System.Windows.Controls.TextBox textBox = hex;
					string text2 = (target.Text = text.ToUpperInvariant());
					textBox.Text = text2;
					syncing = false;
					planeColor.Color = HsvColor(hue, 1.0, 1.0);
					moveCursor();
				}
			};
			Action<System.Windows.Point> pickPoint = (System.Windows.Point point) =>
			{
				if (!(plane.ActualWidth <= 0.0) && !(plane.ActualHeight <= 0.0))
				{
					saturation = ClampColor(point.X / plane.ActualWidth);
					value = 1.0 - ClampColor(point.Y / plane.ActualHeight);
					applyPicker();
				}
			};
			plane.MouseLeftButtonDown += (object s, MouseButtonEventArgs e) =>
			{
				plane.CaptureMouse();
				pickPoint(e.GetPosition(plane));
				e.Handled = true;
			};
			plane.MouseMove += (object s, System.Windows.Input.MouseEventArgs e) =>
			{
				if (plane.IsMouseCaptured)
				{
					pickPoint(e.GetPosition(plane));
				}
			};
			plane.MouseLeftButtonUp += (object s, MouseButtonEventArgs e) =>
			{
				if (plane.IsMouseCaptured)
				{
					plane.ReleaseMouseCapture();
				}
			};
			plane.SizeChanged += delegate
			{
				moveCursor();
			};
			hueSlider.ValueChanged += delegate
			{
				if (!syncing)
				{
					hue = hueSlider.Value;
					applyPicker();
				}
			};
			hex.TextChanged += delegate
			{
				if (!syncing && ProfileAccent.IsMatch(hex.Text))
				{
					int caretIndex = hex.CaretIndex;
					readHex(hex.Text);
					hex.CaretIndex = caretIndex;
				}
			};
			WrapPanel wrapPanel = new WrapPanel();
			string[] array = new string[6] { "#747078", "#1E1E22", "#5962A0", "#528C74", "#A39859", "#A95A63" };
			foreach (string color in array)
			{
				System.Windows.Controls.Button button = ActionButton("", () =>
				{
					readHex(color);
				});
				double num3 = (button.MinHeight = 28.0);
				double width = (button.Height = num3);
				button.Width = width;
				button.Padding = new Thickness(0.0);
				button.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
				button.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(color);
				button.ToolTip = color;
				AutomationProperties.SetName(button, "Цвет " + color);
				wrapPanel.Children.Add(button);
			}
			stackPanel.Children.Add(wrapPanel);
			trigger.Click += delegate
			{
				popup.IsOpen = !popup.IsOpen;
			};
			popup.Opened += delegate
			{
				readHex(ProfileAccent.IsMatch(target.Text) ? target.Text : defaultColor);
				hex.Focus();
			};
			border.PreviewKeyDown += (object s, System.Windows.Input.KeyEventArgs e) =>
			{
				if (e.Key == Key.Escape || e.Key == Key.Return)
				{
					popup.IsOpen = false;
					trigger.Focus();
					e.Handled = true;
				}
			};
			trigger.Unloaded += delegate
			{
				popup.IsOpen = false;
			};
			return trigger;
		}

		private static double ClampColor(double value)
		{
			return Math.Max(0.0, Math.Min(1.0, value));
		}

		private static System.Windows.Media.Color HsvColor(double hue, double saturation, double value)
		{
			double num = hue % 360.0 / 60.0;
			double num2 = value * saturation;
			double num3 = num2 * (1.0 - Math.Abs(num % 2.0 - 1.0));
			double num4 = value - num2;
			double num5;
			if (num < 1.0 || num >= 5.0)
			{
				num5 = num2;
			}
			else
			{
				num5 = ((num < 2.0 || num >= 4.0) ? num3 : 0.0);
			}
			double num6;
			if (num >= 1.0 && num < 3.0)
			{
				num6 = num2;
			}
			else
			{
				num6 = ((num < 1.0 || num < 4.0) ? num3 : 0.0);
			}
			double num7;
			if (num >= 3.0 && num < 5.0)
			{
				num7 = num2;
			}
			else
			{
				num7 = ((num >= 2.0) ? num3 : 0.0);
			}
			return System.Windows.Media.Color.FromRgb((byte)Math.Round(255.0 * (num5 + num4)), (byte)Math.Round(255.0 * (num6 + num4)), (byte)Math.Round(255.0 * (num7 + num4)));
		}

		private void BuildSettings()
		{
			StackPanel stackPanel = Page("Настройки");
			stackPanel.MaxWidth = 1050.0;
			stackPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
			settingsGrid = new UniformGrid
			{
				Columns = 1
			};
			stackPanel.Children.Add(settingsGrid);
			StackPanel stackPanel2 = SettingsCard("Оформление", "Discord", "Nowcast публикует активность через открытое настольное приложение Discord.");
			settingsDiscordStatus = TextLine("", 13.0, false);
			settingsDiscordStatus.Margin = new Thickness(0.0, 3.0, 0.0, 10.0);
			stackPanel2.Children.Add(settingsDiscordStatus);
			SettingsActions(stackPanel2, ActionButton("К активности", () =>
			{
				SelectSection("Активность");
			}), ActionButton("Подключить подробную активность…", OpenIntegrations));
			StackPanel stackPanel3 = SettingsCard("folder", "Данные и окно", "Мои статусы и настройки хранятся на этом компьютере. При закрытии окна Nowcast остаётся в трее.");
			AddWindowsStartupSwitch(stackPanel3);
			SettingsActions(stackPanel3, ActionButton("Папка данных", () =>
			{
				Open(Log.Folder);
			}), ActionButton("Свернуть в трей", HideToTray), ActionButton("Завершить Nowcast", Quit));
		}

		private void AddWindowsStartupSwitch(StackPanel storage)
		{
			var tray = new System.Windows.Controls.CheckBox
			{
				Content = "При входе в Windows запускать в трее",
				IsChecked = Settings.Load().StartInTray
			};
			tray.Loaded += delegate { MoveSwitch(tray, false); };
			tray.Click += delegate
			{
				var settings = Settings.Load();
				settings.StartInTray = tray.IsChecked == true;
				settings.Save();
				MoveSwitch(tray, true);
			};
			storage.Children.Add(tray);
			System.Windows.Controls.CheckBox box = new System.Windows.Controls.CheckBox
			{
				Content = "Запускать Nowcast при входе в Windows"
			};
			storage.Children.Add(box);
			try
			{
				box.IsChecked = WindowsStartup.Enabled();
			}
			catch (SecurityException)
			{
				box.IsEnabled = false;
			}
			box.Loaded += delegate
			{
				MoveSwitch(box, false);
			};
			box.Click += delegate
			{
				try
				{
					WindowsStartup.SetEnabled(box.IsChecked == true);
				}
				catch (Exception)
				{
					box.IsChecked = box.IsChecked != true;
					Notify("Windows не разрешила изменить автозапуск.", true);
				}
				MoveSwitch(box, true);
			};
		}

		private StackPanel SettingsCard(string icon, string label, string description)
		{
			Grid grid = new Grid();
			grid.RowDefinitions.Add(new RowDefinition());
			grid.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
			};
			Grid.SetRow(wrapPanel, 1);
			grid.Children.Add(wrapPanel);
			StackPanel stackPanel = new StackPanel
			{
				Tag = wrapPanel
			};
			grid.Children.Add(stackPanel);
			Border element = new Border
			{
				Background = Brush("Surface"),
				Padding = new Thickness(17.0),
				CornerRadius = new CornerRadius(11.0),
				Margin = new Thickness(0.0, 0.0, 12.0, 12.0),
				Child = grid
			};
			settingsGrid.Children.Add(element);
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				Margin = new Thickness(0.0, 0.0, 0.0, 7.0)
			};
			stackPanel2.Children.Add(new Border
			{
				Width = 30.0,
				Child = UiIcons.Create(icon, Brush("Signal"), 19.0)
			});
			TextBlock textBlock = TextLine(label, 17.0, false);
			textBlock.FontWeight = FontWeights.SemiBold;
			stackPanel2.Children.Add(textBlock);
			stackPanel.Children.Add(stackPanel2);
			TextBlock textBlock2 = TextLine(description, 13.0, true);
			textBlock2.MinHeight = 36.0;
			textBlock2.Margin = new Thickness(0.0, 0.0, 0.0, 12.0);
			stackPanel.Children.Add(textBlock2);
			return stackPanel;
		}

		private static void SettingsActions(StackPanel group, params System.Windows.Controls.Button[] buttons)
		{
			System.Windows.Controls.Panel panel = (System.Windows.Controls.Panel)group.Tag;
			foreach (System.Windows.Controls.Button element in buttons)
			{
				panel.Children.Add(element);
			}
		}

		private void BuildStatistics()
		{
			StackPanel stackPanel = Page("Статистика");
			stackPanel.MaxWidth = 760.0;
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 22.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(12.0)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			stackPanel.Children.Add(grid);
			usageTotal = StatTile(grid, 0, "Вся активность");
			usageOwn = StatTile(grid, 2, "Свой статус");
			SectionHeading(stackPanel, "Топ источников");
			stackPanel.Children.Add(usageSources = new StackPanel());
		}

		private TextBlock StatTile(Grid grid, int column, string label)
		{
			StackPanel stackPanel = new StackPanel();
			stackPanel.Children.Add(TextLine(label, 13.0, true));
			TextBlock textBlock = TextLine("", 22.0, false);
			textBlock.Margin = new Thickness(0.0, 7.0, 0.0, 0.0);
			stackPanel.Children.Add(textBlock);
			Border element = new Border
			{
				Child = stackPanel,
				Padding = new Thickness(16.0),
				CornerRadius = new CornerRadius(10.0),
				Background = Brush("Surface"),
				BorderBrush = Brush("Line"),
				BorderThickness = new Thickness(1.0)
			};
			Grid.SetColumn(element, column);
			grid.Children.Add(element);
			return textBlock;
		}

		private void PaintStatistics()
		{
			KeyValuePair<string, long>[] array = Engine.Usage.Snapshot();
			string text = Engine.Usage.Summary();
			string text2 = string.Join("\n", array.Select((KeyValuePair<string, long> x) => x.Key + "\t" + x.Value / 1000)) + text;
			if (!(usageRendered == text2))
			{
				usageRendered = text2;
				usageTotal.Text = ((array.Length == 0) ? text : UsageTime.Duration(array.Sum((KeyValuePair<string, long> x) => x.Value)));
				usageOwn.Text = UsageTime.Duration(array.Where((KeyValuePair<string, long> x) => x.Key == "Свой статус").Sum((KeyValuePair<string, long> x) => x.Value));
				KeyValuePair<string, long>[] array2 = array.Where((KeyValuePair<string, long> x) => x.Key != "Свой статус").ToArray();
				usageSources.Children.Clear();
				if (array2.Length == 0)
				{
					usageSources.Children.Add(TextLine("Пока нет данных от источников", 14.0, true));
				}
				KeyValuePair<string, long>[] array3 = array2;
				for (int num = 0; num < array3.Length; num++)
				{
					KeyValuePair<string, long> keyValuePair = array3[num];
					DockPanel dockPanel = new DockPanel();
					TextBlock element = TextLine(UsageTime.Duration(keyValuePair.Value), 13.0, true);
					DockPanel.SetDock(element, Dock.Right);
					dockPanel.Children.Add(element);
					dockPanel.Children.Add(TextLine(keyValuePair.Key, 14.0, false));
					usageSources.Children.Add(dockPanel);
					usageSources.Children.Add(new System.Windows.Controls.ProgressBar
					{
						Height = 5.0,
						Minimum = 0.0,
						Maximum = array2[0].Value,
						Value = keyValuePair.Value,
						Style = (Style)FindResource("DashboardProgress"),
						Foreground = Brush("Signal"),
						Background = Brush("Raised"),
						Margin = new Thickness(0.0, 5.0, 0.0, 14.0)
					});
				}
			}
		}

		private void ConfigureFrame()
		{
			WindowStyle = WindowStyle.None;
			ResizeMode = ResizeMode.CanResize;
			WindowChrome.SetWindowChrome(this, new WindowChrome
			{
				CaptionHeight = 32.0,
				ResizeBorderThickness = SystemParameters.WindowResizeBorderThickness,
				GlassFrameThickness = new Thickness(0.0),
				CornerRadius = new CornerRadius(0.0),
				UseAeroCaptionButtons = false
			});
			SourceInitialized += delegate
			{
				HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(WorkAreaHook);
			};
			UIElement element = (UIElement)Content;
			Content = null;
			Grid frame = new Grid
			{
				Background = Background
			};
			frame.RowDefinitions.Add(new RowDefinition
			{
				Height = new GridLength(32.0)
			});
			frame.RowDefinitions.Add(new RowDefinition());
			Grid grid = new Grid
			{
				ClipToBounds = true
			};
			grid.Children.Add(element);
			Grid.SetRow(grid, 1);
			frame.Children.Add(grid);
			ConfigureWindowMotion(grid);
			StackPanel stackPanel = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Right
			};
			frame.Children.Add(stackPanel);
			System.Windows.Controls.Button button = CaptionButton("Свернуть", "M5,12 L17,12");
			button.Click += delegate
			{
				SystemCommands.MinimizeWindow(this);
			};
			System.Windows.Controls.Button maximize = CaptionButton("Развернуть", "M5,5 L17,5 L17,17 L5,17 Z");
			maximize.Click += delegate
			{
				if (WindowState == WindowState.Maximized)
				{
					SystemCommands.RestoreWindow(this);
				}
				else
				{
					SystemCommands.MaximizeWindow(this);
				}
			};
			System.Windows.Controls.Button button2 = CaptionButton("Закрыть в трей", "M6,6 L16,16 M16,6 L6,16");
			button2.Click += delegate
			{
				SystemCommands.CloseWindow(this);
			};
			stackPanel.Children.Add(button);
			stackPanel.Children.Add(maximize);
			stackPanel.Children.Add(button2);
			StateChanged += delegate
			{
				bool flag = WindowState == WindowState.Maximized;
				maximize.ToolTip = (flag ? "Восстановить" : "Развернуть");
				AutomationProperties.SetName(maximize, (string)maximize.ToolTip);
				frame.Margin = new Thickness(0.0);
			};
			Controls["windowMinimize"] = button;
			Controls["windowMaximize"] = maximize;
			Controls["windowClose"] = button2;
			Content = frame;
		}

		[DllImport("user32.dll")]
		private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

		[DllImport("user32.dll")]
		private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

		private IntPtr WorkAreaHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
		{
			if (message == 561)
			{
				sizingWindow = true;
				resizeMotionTimer.Stop();
			}
			if (message == 562)
			{
				sizingWindow = false;
				resizeMotionTimer.Stop();
				if (!closingToTray)
				{
					SettleWindowSize();
				}
			}
			if (message != 36)
			{
				return IntPtr.Zero;
			}
			MonitorInfo info = new MonitorInfo
			{
				Size = Marshal.SizeOf(typeof(MonitorInfo))
			};
			if (!GetMonitorInfo(MonitorFromWindow(hwnd, 2u), ref info))
			{
				return IntPtr.Zero;
			}
			MinMaxInfo structure = (MinMaxInfo)Marshal.PtrToStructure(lParam, typeof(MinMaxInfo));
			structure.MaxPosition.X = info.Work.Left - info.Monitor.Left;
			structure.MaxPosition.Y = info.Work.Top - info.Monitor.Top;
			structure.MaxSize.X = info.Work.Right - info.Work.Left;
			structure.MaxSize.Y = info.Work.Bottom - info.Work.Top;
			Marshal.StructureToPtr(structure, lParam, false);
			handled = true;
			return IntPtr.Zero;
		}

		private System.Windows.Controls.Button CaptionButton(string name, string geometry)
		{
			Canvas canvas = new Canvas
			{
				Width = 22.0,
				Height = 22.0
			};
			canvas.Children.Add(new System.Windows.Shapes.Path
			{
				Data = Geometry.Parse(geometry),
				Stroke = Brush("Ink"),
				StrokeThickness = 1.2
			});
			System.Windows.Controls.Button button = new System.Windows.Controls.Button
			{
				Content = canvas,
				Width = 46.0,
				Height = 32.0,
				MinHeight = 32.0,
				Padding = new Thickness(0.0),
				BorderThickness = new Thickness(0.0),
				Background = System.Windows.Media.Brushes.Transparent,
				ToolTip = name
			};
			WindowChrome.SetIsHitTestVisibleInChrome(button, true);
			AutomationProperties.SetName(button, name);
			AttachMotion(button);
			button.MouseEnter += delegate
			{
				button.Background = Brush("Raised");
			};
			button.MouseLeave += delegate
			{
				button.Background = System.Windows.Media.Brushes.Transparent;
			};
			return button;
		}

		private void ConfigureWindowMotion(Grid surface)
		{
			windowSurface = surface;
			TransformGroup transformGroup = new TransformGroup();
			transformGroup.Children.Add(windowScale);
			transformGroup.Children.Add(windowShift);
			surface.RenderTransform = transformGroup;
			surface.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
			resizeMotionTimer.Tick += delegate
			{
				resizeMotionTimer.Stop();
				if (!sizingWindow && !closingToTray)
				{
					SettleWindowSize();
				}
			};
			SizeChanged += delegate
			{
				if (IsLoaded && MotionAllowed && !closingToTray)
				{
					resizeMotionTimer.Stop();
					resizeMotionTimer.Start();
				}
			};
		}

		private void ResetWindowMotion()
		{
			windowMotionVersion++;
			closingToTray = false;
			resizeMotionTimer.Stop();
			if (windowSurface != null)
			{
				windowSurface.BeginAnimation(UIElement.OpacityProperty, null);
				windowSurface.Opacity = 1.0;
				windowSurface.IsHitTestVisible = true;
				windowScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
				windowScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
				ScaleTransform scaleTransform = windowScale;
				double scaleX = (windowScale.ScaleY = 1.0);
				scaleTransform.ScaleX = scaleX;
				windowShift.BeginAnimation(TranslateTransform.YProperty, null);
				windowShift.Y = 0.0;
			}
		}

		private void WindowTween(Animatable target, DependencyProperty property, double from, double to, int milliseconds)
		{
			target.SetValue(property, to);
			target.BeginAnimation(property, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				},
				FillBehavior = FillBehavior.Stop
			}, HandoffBehavior.SnapshotAndReplace);
		}

		private void SettleWindowSize()
		{
			if (MotionAllowed && windowSurface != null)
			{
				WindowTween(windowScale, ScaleTransform.ScaleXProperty, 0.997, 1.0, 210);
				WindowTween(windowScale, ScaleTransform.ScaleYProperty, 0.997, 1.0, 210);
			}
		}

		private void AnimateCloseToTray()
		{
			if (closingToTray)
			{
				return;
			}
			if (!MotionAllowed || windowSurface == null)
			{
				HideToTray();
				return;
			}
			PersistDrafts();
			CloseDropdowns();
			StopMotion();
			resizeMotionTimer.Stop();
			closingToTray = true;
			int version = ++windowMotionVersion;
			uiTimer.Stop();
			Engine.InterfaceOpen = false;
			windowSurface.IsHitTestVisible = false;
			WindowTween(windowScale, ScaleTransform.ScaleXProperty, windowScale.ScaleX, 0.985, 160);
			WindowTween(windowScale, ScaleTransform.ScaleYProperty, windowScale.ScaleY, 0.985, 160);
			WindowTween(windowShift, TranslateTransform.YProperty, windowShift.Y, 7.0, 160);
			DoubleAnimation doubleAnimation = new DoubleAnimation(windowSurface.Opacity, 0.0, TimeSpan.FromMilliseconds(160.0))
			{
				EasingFunction = new QuadraticEase
				{
					EasingMode = EasingMode.EaseIn
				},
				FillBehavior = FillBehavior.Stop
			};
			doubleAnimation.Completed += delegate
			{
				if (version == windowMotionVersion && closingToTray && !quitting)
				{
					HideToTray();
				}
			};
			windowSurface.BeginAnimation(UIElement.OpacityProperty, doubleAnimation, HandoffBehavior.SnapshotAndReplace);
		}

		private void AnimateWindowRestore()
		{
			if (MotionAllowed && windowSurface != null)
			{
				WindowTween(windowScale, ScaleTransform.ScaleXProperty, 0.99, 1.0, 220);
				WindowTween(windowScale, ScaleTransform.ScaleYProperty, 0.99, 1.0, 220);
				WindowTween(windowShift, TranslateTransform.YProperty, 5.0, 0.0, 220);
				windowSurface.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.6, 1.0, TimeSpan.FromMilliseconds(180.0))
				{
					FillBehavior = FillBehavior.Stop
				}, HandoffBehavior.SnapshotAndReplace);
			}
		}

		private void CloseDropdowns()
		{
			foreach (FrameworkElement value in Controls.Values)
			{
				System.Windows.Controls.ComboBox comboBox = value as System.Windows.Controls.ComboBox;
				if (comboBox != null)
				{
					comboBox.IsDropDownOpen = false;
				}
			}
		}
	}
}




