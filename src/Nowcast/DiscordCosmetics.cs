using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Nowcast
{
    // Only public OAuth profile metadata, never Discord credentials or entitlements.
    public sealed class DiscordCosmetics
    {
        public string decoration_asset { get; set; }
        public long public_flags { get; set; }
        public string guild_id { get; set; }
        public string guild_tag { get; set; }
        public string guild_badge { get; set; }
        public string nameplate_palette { get; set; }

        internal static DiscordCosmetics From(Dictionary<string,object> profile)
        {
            object value;
            return profile != null && profile.TryGetValue("cosmetics",out value) ? value as DiscordCosmetics ?? new DiscordCosmetics() : new DiscordCosmetics();
        }
        internal string DecorationUrl
        {
            get { return Hash(decoration_asset) ? "https://cdn.discordapp.com/avatar-decoration-presets/"+decoration_asset+".png?size=256" : null; }
        }
        internal string GuildBadgeUrl
        {
            get { return Regex.IsMatch(guild_id ?? "", "^[0-9]{15,22}$") && Hash(guild_badge) && !string.IsNullOrEmpty(guild_tag)
                ? "https://cdn.discordapp.com/guild-tag-badges/"+guild_id+"/"+guild_badge+".png?size=32" : null; }
        }
        static bool Hash(string value) { return Regex.IsMatch(value ?? "", "^(a_)?[a-f0-9]{32}$"); }
        internal string[] Badges()
        {
            var badges=new List<string>();
            var bits=new int[]{0,1,2,3,6,7,8,9,14,17,18,22};
            var names=new string[]{"Discord Staff","Partner","HypeSquad Events","Bug Hunter","Bravery","Brilliance","Balance","Early Supporter","Bug Hunter II","Early Developer","Moderator Alumni","Active Developer"};
            for(int i=0;i<bits.Length;i++)if((public_flags & (1L<<bits[i]))!=0)badges.Add(names[i]);
            return badges.ToArray();
        }
        internal Brush NameplateBrush()
        {
            var palettes=new Dictionary<string,string>{ {"crimson","#A3344E"},{"berry","#873B75"},{"sky","#38769B"},{"teal","#287D81"},{"forest","#377346"},{"bubble_gum","#A85385"},{"violet","#724B9C"},{"cobalt","#405B9D"},{"clover","#668944"},{"lemon","#9B8539"},{"white","#777777"} };
            string color;
            return nameplate_palette!=null && palettes.TryGetValue(nameplate_palette,out color)
                ? (Brush)new LinearGradientBrush((Color)ColorConverter.ConvertFromString(color),Colors.Transparent,0) : Brushes.Transparent;
        }
    }

    internal sealed class CosmeticsState
    {
        public DiscordCosmetics Imported { get; set; }
        public string DecorationFile { get; set; }
        public string EffectFile { get; set; }
        public string ProfileFrameFile { get; set; }
        public string CatalogFrameId {get;set;}
        public string CatalogEffectId {get;set;}
        public string CatalogAvatarId {get;set;}
        public bool ShowDecoration { get; set; }
        public bool ShowBadges { get; set; }
        public CosmeticsState() { Imported=new DiscordCosmetics();ShowDecoration=ShowBadges=true; }
        static string PathName { get { return Path.Combine(Log.Folder,"cosmetics.json"); } }
        internal static CosmeticsState Load()
        {
            try { return File.Exists(PathName) ? new JavaScriptSerializer().Deserialize<CosmeticsState>(File.ReadAllText(PathName)) ?? new CosmeticsState() : new CosmeticsState(); }
            catch(Exception error) { Log.Write("Cosmetics settings: "+error.GetType().Name);return new CosmeticsState(); }
        }
        internal void Save() { Directory.CreateDirectory(Log.Folder);Atomic.Write(PathName,new JavaScriptSerializer().Serialize(this)); }
        internal static string LocalPath(string file)
        {
            return string.IsNullOrEmpty(file) || Path.GetFileName(file)!=file ? null : Path.Combine(Log.Folder,file);
        }
        internal static string ImportFile(string source,string slot)
        {
            if(new FileInfo(source).Length>8388608)throw new InvalidDataException("Выбери PNG/GIF до 8 МиБ.");
            var bytes=File.ReadAllBytes(source);
            Decode(bytes,4000000); // Validate before committing a selected file.
            var name="cosmetic-"+slot+"-"+Guid.NewGuid().ToString("N")+(GifImage.IsGif(bytes)?".gif":".png");
            Directory.CreateDirectory(Log.Folder);File.WriteAllBytes(Path.Combine(Log.Folder,name),bytes);return name;
        }
        internal static List<DiscordBannerMotion.Frame> Decode(byte[] bytes,int budget)
        {
            if(bytes.Length>8388608)throw new InvalidDataException("Image too large");
            using(var stream=new MemoryStream(bytes))using(var image=System.Drawing.Image.FromStream(stream))
                if(image.Width>4096 || image.Height>4096)throw new InvalidDataException("Image dimensions too large");
            return CatalogBannerPlayer.Decode(bytes,budget);
        }
    }

    // Separate transparent layers keep decorations outside the avatar's circular clip.
    internal sealed class CosmeticsPresenter
    {
        internal readonly Grid AvatarView=new Grid();
        internal readonly WrapPanel Badges=new WrapPanel { Margin=new Thickness(0,6,0,8) };
        internal readonly Border EffectLayer=new Border { IsHitTestVisible=false,Opacity=.7,Tag="ProfileEffectLayer" };
        internal readonly Border ProfileFrameLayer=new Border { IsHitTestVisible=false,Tag="ProfileFrameLayer" };
        readonly Border decoration=new Border { IsHitTestVisible=false,Tag="AvatarDecorationLayer" };
        readonly CatalogBannerPlayer framePlayer,effectPlayer,profileFramePlayer;
        readonly CatalogCosmeticPlayer catalogFrame,catalogEffect,catalogAvatar;
        string previous;
        internal CosmeticCatalogItem FrameItem;
        internal event Action FrameChanged;
        int version;
        static readonly HttpClient Http=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false }) { Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=2097152 };
        internal CosmeticsPresenter(Border avatar,double size,bool containProfileFrame=false)
        {
            AvatarView.Width=AvatarView.Height=size*1.2;
            AvatarView.HorizontalAlignment=HorizontalAlignment.Left;
            AvatarView.Margin=avatar.Margin;avatar.Margin=new Thickness(0);
            avatar.HorizontalAlignment=HorizontalAlignment.Center;avatar.VerticalAlignment=VerticalAlignment.Center;
            AvatarView.Children.Add(avatar);AvatarView.Children.Add(decoration);
            framePlayer=new CatalogBannerPlayer(decoration);effectPlayer=new CatalogBannerPlayer(EffectLayer);
            profileFramePlayer=new CatalogBannerPlayer(ProfileFrameLayer,Stretch.Fill);
            catalogFrame=new CatalogCosmeticPlayer(ProfileFrameLayer,containProfileFrame);catalogEffect=new CatalogCosmeticPlayer(EffectLayer);catalogAvatar=new CatalogCosmeticPlayer(decoration);
        }
        internal void Update(DiscordCosmetics data,CosmeticsState state)
        {
            data=data ?? new DiscordCosmetics();
            var key=new JavaScriptSerializer().Serialize(new { data,state.DecorationFile,state.EffectFile,state.ProfileFrameFile,state.CatalogFrameId,state.CatalogEffectId,state.CatalogAvatarId,state.ShowBadges,state.ShowDecoration });
            if(key==previous)return;previous=key;
            FrameItem=string.IsNullOrEmpty(state.CatalogFrameId)?null:CosmeticCatalog.Installed(state.CatalogFrameId);
            if(FrameChanged!=null)FrameChanged();
            int request=++version;
            framePlayer.Set(null);effectPlayer.Set(null);decoration.Background=null;EffectLayer.Background=null;
            profileFramePlayer.Set(null);ProfileFrameLayer.Background=null;
            Badges.Children.Clear();
            if(state.ShowBadges) {
                foreach(var name in data.Badges())Badges.Children.Add(Chip(name));
                if(!string.IsNullOrEmpty(data.guild_tag) && Regex.IsMatch(data.guild_id??"","^[0-9]{15,22}$")) {
                    var chip=Chip(data.guild_tag);chip.ToolTip="Тег сервера Discord · "+data.guild_tag;Badges.Children.Add(chip);
                    if(data.GuildBadgeUrl!=null)LoadBadge(chip,data.GuildBadgeUrl,request);
                }
            }
            Badges.Visibility=Badges.Children.Count==0 ? Visibility.Collapsed : Visibility.Visible;
            catalogFrame.Bind(state.CatalogFrameId);catalogEffect.Bind(state.CatalogEffectId);catalogAvatar.Bind(state.ShowDecoration?state.CatalogAvatarId:null);
            EffectLayer.Opacity=string.IsNullOrEmpty(state.CatalogEffectId)?.7:1;
            if(state.ShowDecoration&&string.IsNullOrEmpty(state.CatalogAvatarId))LoadLayer(framePlayer,decoration,CosmeticsState.LocalPath(state.DecorationFile),data.DecorationUrl,request,2000000);
            if(string.IsNullOrEmpty(state.CatalogEffectId))LoadLayer(effectPlayer,EffectLayer,CosmeticsState.LocalPath(state.EffectFile),null,request,8000000);
            if(string.IsNullOrEmpty(state.CatalogFrameId))LoadLayer(profileFramePlayer,ProfileFrameLayer,CosmeticsState.LocalPath(state.ProfileFrameFile),null,request,4000000);
        }
        static Border Chip(string name)
        {
            return new Border { CornerRadius=new CornerRadius(5),Background=new SolidColorBrush(Color.FromRgb(44,45,56)),Padding=new Thickness(6,3,6,3),Margin=new Thickness(0,0,4,4),ToolTip=name,
                Child=new TextBlock { Text=name,FontSize=10,Foreground=Brushes.White,TextWrapping=TextWrapping.NoWrap } };
        }
        async void LoadBadge(Border chip,string url,int request)
        {
            try {
                var bytes=await Http.GetByteArrayAsync(url);
                var frames=await Task.Run(()=>CosmeticsState.Decode(bytes,10000));
                chip.Dispatcher.Invoke(new Action(delegate {
                    if(request!=version)return;
                    var panel=new StackPanel { Orientation=Orientation.Horizontal };
                    panel.Children.Add(new Image { Source=frames[0].Image,Width=16,Height=16,Margin=new Thickness(0,0,4,0) });
                    var label=chip.Child;chip.Child=null;panel.Children.Add(label);chip.Child=panel;
                }));
            } catch(Exception error) { Log.Write("Guild badge: "+error.GetType().Name); }
        }
        async void LoadLayer(CatalogBannerPlayer player,Border target,string local,string url,int request,int budget)
        {
            if(local==null && url==null)return;
            try {
                var cache=local==null && url!=null ? Path.Combine(Log.Folder,"discord-frame-"+Path.GetFileName(new Uri(url).AbsolutePath)) : null;
                byte[] bytes=local!=null ? File.ReadAllBytes(local) : cache!=null && File.Exists(cache) ? File.ReadAllBytes(cache) : await Http.GetByteArrayAsync(url);
                var frames=await Task.Run(()=>CosmeticsState.Decode(bytes,budget));
                if(cache!=null && !File.Exists(cache)) {Directory.CreateDirectory(Log.Folder);File.WriteAllBytes(cache,bytes);}
                target.Dispatcher.Invoke(new Action(delegate { if(request==version)player.Set(frames); }));
            } catch(Exception error) { Log.Write("Profile cosmetic: "+error.GetType().Name); }
        }
    }
}
