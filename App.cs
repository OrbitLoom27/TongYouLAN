using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.IO;
[assembly: System.Reflection.AssemblyTitle("同游联机")]
[assembly: System.Reflection.AssemblyProduct("同游联机")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

class Client {
    public Window w;
    TextBlock badge,status,ip,count; Button join,create,copy,copyip; ComboBox line; CheckBox broadcast; TextBox code; StackPanel peers;
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2.5)};
    Tunnel tunnel;
    DateTime start;
    string created="";
    bool busy,closed;
    T Get<T>(string name) where T:class{return (T)w.FindName(name);}
    public Client(){
        using(var stream=Bundle.Resource("ui"))w=(Window)XamlReader.Load(stream);
        w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height-12);
        badge=Get<TextBlock>("Badge");status=Get<TextBlock>("Status");ip=Get<TextBlock>("IP");count=Get<TextBlock>("Count");
        join=Get<Button>("Join");create=Get<Button>("Create");copy=Get<Button>("Copy");copyip=Get<Button>("CopyIP");
        line=Get<ComboBox>("Line");broadcast=Get<CheckBox>("Broadcast");code=Get<TextBox>("Code");peers=Get<StackPanel>("Peers");
        code.TextChanged+=(s,e)=>{copy.IsEnabled=code.Text.Trim().Length>0;Get<TextBlock>("Hint").Visibility=copy.IsEnabled?Visibility.Collapsed:Visibility.Visible;};
        create.Click+=(s,e)=>{created=Room.NewCode();code.Text=created;Connect();};
        join.Click+=(s,e)=>{if(tunnel!=null)Stop("已断开。可保留房间码重新加入。");else Connect();};
        copy.Click+=(s,e)=>Copy(copy,code.Text,"复制");
        copyip.Click+=(s,e)=>Copy(copyip,ip.Text,"复制 IP");
        Get<Button>("Help").Click+=(s,e)=>Help();
        timer.Tick+=(s,e)=>Refresh();
        w.Closed+=(s,e)=>{closed=true;Stop("");};
        broadcast.Checked+=(s,e)=>{
            if(MessageBox.Show(w,"增强搜房将尝试加载 WinDivert 驱动，转发本机物理网卡上的 UDP 广播与组播，可能包含其他应用的信息。部分游戏的反作弊程序可能不兼容。\n\n仅在信任全部成员且游戏允许时使用。确定开启？","增强局域网搜房",MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No)!=MessageBoxResult.Yes)
                broadcast.IsChecked=false;
        };
    }
    async void Copy(Button b,string value,string label){
        try{Clipboard.SetText(value);b.Content="已复制";}catch{b.Content="请重试";}
        await Task.Delay(1300);b.Content=label;
    }
    void Help(){
        var t=new TextBox{Text=Info(),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            Background=Brushes.White,BorderThickness=new Thickness(0),Padding=new Thickness(22),FontSize=14,FontFamily=w.FontFamily,Foreground=w.Foreground};
        new Window{Title="同游联机 · 使用说明与组件",Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=570,Height=Math.Min(540,w.ActualHeight),Content=t}.ShowDialog();
    }
    static string Info(){using(var reader=new StreamReader(Bundle.Resource("help")))return reader.ReadToEnd();}
    void Editing(bool enabled){
        code.IsReadOnly=!enabled;create.IsEnabled=line.IsEnabled=broadcast.IsEnabled=enabled;
        join.Content=enabled?"加入房间":"断开连接";
        join.Background=new SolidColorBrush(enabled?Color.FromRgb(0,121,112):Color.FromRgb(173,59,47));
    }
    void Say(string state,string msg){badge.Text=state;status.Text=msg;}
    void Stop(string msg){
        timer.Stop();var old=tunnel;tunnel=null;if(old!=null)old.Dispose();
        Editing(true);join.IsEnabled=true;copyip.IsEnabled=false;ip.Text="—";peers.Children.Clear();count.Text="房间成员";Say("未连接",msg);
    }
    async void Connect(){
        if(tunnel!=null||!join.IsEnabled)return;
        try{
            var r=new Room(code.Text,false);
            if(created==r.Code)r=new Room(created,true);
            code.Text=r.Code;Editing(false);join.IsEnabled=false;
            Say("正在准备","正在校验组件。首次连接需联网获取 Packet.dll，请稍候…");
            await Task.Run(()=>{r.CheckNet();Bundle.Prepare(Bundle.Folder);});
            if(closed)return;
            tunnel=new Tunnel();
            tunnel.Start(r,line.SelectedIndex==1,broadcast.IsChecked==true,Bundle.Folder);
            start=DateTime.UtcNow;join.IsEnabled=true;Say("连接中","正在配置虚拟网卡并连接公共节点…");timer.Start();
        }catch(Exception ex){Stop(ex.Message);}
    }
    async void Refresh(){
        var t=tunnel;
        if(t==null||busy)return;
        if(!t.Alive){Stop("联机引擎已退出。请检查系统是否允许加载虚拟网卡，或关闭增强搜房后重试。");return;}
        busy=true;
        try{
            var ms=await t.Read();
            if(tunnel!=t)return;
            if(!t.AdapterReady()||!ms.Any(m=>m.cost=="Local"&&m.ipv4==t.room.Address)){
                copyip.IsEnabled=false;ip.Text="—";peers.Children.Clear();count.Text="房间成员";
                Say("网卡准备中","正在等待 Windows 虚拟网卡就绪…");
                if((DateTime.UtcNow-start).TotalSeconds>35)Stop("虚拟网卡未就绪。请检查 Wintun 驱动是否允许加载，再尝试连接。");
                return;
            }
            Show(ms,t.room);
        }catch{
            if(tunnel==t){Say("读取状态中","暂时无法读取联机状态，正在重试…");peers.Children.Clear();count.Text="房间成员";copyip.IsEnabled=false;ip.Text="—";}
        }finally{busy=false;}
    }
    public void Show(Member[] ms,Room r){
        var all=ms.Where(m=>m.ipv4!=null&&m.ipv4.StartsWith(r.Prefix)&&m.hostname!=null&&m.hostname.StartsWith("TY-")).OrderBy(m=>m.ipv4!=r.Prefix+"1").ThenBy(m=>m.ipv4).ToList();
        if(all.GroupBy(m=>m.ipv4).Any(g=>g.Count()>1)){Stop("检测到虚拟 IP 冲突，请用原房间码重新加入。");return;}
        ip.Text=r.Address;copyip.IsEnabled=true;peers.Children.Clear();count.Text="房间成员  ·  "+all.Count;
        foreach(var m in all){
            bool local=m.cost=="Local",direct=m.cost=="p2p";
            string name=(m.ipv4==r.Prefix+"1"?"建房者":"成员")+(local?"（我）":"");
            var row=new Grid{Margin=new Thickness(0,4,0,4)};
            row.Children.Add(new TextBlock{Text=name});
            row.Children.Add(new TextBlock{Text=m.ipv4,Margin=new Thickness(125,0,0,0),FontFamily=new FontFamily("Consolas"),FontSize=16,VerticalAlignment=VerticalAlignment.Center});
            row.Children.Add(new TextBlock{HorizontalAlignment=HorizontalAlignment.Right,Foreground=direct?Brushes.Teal:Brushes.SlateGray,
                Text=local?"本机":direct?"直连   "+m.lat_ms+" ms":line.SelectedIndex==1?"等待直连":"中继路径"});
            peers.Children.Add(row);
        }
        if(all.Any(m=>m.cost=="p2p"))Say("已建立直连","现在可进入游戏开房。若无法自动搜房，请使用游戏房主的虚拟 IP。");
        else if(all.Count>1)Say("已发现成员",line.SelectedIndex==1?"正在尝试直连。若一直未成功，请双方改用标准线路。":"目前显示中继路径，仍在尝试直连。实际能否进入请在游戏内确认。");
        else if(ms.Any(m=>m.cost=="p2p"&&!all.Contains(m)))Say("等待朋友","公共节点已连接。请确认朋友使用相同的房间码和线路。");
        else Say("连接中","还未连上公共节点。若持续 30 秒，请双方断开并切换到另一条线路。");
    }
    [STAThread] public static void Main(){
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\TongYouLAN_v1",out first)){
            if(!first){MessageBox.Show("同游联机已经打开。");return;}
            try{new Application().Run(new Client().w);}catch(Exception e){MessageBox.Show(e.Message,"同游联机");}
        }
    }
}
