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
[assembly: System.Reflection.AssemblyVersion("0.4.0.0")]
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
            var sample="<XMLBIBLE><BIBLEBOOK bname='Juan'><CHAPTER cnumber='3'><VERS vnumber='16'>Test <STYLE>text</STYLE><NOTE>skip</NOTE><BR/>here</VERS><VERS vnumber='17'>Next</VERS></CHAPTER></BIBLEBOOK></XMLBIBLE>";
            Func<string,string[]> read=x=>ReadBible(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(x)));
            p.bible=read(sample);
            if(p.bible.Length!=2||p.bible[0]!="Juan 3:16\r\nTest text here")return 2;
            try{p.bible=read("<broken>");return 3;}catch(XmlException){}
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
        var xml=new XmlDocument {XmlResolver=null};
        using(var reader=XmlReader.Create(stream,new XmlReaderSettings {
            DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64000000
        })) xml.Load(reader);
        if(xml.DocumentElement.LocalName!="XMLBIBLE") throw new InvalidDataException("Expected a Zefania XMLBIBLE document.");
        var rows=new System.Collections.Generic.List<string>();
        foreach(XmlElement book in xml.DocumentElement.SelectNodes("*[local-name()='BIBLEBOOK']")){
            string name=new[]{"bname","bsname","bnumber"}.Select(k=>book.GetAttribute(k)).FirstOrDefault(s=>!string.IsNullOrWhiteSpace(s));
            foreach(XmlElement ch in book.SelectNodes("*[local-name()='CHAPTER']"))
            foreach(XmlElement v in ch.SelectNodes("*[local-name()='VERS']")){
                foreach(XmlNode n in v.SelectNodes(".//*[local-name()='NOTE' or local-name()='XREF' or local-name()='BR']"))
                    n.ParentNode.ReplaceChild(xml.CreateTextNode(n.LocalName=="BR"?" ":""),n);
                string verse=Regex.Replace(v.InnerText,@"\s+"," ").Trim();
                if(verse.Length==0)continue;
                if(name==null||!ch.HasAttribute("cnumber")||!v.HasAttribute("vnumber"))throw new InvalidDataException("Missing verse reference.");
                rows.Add(name+" "+ch.GetAttribute("cnumber")+":"+v.GetAttribute("vnumber")+"\r\n"+verse);
            }
        }
        if(rows.Count==0)throw new InvalidDataException("No Zefania verses were found.");
        return rows.ToArray();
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
        w.Closed+=(s,e)=>{if(audience){video.Close();video=null;output=null;live=null;blank=true;}else{stage=null;notes=null;}Render();};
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
        if(d.ShowDialog()==true){video.Source=new Uri(d.FileName);video.Play();}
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
        var b=new Button{Content=title,Background=Ink(fill),Foreground=Ink(fill=="60E5C4"?"102A2D":"EDF3FD")};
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
    void Switch(bool showBible){
        scripture.Visibility=showBible?Visibility.Visible:Visibility.Collapsed;
        editPane.Visibility=showBible?Visibility.Collapsed:Visibility.Visible;
        editTab.Background=Ink(showBible?"303949":"245C68");
        bibleTab.Background=Ink(showBible?"245C68":"303949");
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
        if(live!=null)live.Text=blank?"":active;
        if(video!=null)video.Visibility=blank?Visibility.Hidden:Visibility.Visible;
        if(notes!=null)notes.Text=(blank?"BLACKOUT\n":"")+active+"\n\nNEXT\n"+next;
        cue.Text=Current;
        program.Text=running&&!blank?active:"";
        nextCue.Text=next.Length==0?"End of service":next;
        flag.Text=running?(blank?"●   BLACKOUT":"●   LIVE"):"○   OFF AIR";
        flag.Foreground=Ink(running?(blank?"FFC87F":"60E5C4"):"A3B3CA");
        counter.Text="SELECTED     "+(i+1)+"  /  "+slides.Length;
        status.Text=running?"F5   Send selected       F8   Blackout       F9 / F10   Change live slide       Esc   Stop":"F5   Go live       F7   Stage       F9 / F10   Previous / next       Esc   Stop";
    }
    void Bible(){
        var panel=scripture;
        var import=Row(panel,2);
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
            results.ItemsSource=bible.Where(x=>query.Length>0?x.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0:book(x)==(string)books.SelectedItem&&chapter(x)==(string)chapters.SelectedItem).Take(300).ToArray();
            if(results.Items.Count>0)results.ScrollIntoView(results.Items[0]);
        };
        chapters.SelectionChanged+=(s,e)=>{search.Clear();refresh();};
        books.SelectionChanged+=(s,e)=>{chapters.ItemsSource=bible.Where(x=>book(x)==(string)books.SelectedItem).Select(chapter).Distinct().ToArray();chapters.SelectedIndex=0;};
        search.TextChanged+=(s,e)=>refresh();
        var load=Btn(import,"Import XML",()=>{});
        load.Click+=async(s,e)=>{
            var d=new OpenFileDialog{Filter="Zefania XML|*.xml"};
            if(d.ShowDialog(this)!=true)return;
            load.IsEnabled=false;string path=d.FileName;
            try{
                var data=await System.Threading.Tasks.Task.Run(()=>{using(var f=File.OpenRead(path))return ReadBible(f);});
                bible=data;search.Clear();books.ItemsSource=bible.Select(book).Distinct().ToArray();books.SelectedIndex=0;
                info.Text=Path.GetFileName(path);refresh();
            }catch(Exception ex){MessageBox.Show(ex.Message);}
            finally{load.IsEnabled=true;}
        };
        Btn(bar,"Add selected verses to draft",()=>{
            if(results.SelectedItems.Count==0)return;
            AppendDraft(string.Join("\r\n\r\n",results.Items.Cast<string>().Where(x=>results.SelectedItems.Contains(x))));Switch(false);
        },"245C68");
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
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#83E7D6'/></Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='White'/></Trigger>
<Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.65'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='TextBox'><Setter Property='Background' Value='#101620'/><Setter Property='Foreground' Value='#EBF0FA'/><Setter Property='CaretBrush' Value='White'/><Setter Property='BorderBrush' Value='#334256'/></Style>
<Style TargetType='ListBox'><Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Foreground' Value='#DAE4F2'/></Style>
<Style TargetType='ListBoxItem'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
<Border Name='card' CornerRadius='5' Background='#262F3E' Padding='7,9' Margin='2,2' BorderThickness='1' BorderBrush='Transparent'>
<ContentPresenter/></Border>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='card' Property='Background' Value='#354256'/></Trigger>
<Trigger Property='IsSelected' Value='True'><Setter TargetName='card' Property='Background' Value='#1A4248'/><Setter TargetName='card' Property='BorderBrush' Value='#53CEBC'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate></Setter.Value></Setter></Style>
<DataTemplate DataType='{x:Type sys:String}' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:sys='clr-namespace:System;assembly=mscorlib'><TextBlock Text='{Binding}' TextWrapping='Wrap'/></DataTemplate>
</ResourceDictionary>");
        var head=Place(root,new DockPanel{LastChildFill=false},Dock.Top);
        Place(head,Label("COTF",21,"60E5C4"),Dock.Left);Place(head,Label("Screens",21),Dock.Left);
        Place(head,flag,Dock.Right);
        Place(head,Label("WORSHIP PRESENTATION    /    0.4",11,"8499B7"),Dock.Right);
        status.Foreground=Ink("A0B1CA");Place(root,status,Dock.Bottom);
        var grid=new Grid{Margin=new Thickness(7,0,7,0)};root.Children.Add(grid);
        foreach(int value in new[]{23,51,26})grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(value,GridUnitType.Star)});
        var left=Section(grid,0);var mid=Section(grid,1);var right=Section(grid,2);
        Place(left,Label("Service order",17),Dock.Top);
        var files=Row(left,2,Dock.Bottom);Btn(files,"Open files",Open);Btn(files,"Save as",Save);
        list.Margin=new Thickness(0);list.FontSize=14;ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);left.Children.Add(list);
        var tabs=Row(mid,3);editTab=Btn(tabs,"Slides",()=>Switch(false));bibleTab=Btn(tabs,"Bible",()=>Switch(true));Btn(tabs,"OpenAI",()=>{Assistant();Switch(false);});
        var work=new Grid();mid.Children.Add(work);work.Children.Add(editPane);work.Children.Add(scripture);
        Bible();Switch(false);
        counter.Foreground=Ink("80CFC4");Place(editPane,counter,Dock.Top);
        Place(editPane,Monitor(cue,156),Dock.Top);
        var apply=Row(editPane,2,Dock.Bottom);apply.Children.Add(dirtyLabel);Btn(apply,"Apply to service",Apply,"245C68");
        Place(editPane,Label("Slide editor     /     Leave a blank line between slides",12,"AABBD3"),Dock.Top);
        editor.FontSize=16;Place(editPane,editor,Dock.Top);
        Place(right,Label("Audience",17),Dock.Top);Place(right,Monitor(program,123),Dock.Top);
        var take=Row(right,1);Btn(take,"▶   Send live    F5",Take,"60E5C4");
        var moves=Row(right,2);Btn(moves,"‹   Previous",()=>Move(-1));Btn(moves,"Next   ›",()=>Move(1));
        var controls=Row(right,2,Dock.Bottom);Btn(controls,"Blackout",()=>{if(output!=null){blank=!blank;Render();}});Btn(controls,"Stop",Stop,"733D4B");
        var outputTools=Row(right,2,Dock.Bottom);Btn(outputTools,"Stage",Stage);Btn(outputTools,"Video",BackgroundVideo);
        Place(right,Label("UP NEXT",12,"9EAFC6"),Dock.Top);Place(right,Monitor(nextCue,103),Dock.Top);right.Children.Add(new Border());
        editor.Text="Welcome\nSunday worship\n\nOpening prayer\n\nPraise & worship\n\nScripture reading\n\nMessage\n\nClosing prayer";
        editor.TextChanged+=(s,e)=>{dirty=true;dirtyLabel.Text="Draft changed";};
        list.SelectionChanged+=(s,e)=>Render();PreviewKeyDown+=Keys;
        Closing+=(s,e)=>{if(!Discard())e.Cancel=true;else Stop();};Apply();
    }
}
