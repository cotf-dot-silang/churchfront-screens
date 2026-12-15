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
[assembly: System.Reflection.AssemblyVersion("0.3.0.0")]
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
        if(args.Contains("--test")) {
            try {
            var p=new Presenter();if(!p.Title.StartsWith("COTF Screens"))return 10;
            p.editor.Text="Verse\r\nLine\r\n \r\nChorus\n\nEnd";
            p.Apply(); p.Move(1);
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
    void Bible(){
        DockPanel panel;
        var w=PanelWindow("Bible  /  Zefania XML",out panel);
        var load=Place(panel,new Button{Content="Import Zefania XML",Height=32},Dock.Top);
        var info=Place(panel,new TextBlock(),Dock.Top);
        var search=Place(panel,new TextBox{FontSize=18},Dock.Top);
        var add=Place(panel,new Button{Content="Append selected verses to draft • one slide per verse",Height=36},Dock.Bottom);
        var results=Place(panel,new ListBox{SelectionMode=SelectionMode.Extended,FontSize=16},Dock.Top);
        ScrollViewer.SetHorizontalScrollBarVisibility(results,ScrollBarVisibility.Disabled);
        var template=new DataTemplate();
        var block=new FrameworkElementFactory(typeof(TextBlock));
        block.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());
        block.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);template.VisualTree=block;results.ItemTemplate=template;
        Action refresh=()=>{
            info.Text=bible.Length+" verses loaded   /   Search reference or words   /   First 300 matches   /   Shift for range";
            results.ItemsSource=bible.Where(s=>s.IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0).Take(300).ToArray();
        };
        load.Click+=async(s,e)=>{
            var d=new OpenFileDialog{Filter="Zefania XML|*.xml"};
            if(d.ShowDialog(w)!=true)return;
            load.IsEnabled=false;add.IsEnabled=false;info.Text="Reading Bible…";
            string path=d.FileName;
            try{
                var data=await System.Threading.Tasks.Task.Run(()=>{using(var f=File.OpenRead(path))return ReadBible(f);});
                bible=data;search.Clear();w.Title="COTF Screens  •  Bible  /  "+Path.GetFileName(path);
            }catch(Exception ex){MessageBox.Show(ex.Message);}
            finally{load.IsEnabled=true;add.IsEnabled=true;refresh();}
        };
        search.TextChanged+=(s,e)=>refresh();refresh();
        add.Click+=(s,e)=>{
            if(results.SelectedItems.Count==0)return;
            AppendDraft(string.Join("\r\n\r\n",results.Items.Cast<string>().Where(x=>results.SelectedItems.Contains(x))));
            w.Close();
        };w.ShowDialog();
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
        slides=Parse(editor.Text);
        list.ItemsSource=slides.Select((s,i)=>(i+1)+"   "+s.Replace("\r","").Replace("\n"," / ")).ToArray();
        list.SelectedIndex=slides.Length>0?0:-1;
        Render();
    }
    void Move(int d){
        if(slides.Length==0)return;
        list.SelectedIndex=Math.Max(0,Math.Min(slides.Length-1,list.SelectedIndex+d));
        list.ScrollIntoView(list.SelectedItem);
    }
    void Render(){
        int i=list.SelectedIndex;
        if(live!=null)live.Text=blank?"":Current;
        if(video!=null)video.Visibility=blank?Visibility.Hidden:Visibility.Visible;
        if(notes!=null)notes.Text=(blank?"BLACKOUT\n":"")+Current+"\n\nNEXT\n"+(i>=0 && i+1<slides.Length?slides[i+1]:"—");
        status.Text=(output==null?"OFF AIR":blank?"BLACKOUT":"LIVE")+"     "+(i+1)+" / "+slides.Length+"     •     F5 output    F7 stage    F8 blackout    F9/F10 previous/next    Esc stop";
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
    void ShowLive(){if(output==null)output=Display(1,out live,true);blank=false;Render();}
    void Stage(){if(stage==null)stage=Display(2,out notes,false);else stage.Close();Render();}
    void Stop(){if(stage!=null)stage.Close();if(output!=null)output.Close();}
    void Keys(object sender,KeyEventArgs e){
        switch(e.Key){
            case Key.F5:ShowLive();break;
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
    WrapPanel tools=new WrapPanel();
    void Add(string name,Action a){
        var b=new Button {Content=name,Padding=new Thickness(12,8,12,8),Margin=new Thickness(3)};
        b.Background=new SolidColorBrush(name=="Go live"?Color.FromRgb(70,225,199):name=="Stop"?Color.FromRgb(255,176,164):Color.FromRgb(37,54,80));
        b.Foreground=name=="Go live"||name=="Stop"?Brushes.Black:Brushes.White;
        b.BorderThickness=new Thickness(0);b.FontWeight=FontWeights.SemiBold;
        b.Click+=(s,e)=>{try{a();}catch(Exception ex){MessageBox.Show(ex.Message);}};
        tools.Children.Add(b);
    }
    Presenter(){
        Title="COTF Screens  •  Worship Presentation";Width=1100;Height=700;
        Background=new SolidColorBrush(Color.FromRgb(15,27,48));
        var root=new DockPanel {Margin=new Thickness(14)}; Content=root;
        var mint=new SolidColorBrush(Color.FromRgb(70,225,199));
        var header=Place(root,new DockPanel{LastChildFill=false},Dock.Top);
        Place(header,new TextBlock{Text="COTF",FontSize=27,FontWeight=FontWeights.Bold,Foreground=mint},Dock.Left);
        Place(header,new TextBlock{Text="Screens",FontSize=27,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White},Dock.Left);
        Place(header,new TextBlock{Text="WORSHIP PRESENTATION     /     PREVIEW 0.3",Foreground=Brushes.LightBlue,VerticalAlignment=VerticalAlignment.Center},Dock.Right);
        DockPanel.SetDock(tools,Dock.Top);root.Children.Add(tools);
        DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);
        var hint=new TextBlock {Text="Separate slides with a blank line. Apply rebuilds the playlist from slide 1. Selecting a slide changes live output.",Foreground=Brushes.LightBlue,Margin=new Thickness(10)};
        DockPanel.SetDock(hint,Dock.Top);root.Children.Add(hint);
        var body=new System.Windows.Controls.Primitives.UniformGrid {Columns=2};root.Children.Add(body);
        body.Children.Add(editor);body.Children.Add(list);
        Add("Open text files",Open);Add("Save as",Save);Add("Apply",Apply);Add("Previous",()=>Move(-1));Add("Next",()=>Move(1));
        Add("Bible",Bible);Add("OpenAI",Assistant);
        Add("Go live",ShowLive);Add("Blackout",()=>{blank=!blank;Render();});Add("Stage",Stage);Add("Video",BackgroundVideo);Add("Stop",Stop);
        editor.Text="Welcome\n\nVerse 1\nType your lyrics here\n\nChorus\nType your chorus here";
        editor.TextChanged+=(s,e)=>dirty=true;
        list.SelectionChanged+=(s,e)=>Render();PreviewKeyDown+=Keys;
        Closing+=(s,e)=>{if(!Discard())e.Cancel=true;else Stop();};Apply();
    }
}
