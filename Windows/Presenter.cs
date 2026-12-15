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
            var p=new Presenter();
            p.editor.Text="Verse\r\nLine\r\n \r\nChorus\n\nEnd";
            p.Apply(); p.Move(1);
            return p.slides.Length==3 && p.Current=="Chorus" && Parse("").Length==0 ? 0 : 1;
        }
        return new Application().Run(new Presenter());
    }
    string Current {get{return list.SelectedIndex<0?"":slides[list.SelectedIndex];}}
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
        var w=new Window {Title=audience?"Audience":"Stage",Background=Brushes.Black,Content=grid,Width=640,Height=360,ShowActivated=false};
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
    bool Discard(){return !dirty || MessageBox.Show("Discard unsaved edits?","Screens",MessageBoxButton.YesNo)==MessageBoxResult.Yes;}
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
        b.Click+=(s,e)=>{try{a();}catch(Exception ex){MessageBox.Show(ex.Message);}};
        tools.Children.Add(b);
    }
    Presenter(){
        Title="Screens for Windows   /   Community preview 0.1";Width=1100;Height=700;
        Background=new SolidColorBrush(Color.FromRgb(18,28,49));
        var root=new DockPanel {Margin=new Thickness(14)}; Content=root;
        DockPanel.SetDock(tools,Dock.Top);root.Children.Add(tools);
        DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);
        var hint=new TextBlock {Text="Separate slides with a blank line. Apply rebuilds the playlist from slide 1. Selecting a slide changes live output.",Foreground=Brushes.LightBlue,Margin=new Thickness(10)};
        DockPanel.SetDock(hint,Dock.Top);root.Children.Add(hint);
        var body=new System.Windows.Controls.Primitives.UniformGrid {Columns=2};root.Children.Add(body);
        body.Children.Add(editor);body.Children.Add(list);
        Add("Open text files",Open);Add("Save as",Save);Add("Apply",Apply);Add("Previous",()=>Move(-1));Add("Next",()=>Move(1));
        Add("Go live",ShowLive);Add("Blackout",()=>{blank=!blank;Render();});Add("Stage",Stage);Add("Video",BackgroundVideo);Add("Stop",Stop);
        editor.Text="Welcome\n\nVerse 1\nType your lyrics here\n\nChorus\nType your chorus here";
        editor.TextChanged+=(s,e)=>dirty=true;
        list.SelectionChanged+=(s,e)=>Render();PreviewKeyDown+=Keys;
        Closing+=(s,e)=>{if(!Discard())e.Cancel=true;else Stop();};Apply();
    }
}
