using System.Xml;
using System.Web.Script.Serialization;
// Independent Windows preview. Build with .github/workflows/windows.yml
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Screen = System.Windows.Forms.Screen;

[assembly: System.Reflection.AssemblyTitle("COTF Screens")]
[assembly: System.Reflection.AssemblyProduct("COTF Screens")]
[assembly: System.Reflection.AssemblyCompany("COTF Silang")]
[assembly: System.Reflection.AssemblyVersion("0.5.0.0")]
class Presenter : Window {
    TextBox editor = new TextBox {AcceptsReturn=true,TextWrapping=TextWrapping.Wrap, VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=19,Padding=new Thickness(12)};
    ListBox list = new ListBox {FontSize=17, Margin=new Thickness(8)};
    TextBlock status = new TextBlock {Foreground=Brushes.White,Margin=new Thickness(10)};
    string[] slides = new string[0];
    Window output, stage;
    TextBlock live, notes;
    MediaElement video;
    bool blank=true;
    string file;
    bool dirty;
    static string[] Parse(string s) {
        return Regex.Split(s.Trim(),@"\r?\n[ \t]*\r?\n(?:[ \t]*\r?\n)*").Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
    }
    [STAThread] public static int Main(string[] args) {
        if(args.Contains("--render")){new Presenter().Screenshot();return 0;}
        if(args.Contains("--test")) {
            try {
            var p=new Presenter();if(!p.Title.StartsWith("COTF Screens"))return 10;
            p.editor.Text="Verse\r\nLine\r\n \r\nChorus\n\nEnd";
            p.Apply(); p.Move(1);p.Switch(true);p.Switch(false);
            if(p.bible.Length<30000||!p.bible[0].StartsWith("Genesis 1:1"))return 14;
            var sample="<XMLBIBLE><BIBLEBOOK bname='Juan'><CHAPTER cnumber='3'><VERS vnumber='16'>Test <STYLE>text</STYLE><NOTE>skip</NOTE><BR/>here</VERS><VERS vnumber='17'>Next</VERS></CHAPTER></BIBLEBOOK></XMLBIBLE>";
            Func<string,string[]> read=x=>ReadBible(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(x)));
                        if(Lyrics("[Verse 1]\n[G]One\nTwo\n\n[Chorus]\nThree").Replace("\r","")!="One\nTwo\n\nThree")return 11;
            string big=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()+".xml");
            try{
                using(var writer=new StreamWriter(big)){
                    writer.Write("<XMLBIBLE>");
                    var block=new string(' ',65536);
                    for(int k=0;k<1024;k++)writer.Write("<!--"+block+"-->");
                    writer.Write(sample.Substring(10));
                }
                using(var f=File.OpenRead(big))if(ReadBible(f).Length!=2)return 12;
                File.WriteAllText(big,"<song><lyrics><verse name='v1'><lines>Hello<br/>world</lines></verse></lyrics></song>");
                if(ReadSong(big)!="Hello\r\nworld")return 13;
            }finally{File.Delete(big);}
p.bible=read(sample);
            if(p.bible.Length!=2||p.bible[0]!="Juan 3:16\r\nTest text here")return 2;
            try{p.bible=read("<XMLBIBLE><BIBLEBOOK>");return 3;}catch(XmlException){}
            try{read("<wrong/>");return 16;}catch(InvalidDataException){}
            if(p.bible.Length!=2)return 4;
            if(ResponseText("{\"output\":[{\"type\":\"message\",\"content\":[{\"type\":\"output_text\",\"text\":\"Welcome\"}]}]}")!="Welcome")return 5;
            p.AppendDraft(p.bible[0]);if(p.Current!="Chorus"||Parse(p.editor.Text).Length!=4)return 6;
            return p.slides.Length==3 && p.Current=="Chorus" && Parse("").Length==0 ? 0 : 1;
            } catch(Exception ex){File.WriteAllText(Path.Combine(Path.GetTempPath(),"Screens-test.log"),ex.ToString());return 9;}
        }
        return new Application().Run(new Presenter());
    }
    string Current {get{return list.SelectedIndex<0?"":slides[list.SelectedIndex];}}
    string[] bible = new string[0];
    static string[] ReadBible(Stream stream) {
        var rows=new System.Collections.Generic.List<string>();
        using(var r=XmlReader.Create(stream,new XmlReaderSettings{XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=0})){
            if(r.MoveToContent()!=XmlNodeType.Element||r.LocalName!="XMLBIBLE")throw new InvalidDataException("Expected a Zefania XMLBIBLE file.");
            string book=null,ch=null;
            while(r.Read()){
                if(r.NodeType==XmlNodeType.EndElement){
                    if(r.LocalName=="CHAPTER")ch=null;
                    if(r.LocalName=="BIBLEBOOK")book=null;
                }
                if(r.NodeType!=XmlNodeType.Element)continue;
                if(r.LocalName=="BIBLEBOOK"){
                    book=new[]{"bname","bsname","bnumber"}.Select(k=>r.GetAttribute(k)).FirstOrDefault(s=>!string.IsNullOrWhiteSpace(s));ch=null;
                }else if(r.LocalName=="CHAPTER")ch=r.GetAttribute("cnumber");
                else if(r.LocalName=="VERS"){
                    string number=r.GetAttribute("vnumber");
                    if(book==null||string.IsNullOrWhiteSpace(ch)||string.IsNullOrWhiteSpace(number))throw new InvalidDataException("Missing verse reference.");
                    var text=new System.Text.StringBuilder();
                    using(var verse=r.ReadSubtree()){
                        while(verse.Read()){
                            if(verse.NodeType==XmlNodeType.Element){
                                if(verse.LocalName=="NOTE"||verse.LocalName=="XREF"){
                                    using(var skip=verse.ReadSubtree()){}
                                }else if(verse.LocalName=="BR")text.Append(' ');
                            }else if(verse.NodeType==XmlNodeType.Text||verse.NodeType==XmlNodeType.CDATA||verse.NodeType==XmlNodeType.Whitespace||verse.NodeType==XmlNodeType.SignificantWhitespace)text.Append(verse.Value);
                        }
                    }
                    var value=Regex.Replace(text.ToString(),@"\s+"," ").Trim();
                    if(value.Length>0)rows.Add(book.Trim()+" "+ch+":"+number+"\r\n"+value);
                }
            }
        }
        if(rows.Count==0)throw new InvalidDataException("No Zefania verses found.");
        return rows.ToArray();
    }
    DockPanel songs=new DockPanel(),showPane=new DockPanel();
    Button songTab,showTab;
    static string LibraryRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"COTF Screens","Songs");
    TextBox songTitle=new TextBox(),words=new TextBox();

    bool songDirty;
    bool LeaveSong(){return !songDirty||MessageBox.Show("Discard unsaved changes to this song?","COTF Screens",MessageBoxButton.YesNo)==MessageBoxResult.Yes;}
    static string Lyrics(string source){
        var parts=source.Replace("\r","").Split('\n').Select(s=>s.Trim()).ToArray();
        var clean=new System.Collections.Generic.List<string>();
        foreach(var line in parts){
            if(Regex.IsMatch(line,@"^\{.*\}$|^\[(verse|chorus|bridge|intro|outro|tag|pre-?chorus|ending)[^\]]*\]$|^(Verse|Chorus|Bridge|Pre-?Chorus|Intro|Outro|Tag)(\s+\d+)?:?$",RegexOptions.IgnoreCase)){clean.Add("");continue;}
            clean.Add(Regex.Replace(line,@"\[[A-G][a-gA-G0-9#b/+()°Δø\-]*[a-z0-9#/]*\]",""));
        }
        return string.Join("\r\n\r\n",Parse(string.Join("\r\n",clean)));
    }
    static string ReadSong(string path){
        if(!path.EndsWith(".xml",StringComparison.OrdinalIgnoreCase))return File.ReadAllText(path);
        var doc=new XmlDocument{XmlResolver=null};
        using(var r=XmlReader.Create(path,new XmlReaderSettings{XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit}))doc.Load(r);
        var groups=new System.Collections.Generic.List<string>();
        foreach(XmlElement v in doc.SelectNodes("//*[local-name()='verse']")){
            var lines=new System.Collections.Generic.List<string>();
            foreach(XmlElement l in v.SelectNodes("*[local-name()='lines']")){
                foreach(XmlElement br in l.SelectNodes(".//*[local-name()='br']"))br.ParentNode.ReplaceChild(doc.CreateTextNode("\r\n"),br);
                foreach(XmlElement c in l.SelectNodes(".//*[local-name()='chord']"))c.ParentNode.ReplaceChild(doc.CreateTextNode("["+c.GetAttribute("name")+"]"),c);
                lines.Add(l.InnerText.Trim());
            }
            if(lines.Count>0)groups.Add(string.Join("\r\n",lines));
        }
        if(groups.Count==0)throw new InvalidDataException("No OpenLyrics verses found.");
        return string.Join("\r\n\r\n",groups);
    }
    void Songs(){
        var actions=Row(songs,3);
        var title=Place(songs,songTitle,Dock.Top);title.Padding=new Thickness(7);title.ToolTip="Song title";
        Place(songs,Label("Blank line = new slide. Inline chords such as [G] stay in the song file.",11,"E8C887"),Dock.Top);
        var body=new Grid();songs.Children.Add(body);
        body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(35,GridUnitType.Star)});
        body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(65,GridUnitType.Star)});
        var sidebar=new DockPanel();body.Children.Add(sidebar);
        var filter=Place(sidebar,new TextBox{Padding=new Thickness(6),ToolTip="Search titles"},Dock.Top);
        var library=new ListBox{DisplayMemberPath="Name"};sidebar.Children.Add(library);
        var right=new DockPanel();Grid.SetColumn(right,1);body.Children.Add(right);
        var bottom=Row(right,1,Dock.Bottom);
        words.Padding=new Thickness(9);words.FontSize=16;words.AcceptsReturn=true;words.TextWrapping=TextWrapping.Wrap;words.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        right.Children.Add(words);
        Action refresh=()=>{
            library.ItemsSource=Directory.Exists(LibraryRoot)?new DirectoryInfo(LibraryRoot).GetFiles("*.txt").Where(f=>f.Name.IndexOf(filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0).OrderBy(f=>f.Name).ToArray():null;
        };
        Action<string,string,string> set=(name,bodyText,path)=>{title.Text=name;words.Text=bodyText;songDirty=path==null&&bodyText.Length>0;};
        filter.TextChanged+=(s,e)=>refresh();
        title.TextChanged+=(s,e)=>songDirty=true;words.TextChanged+=(s,e)=>songDirty=true;
        library.SelectionChanged+=(s,e)=>{
            var f=library.SelectedItem as FileInfo;if(f==null)return;
            if(!LeaveSong()){library.SelectedIndex=-1;return;}
            try{set(Path.GetFileNameWithoutExtension(f.Name),File.ReadAllText(f.FullName),f.FullName);}catch(Exception x){MessageBox.Show(x.Message);}
        };
        Btn(actions,"New song",()=>{if(LeaveSong()){library.SelectedIndex=-1;set("","",null);title.Focus();}});
        Btn(actions,"Import song",()=>{
            var d=new OpenFileDialog{Filter="Lyrics, ChordPro or OpenLyrics|*.txt;*.cho;*.chordpro;*.pro;*.xml"};
            if(d.ShowDialog(this)!=true||!LeaveSong())return;
            string data=ReadSong(d.FileName);library.SelectedIndex=-1;set(Path.GetFileNameWithoutExtension(d.FileName),data,null);
        });
        Btn(actions,"Save song",()=>{
            string n=title.Text.Trim();
            if(n.Length==0||n.IndexOfAny(Path.GetInvalidFileNameChars())>=0||string.IsNullOrWhiteSpace(words.Text)){MessageBox.Show("Enter a valid song title and lyrics.");return;}
            Directory.CreateDirectory(LibraryRoot);
            string path=Path.Combine(LibraryRoot,n+".txt");
            if(File.Exists(path)&&MessageBox.Show("Replace "+n+" in this library?","COTF Screens",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            File.WriteAllText(path,words.Text);songDirty=false;refresh();
        });
        Btn(bottom,"Add lyrics to draft",()=>{string lyrics=Lyrics(words.Text);if(lyrics.Length>0){AppendDraft(lyrics);Switch(false);}},"956E2B");
        refresh();
    }
    Brush picture=Brushes.Black;
    DateTime? deadline;
    TextBox stageMemo=new TextBox();
    string StageClock(){
        var left=deadline.HasValue?deadline.Value-DateTime.Now:TimeSpan.Zero;
        return DateTime.Now.ToString("h:mm tt")+(deadline.HasValue?"     "+(left.TotalSeconds>0?((int)left.TotalMinutes).ToString("00")+":"+left.Seconds.ToString("00"):"TIME"):"");
    }
    void ShowTools(){
        Place(showPane,Label("Stage monitor   /   F7",17),Dock.Top);
        var timer=Row(showPane,4);
        var minutes=new TextBox{Text="10",Padding=new Thickness(7),ToolTip="Minutes"};timer.Children.Add(minutes);
        Btn(timer,"Start timer",()=>{int m;if(int.TryParse(minutes.Text,out m)&&m>0&&m<=1440)deadline=DateTime.Now.AddMinutes(m);else MessageBox.Show("Enter 1 to 1440 minutes.");});
        Btn(timer,"Reset",()=>deadline=null);Btn(timer,"Stage",Stage);
        var clock=Place(showPane,Label(StageClock(),22,"E8C887"),Dock.Top);
        Place(showPane,Label("Private stage notes",14),Dock.Top);
        stageMemo.Height=74;stageMemo.AcceptsReturn=true;stageMemo.TextWrapping=TextWrapping.Wrap;
        Place(showPane,stageMemo,Dock.Top);
        Place(showPane,Label("Audience background",14),Dock.Top);
        var media=Row(showPane,3);
        Btn(media,"Picture",()=>{
            if(output==null){MessageBox.Show("Start output with F5 first.");return;}
            var d=new OpenFileDialog{Filter="Pictures|*.jpg;*.jpeg;*.png;*.bmp"};
            if(d.ShowDialog(this)!=true)return;
            var img=new System.Windows.Media.Imaging.BitmapImage();img.BeginInit();img.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;img.UriSource=new Uri(d.FileName);img.EndInit();
            video.Close();picture=new ImageBrush(img){Stretch=Stretch.UniformToFill};Render();
        });
        Btn(media,"Video",BackgroundVideo);
        Btn(media,"Clear",()=>{if(output!=null){video.Close();picture=Brushes.Black;Render();}});
        var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        tick.Tick+=(s,e)=>{clock.Text=StageClock();if(notes!=null)Render();};tick.Start();
    }
    void AppendDraft(string value){
        if(string.IsNullOrWhiteSpace(value))return;
        editor.Text=(editor.Text.TrimEnd()+"\r\n\r\n"+value.Trim()).TrimStart();
        editor.CaretIndex=editor.Text.Length; editor.ScrollToEnd();
    }
    Window PanelWindow(string title,out DockPanel panel){
        panel=new DockPanel{Margin=new Thickness(16)};
        return new Window{Title="COTF Screens  •  "+title,Owner=this,Width=720,Height=540,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel};
    }
    T Place<T>(DockPanel panel,T element,Dock side) where T:FrameworkElement{
        element.Margin=new Thickness(4);DockPanel.SetDock(element,side);panel.Children.Add(element);return element;
    }
    static string ResponseText(string raw){
        var obj=new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(raw);
        var text=new System.Text.StringBuilder();
        foreach(System.Collections.Generic.Dictionary<string,object> item in (System.Collections.IEnumerable)obj["output"]){
            if((string)item["type"]!="message")continue;
            foreach(System.Collections.Generic.Dictionary<string,object> part in (System.Collections.IEnumerable)item["content"])if((string)part["type"]=="output_text")text.AppendLine((string)part["text"]);
        }
        if(text.Length==0)throw new InvalidDataException("No draft returned. Try a different request.");
        return text.ToString().Trim();
    }
    void Assistant(){
        DockPanel panel;
        var w=PanelWindow("OpenAI  /  Draft slides",out panel);
        Place(panel,new TextBlock{TextWrapping=TextWrapping.Wrap,Text="Only the prompt below is sent to OpenAI. API charges may apply. Use a personal API key for this request or set OPENAI_API_KEY. Check facts and Scripture before applying."},Dock.Top);
        var key=Place(panel,new PasswordBox{MaxLength=512,ToolTip="OpenAI API key (optional if configured in environment)"},Dock.Top);
        Place(panel,new TextBlock{Text="Prompt • e.g. Draft three welcome slides in Tagalog"},Dock.Top);
        var prompt=Place(panel,new TextBox{AcceptsReturn=true,Height=90,TextWrapping=TextWrapping.Wrap,MaxLength=8000},Dock.Top);
        var send=Place(panel,new Button{Content="Generate draft",Height=32},Dock.Top);
        var append=Place(panel,new Button{Content="Append reviewed draft to editor",Height=34,IsEnabled=false},Dock.Bottom);
        var result=Place(panel,new TextBox{TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Dock.Top);
        append.Click+=(s,e)=>{AppendDraft(result.Text);w.Close();};
        using(var client=new System.Net.WebClient()){
            client.Encoding=System.Text.Encoding.UTF8;
            w.Closed+=(s,e)=>client.CancelAsync();
            send.Click+=async(s,e)=>{
                var token=key.Password.Trim();key.Clear();
                if(token=="")token=Environment.GetEnvironmentVariable("OPENAI_API_KEY");
                if(string.IsNullOrWhiteSpace(token)||string.IsNullOrWhiteSpace(prompt.Text)){MessageBox.Show("Enter a key and a prompt.");return;}
                send.IsEnabled=false;append.IsEnabled=false;send.Content="Generating…";
                try{
                    client.Headers["Authorization"]="Bearer "+token;
                    client.Headers["Content-Type"]="application/json";
                    var body=new JavaScriptSerializer().Serialize(new{model=Environment.GetEnvironmentVariable("OPENAI_MODEL")??"gpt-4.1-mini",store=false,instructions="Draft short church presentation slides in the requested language. Plain text, one blank line between slides. Do not invent Scripture quotations. Use references only unless the user supplies exact wording.",input=prompt.Text,max_output_tokens=1600});
                    string raw=await client.UploadStringTaskAsync(new Uri("https://api.openai.com/v1/responses"),"POST",body);
                    result.Text=ResponseText(raw);append.IsEnabled=true;
                }catch(System.Net.WebException ex){
                    var http=ex.Response as System.Net.HttpWebResponse;
                    if(w.IsVisible)MessageBox.Show("Request failed "+(http==null?"":http.StatusCode.ToString())+". Check connection, API key, model and billing.");
                }catch(Exception){if(w.IsVisible)MessageBox.Show("Could not generate a draft.");}
                finally{client.Headers.Clear();send.Content="Generate draft";send.IsEnabled=true;}
            };
            w.ShowDialog();
        }
    }
    void Apply(){
        dirtyLabel.Text="Order updated";if(output!=null)airIndex=-1;slides=Parse(editor.Text);
        list.ItemsSource=slides.Select((s,i)=>(i+1).ToString("00")+"   "+s.Split('\n')[0].Trim()).ToArray();
        list.SelectedIndex=slides.Length>0?0:-1;
        Render();
    }
    void Move(int d){
        if(slides.Length==0)return;
        list.SelectedIndex=Math.Max(0,Math.Min(slides.Length-1,(output!=null&&airIndex>=0?airIndex:list.SelectedIndex)+d));
        list.ScrollIntoView(list.SelectedItem);if(output!=null){onAir=Current;airIndex=list.SelectedIndex;Render();}
    }
    Window Display(int index,out TextBlock label,bool audience) {
        var screens=Screen.AllScreens.OrderByDescending(s=>s.Primary).ToArray();
        bool external=index<screens.Length;
        var bounds=screens[external?index:0].Bounds;
        label=new TextBlock {Foreground=Brushes.White,FontSize=54,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,Width=1050};
        var grid=new Grid();
        if(audience){
            video=new MediaElement {LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,Stretch=Stretch.Uniform,IsMuted=true};
            video.MediaEnded+=(s,e)=>{video.Position=TimeSpan.Zero;video.Play();};
            video.MediaFailed+=(s,e)=>MessageBox.Show("Cannot play this video. Check the Windows codec.");
            grid.Children.Add(video);
        }
        grid.Children.Add(new Viewbox {Child=label,Margin=new Thickness(36)});
        var w=new Window {Title=audience?"COTF Screens  •  Audience":"COTF Screens  •  Stage",Background=Brushes.Black,Content=grid,Width=640,Height=360,ShowActivated=false};
        if(external){
            var t=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            w.WindowStyle=WindowStyle.None; w.ResizeMode=ResizeMode.NoResize;
            w.Left=bounds.Left*t.M11;w.Top=bounds.Top*t.M22;w.Width=bounds.Width*t.M11;w.Height=bounds.Height*t.M22;
        }
        w.PreviewKeyDown+=Keys;
        w.Closed+=(s,e)=>{if(audience){video.Close();picture=Brushes.Black;video=null;output=null;live=null;blank=true;}else{stage=null;notes=null;}Render();};
        w.Show();return w;
    }
    void Stage(){if(stage==null)stage=Display(2,out notes,false);else stage.Close();Render();}
    void Stop(){if(stage!=null)stage.Close();if(output!=null)output.Close();}
    void Keys(object sender,KeyEventArgs e){
        switch(e.Key){
            case Key.F5:Take();break;
            case Key.F7:Stage();break;
            case Key.F8:blank=!blank;Render();break;
            case Key.F9:Move(-1);break;
            case Key.F10:Move(1);break;
            case Key.Escape:Stop();break;
            default:return;
        } e.Handled=true;
    }
    bool Discard(){return !dirty || MessageBox.Show("Discard unsaved edits?","COTF Screens",MessageBoxButton.YesNo)==MessageBoxResult.Yes;}
    void Open(){
        var d=new OpenFileDialog {Filter="Text playlists|*.txt|All files|*.*",Multiselect=true};
        if(d.ShowDialog()!=true || !Discard())return;
        string text=string.Join("\r\n\r\n",d.FileNames.Select(f=>File.ReadAllText(f).Trim()));
        Stop();editor.Text=text;dirty=d.FileNames.Length>1;file=d.FileNames.Length==1?d.FileName:null;Apply();
    }
    void Save(){
        var d=new SaveFileDialog {Filter="Text playlist|*.txt",FileName=file??"Service.txt"};
        if(d.ShowDialog()==true){File.WriteAllText(d.FileName,editor.Text);file=d.FileName;dirty=false;}
    }
    void BackgroundVideo(){
        if(output==null){MessageBox.Show("Start output first with F5.");return;}
        var d=new OpenFileDialog {Filter="Background video|*.mp4;*.wmv;*.mov"};
        if(d.ShowDialog()==true){picture=Brushes.Black;Render();video.Source=new Uri(d.FileName);video.Play();}
    }
    string onAir="";
    int airIndex=-1;
    TextBlock cue=Label("",23),program=Label("",27),nextCue=Label("",27),counter=Label("",12),flag=Label("",12),dirtyLabel=Label("",12);
    DockPanel editPane=new DockPanel(), scripture=new DockPanel();
    Button editTab,bibleTab;
    static Brush Ink(string hex){return (Brush)new BrushConverter().ConvertFromString("#"+hex);}
    static TextBlock Label(string text,double size=13,string color="E6ECF5"){
        return new TextBlock{Text=text,FontSize=size,Foreground=Ink(color),FontWeight=FontWeights.SemiBold,Margin=new Thickness(6,7,6,7),TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
    }
    Button Btn(Panel p,string title,Action action,string fill="303949"){
        var b=new Button{Content=title,Background=Ink(fill),Foreground=Ink(fill=="956E2B"?"FFFFFF":"EDF3FD")};
        b.Click+=(s,e)=>{try{action();}catch(Exception err){MessageBox.Show(err.Message);}};
        p.Children.Add(b);return b;
    }
    System.Windows.Controls.Primitives.UniformGrid Row(DockPanel host,int n,Dock side=Dock.Top){
        return Place(host,new System.Windows.Controls.Primitives.UniformGrid{Columns=n,Rows=1},side);
    }
    DockPanel Section(Grid g,int index){
        var p=new DockPanel{Margin=new Thickness(7)};
        var card=new Border{Child=p,CornerRadius=new CornerRadius(10),Background=Ink("1A202C"),Margin=new Thickness(4)};
        Grid.SetColumn(card,index);g.Children.Add(card);return p;
    }
    Border Monitor(TextBlock txt,double height){
        txt.TextWrapping=TextWrapping.Wrap;txt.TextAlignment=TextAlignment.Center;txt.Width=360;txt.Foreground=Brushes.White;
        return new Border{Height=height,Padding=new Thickness(12),Background=Ink("080C13"),CornerRadius=new CornerRadius(7),Child=new Viewbox{Child=txt,Stretch=Stretch.Uniform}};
    }
    void Extra(DockPanel pane,Button tab){
        Switch(false);editPane.Visibility=Visibility.Collapsed;editTab.Background=Ink("303949");pane.Visibility=Visibility.Visible;tab.Background=Ink("956E2B");
    }
    void Switch(bool showBible){
        showPane.Visibility=songs.Visibility=Visibility.Collapsed;showTab.Background=songTab.Background=Ink("303949");
        scripture.Visibility=showBible?Visibility.Visible:Visibility.Collapsed;
        editPane.Visibility=showBible?Visibility.Collapsed:Visibility.Visible;
        editTab.Background=Ink(showBible?"303949":"956E2B");
        bibleTab.Background=Ink(showBible?"956E2B":"303949");
    }
    void Take(){
        onAir=Current;airIndex=list.SelectedIndex;
        if(output==null)output=Display(1,out live,true);
        blank=false;Render();
    }
    void Render(){
        int i=list.SelectedIndex;
        bool running=output!=null;
        int a=running?airIndex:i;
        string active=running?onAir:Current;
        string next=a>=0&&a+1<slides.Length?slides[a+1]:"";
        if(output!=null)output.Background=blank?Brushes.Black:picture; if(live!=null)live.Text=blank?"":active;
        if(video!=null)video.Visibility=blank?Visibility.Hidden:Visibility.Visible;
        if(notes!=null)notes.Text=StageClock()+"\n"+stageMemo.Text+"\n"+(blank?"BLACKOUT\n":"")+active+"\n\nNEXT\n"+next;
        cue.Text=Current;
        program.Text=running&&!blank?active:"";
        nextCue.Text=next.Length==0?"End of service":next;
        flag.Text=running?(blank?"●   BLACKOUT":"●   LIVE"):"○   OFF AIR";
        flag.Foreground=Ink(running?(blank?"FFC87F":"956E2B"):"A3B3CA");
        counter.Text="SELECTED     "+(i+1)+"  /  "+slides.Length;
        status.Text=running?"F5   Send selected       F8   Blackout       F9 / F10   Change live slide       Esc   Stop":"F5   Go live       F7   Stage       F9 / F10   Previous / next       Esc   Stop";
    }
    public class BookData {public string name{get;set;}public string[][] chapters{get;set;}}
    public class Volume {public BookData[] books{get;set;}}
    static string[] KingJames(){
        using(var s=typeof(Presenter).Assembly.GetManifestResourceStream("KJV.json"))
        using(var input=new StreamReader(s)){
            var source=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<Volume>(input.ReadToEnd());
            return source.books.SelectMany(b=>b.chapters.SelectMany((c,i)=>c.Select((v,j)=>b.name+" "+(i+1)+":"+(j+1)+"\r\n"+v))).ToArray();
        }
    }
    void Bible(){
        var panel=scripture;
        var import=Row(panel,3);
        var info=Label("Import a Zefania XML Bible",12,"AABDD4");
        import.Children.Add(info);
        var search=Place(panel,new TextBox{FontSize=15,Padding=new Thickness(9),ToolTip="Search by reference or words"},Dock.Top);
        var bar=Row(panel,1,Dock.Bottom);
        var columns=new Grid();
        foreach(int weight in new[]{27,17,56})columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weight,GridUnitType.Star)});
        var boxes=new ListBox[3];
        for(int i=0;i<3;i++){
            var col=new DockPanel();Grid.SetColumn(col,i);columns.Children.Add(col);
            Place(col,Label(new[]{"BOOK","CH.","VERSES"}[i],11,"92A8C2"),Dock.Top);
            var box=new ListBox{FontSize=13};boxes[i]=box;
            ScrollViewer.SetHorizontalScrollBarVisibility(box,ScrollBarVisibility.Disabled);col.Children.Add(box);
        }
        var books=boxes[0];var chapters=boxes[1];var results=boxes[2];results.SelectionMode=SelectionMode.Extended;
        panel.Children.Add(columns);
        Func<string,string> reference=x=>x.Split('\r')[0];
        Func<string,string> book=x=>reference(x).Substring(0,reference(x).LastIndexOf(' '));
        Func<string,string> chapter=x=>reference(x).Split(' ').Last().Split(':')[0];
        Action refresh=()=>{
            var query=search.Text.Trim();
            results.ItemsSource=bible.Where(x=>query.Length>0?x.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0:book(x)==(string)books.SelectedItem&&chapter(x)==(string)chapters.SelectedItem).ToArray();
            if(results.Items.Count>0)results.ScrollIntoView(results.Items[0]);
        };
        chapters.SelectionChanged+=(s,e)=>{search.Clear();refresh();};
        books.SelectionChanged+=(s,e)=>{chapters.ItemsSource=bible.Where(x=>book(x)==(string)books.SelectedItem).Select(chapter).Distinct().ToArray();chapters.SelectedIndex=0;};
        search.TextChanged+=(s,e)=>refresh();
        var kjv=KingJames();
        Action<string[],string> use=(data,name)=>{
            bible=data;search.Clear();books.ItemsSource=bible.Select(book).Distinct().ToArray();books.SelectedIndex=0;
            info.Text=name;refresh();
        };
        Btn(import,"KJV",()=>use(kjv,"King James Version"));
        use(kjv,"King James Version");
        var load=Btn(import,"Import XML",()=>{});
        load.Click+=async(s,e)=>{
            var d=new OpenFileDialog{Filter="Zefania XML|*.xml"};
            if(d.ShowDialog(this)!=true)return;
            load.IsEnabled=false;string path=d.FileName;
            try{
                var data=await System.Threading.Tasks.Task.Run(()=>{using(var f=File.OpenRead(path))return ReadBible(f);});
                use(data,Path.GetFileName(path));
            }catch(Exception ex){MessageBox.Show(ex.Message);}
            finally{load.IsEnabled=true;}
        };
        Btn(bar,"Add selected verses to draft",()=>{
            if(results.SelectedItems.Count==0)return;
            AppendDraft(string.Join("\r\n\r\n",results.Items.Cast<string>().Where(new System.Collections.Generic.HashSet<string>(results.SelectedItems.Cast<string>()).Contains)));Switch(false);
        },"956E2B");
    }
    void Screenshot(){
        var panel=(FrameworkElement)Content;
        panel.Measure(new Size(1080,650));panel.Arrange(new Rect(0,0,1080,650));panel.UpdateLayout();
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(1080,650,96,96,PixelFormats.Pbgra32);
        bitmap.Render(panel);
        var enc=new System.Windows.Media.Imaging.JpegBitmapEncoder{QualityLevel=82};
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using(var f=File.Create("preview.jpg"))enc.Save(f);
    }
    Presenter(){
        Title="COTF Screens   •   Worship Presentation";Width=1190;Height=755;MinWidth=960;MinHeight=630;
        Background=Ink("10141D");FontFamily=new FontFamily("Segoe UI");
        var root=new DockPanel{Background=Background};Content=root;
        root.Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
<Style TargetType='Button'>
<Setter Property='Height' Value='34'/><Setter Property='Margin' Value='3'/><Setter Property='FontWeight' Value='SemiBold'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
<Border Name='frame' Background='{TemplateBinding Background}' CornerRadius='6' BorderThickness='1' BorderBrush='Transparent'>
<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#E8C887'/></Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='White'/></Trigger>
<Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.65'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='TextBox'><Setter Property='Background' Value='#101620'/><Setter Property='Foreground' Value='#EBF0FA'/><Setter Property='CaretBrush' Value='White'/><Setter Property='BorderBrush' Value='#334256'/></Style>
<Style TargetType='ListBox'><Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Foreground' Value='#DAE4F2'/></Style>
<Style TargetType='ListBoxItem'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
<Border Name='card' CornerRadius='5' Background='#262F3E' Padding='7,9' Margin='2,2' BorderThickness='1' BorderBrush='Transparent'>
<ContentPresenter/></Border>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='card' Property='Background' Value='#354256'/></Trigger>
<Trigger Property='IsSelected' Value='True'><Setter TargetName='card' Property='Background' Value='#483A24'/><Setter TargetName='card' Property='BorderBrush' Value='#D1A65A'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate></Setter.Value></Setter></Style>
<DataTemplate DataType='{x:Type sys:String}' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:sys='clr-namespace:System;assembly=mscorlib'><TextBlock Text='{Binding}' TextWrapping='Wrap'/></DataTemplate>
</ResourceDictionary>");
        var head=Place(root,new DockPanel{LastChildFill=false},Dock.Top);
        Place(head,Label("COTF",21,"E8C887"),Dock.Left);Place(head,Label("Screens",21),Dock.Left);
        Place(head,flag,Dock.Right);
        Place(head,Label("WORSHIP PRESENTATION    /    0.5",11,"8499B7"),Dock.Right);
        status.Foreground=Ink("A0B1CA");Place(root,status,Dock.Bottom);
        var grid=new Grid{Margin=new Thickness(7,0,7,0)};root.Children.Add(grid);
        foreach(int value in new[]{23,51,26})grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(value,GridUnitType.Star)});
        var left=Section(grid,0);var mid=Section(grid,1);var right=Section(grid,2);
        Place(left,Label("Service order",17),Dock.Top);
        var files=Row(left,2,Dock.Bottom);Btn(files,"Open files",Open);Btn(files,"Save as",Save);
        list.Margin=new Thickness(0);list.FontSize=14;ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);left.Children.Add(list);
        var tabs=Row(mid,5);editTab=Btn(tabs,"Slides",()=>Switch(false));songTab=Btn(tabs,"Songs",()=>Extra(songs,songTab));showTab=Btn(tabs,"Stage & media",()=>Extra(showPane,showTab));bibleTab=Btn(tabs,"Bible",()=>Switch(true));Btn(tabs,"OpenAI",()=>{Assistant();Switch(false);});
        var work=new Grid();mid.Children.Add(work);work.Children.Add(editPane);work.Children.Add(scripture);work.Children.Add(songs);work.Children.Add(showPane);Songs();ShowTools();
        Bible();Switch(false);
        counter.Foreground=Ink("E8C887");Place(editPane,counter,Dock.Top);
        Place(editPane,Monitor(cue,156),Dock.Top);
        var apply=Row(editPane,2,Dock.Bottom);apply.Children.Add(dirtyLabel);Btn(apply,"Apply to service",Apply,"956E2B");
        Place(editPane,Label("Slide editor     /     Leave a blank line between slides",12,"AABBD3"),Dock.Top);
        editor.FontSize=16;Place(editPane,editor,Dock.Top);
        Place(right,Label("Audience",17),Dock.Top);Place(right,Monitor(program,123),Dock.Top);
        var take=Row(right,1);Btn(take,"▶   Send live    F5",Take,"956E2B");
        var moves=Row(right,2);Btn(moves,"‹   Previous",()=>Move(-1));Btn(moves,"Next   ›",()=>Move(1));
        var controls=Row(right,2,Dock.Bottom);Btn(controls,"Blackout",()=>{if(output!=null){blank=!blank;Render();}});Btn(controls,"Stop",Stop,"733D4B");
        var outputTools=Row(right,2,Dock.Bottom);Btn(outputTools,"Stage",Stage);Btn(outputTools,"Video",BackgroundVideo);
        Place(right,Label("UP NEXT",12,"9EAFC6"),Dock.Top);Place(right,Monitor(nextCue,103),Dock.Top);right.Children.Add(new Border());
        editor.Text="Welcome\nSunday worship\n\nOpening prayer\n\nPraise & worship\n\nScripture reading\n\nMessage\n\nClosing prayer";
        editor.TextChanged+=(s,e)=>{dirty=true;dirtyLabel.Text="Draft changed";};
        list.SelectionChanged+=(s,e)=>Render();PreviewKeyDown+=Keys;
        Closing+=(s,e)=>{if(!Discard()||!LeaveSong())e.Cancel=true;else Stop();};Apply();
    }
}
