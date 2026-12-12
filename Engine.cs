using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static class Bundle {
    public const string PacketUrl="https://raw.githubusercontent.com/EasyTier/EasyTier/v2.6.4/easytier/third_party/x86_64/Packet.dll";
    const string PacketHash="C7C03A87EAC7243CCBE331554624B18803010B740E311FC8CFDDB573096EACAC";
    public static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"TongYouLAN-2.6.4");
    public static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
    public static byte[] Hash(byte[] b){using(var h=SHA256.Create())return h.ComputeHash(b);}
    public static string Hex(byte[] b){return BitConverter.ToString(Hash(b)).Replace("-","");}
    static void Put(string dir,string name,byte[] bytes){
        var f=Path.Combine(dir,name);
        if(File.Exists(f)){
            if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)throw new IOException("组件文件路径异常。");
            if(Hex(File.ReadAllBytes(f))==Hex(bytes))return;
            throw new IOException(name+" 校验失败。关闭工具后，请移走组件目录再试。\n"+dir);
        }
        var tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
        try{ File.WriteAllBytes(tmp,bytes); File.Move(tmp,f); }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public static void Prepare(string dir){
        if((Directory.CreateDirectory(dir).Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("请检查组件目录。");
        using(var stream=Resource("package"))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
            foreach(var entry in zip.Entries){
                using(var input=entry.Open())using(var mem=new MemoryStream()){
                    input.CopyTo(mem); Put(dir,entry.Name,mem.ToArray());
                }
            }
        }
        var f=Path.Combine(dir,"Packet.dll");
        if(File.Exists(f)){
            if(Hex(File.ReadAllBytes(f))!=PacketHash || (File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Packet.dll 校验失败，请移走 "+f+" 后重新连接。");
            return;
        }
        var local=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Packet.dll");
        if(File.Exists(local)){
            byte[] file=File.ReadAllBytes(local);
            if(Hex(file)==PacketHash){Put(dir,"Packet.dll",file);return;}
        }
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        foreach(string url in new[]{PacketUrl,"https://cdn.jsdelivr.net/gh/EasyTier/EasyTier@v2.6.4/easytier/third_party/x86_64/Packet.dll"}){
            try{
                var request=WebRequest.CreateHttp(url);
                request.Timeout=10000;request.ReadWriteTimeout=10000;
                using(var response=request.GetResponse())using(var s=response.GetResponseStream())using(var m=new MemoryStream()){
                    var buf=new byte[32768];int n;
                    while((n=s.Read(buf,0,buf.Length))>0 && m.Length<300000)m.Write(buf,0,n);
                    var data=m.ToArray();
                    if(Hex(data)==PacketHash){Put(dir,"Packet.dll",data);return;}
                }
            }catch(WebException){}catch(IOException){}
        }
        throw new IOException("首次下载 Packet.dll 失败。请检查网络后重试，或参考使用说明，将对应文件放到 EXE 旁。");
    }
}
class Member {
    public string ipv4{get;set;} public string hostname{get;set;}
    public string cost{get;set;} public string lat_ms{get;set;}
}
class Room {
    const string Alphabet="23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    static byte[] Digest(string s){return Bundle.Hash(Encoding.ASCII.GetBytes(s));}
    public static string NewCode(){
        byte[] b=new byte[19];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);
        string core=new string(b.Select(x=>Alphabet[x&31]).ToArray());
        return Format(core+Alphabet[Digest(core)[0]&31]);
    }
    static string Format(string raw){return String.Join("-",Enumerable.Range(0,5).Select(i=>raw.Substring(4*i,4)));}
    public readonly string Code,Prefix,Network,Key,Address;
    public Room(string input,bool host){
        string s=new string(input.ToUpperInvariant().Where(c=>!Char.IsWhiteSpace(c)&&c!='-').ToArray());
        if(s.Length!=20 || s.Any(c=>!Alphabet.Contains(c)) || Alphabet[Digest(s.Substring(0,19))[0]&31]!=s[19])
            throw new ArgumentException("房间码有误，请复制完整的 5 组房间码。");
        Code=Format(s);
        var d=Digest("ty/subnet/"+s);
        Prefix="10."+(48+d[0]%160)+"."+(1+d[1]%253)+".";
        Network="ty-"+Bundle.Hex(Encoding.ASCII.GetBytes("ty/net/"+s)).Substring(0,28);
        Key=Bundle.Hex(Encoding.ASCII.GetBytes("ty/key/"+s));
        Address=Prefix+(host?1:2+BitConverter.ToUInt16(Guid.NewGuid().ToByteArray(),0)%253);
    }
    public void CheckNet(){
        var ip=IPAddress.Parse(Address).GetAddressBytes();
        foreach(var n in NetworkInterface.GetAllNetworkInterfaces().Where(i=>i.OperationalStatus==OperationalStatus.Up))
        foreach(var a in n.GetIPProperties().UnicastAddresses){
            if(a.Address.AddressFamily!=AddressFamily.InterNetwork || a.IPv4Mask==null)continue;
            var b=a.Address.GetAddressBytes(); var mask=a.IPv4Mask.GetAddressBytes();
            if(mask[0]==0)continue;
            if(Enumerable.Range(0,3).All(i=>(b[i]&mask[i])==(ip[i]&mask[i])))
                throw new IOException("房间网段与 "+n.Name+" 冲突。请房主重新创建房间。");
        }
    }
}
sealed class Tunnel : IDisposable {
    [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr a,string name);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetInformationJobObject(IntPtr job,int type,IntPtr info,uint length);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    IntPtr job; Process core; string rpc,dir;
    public Room room;
    public bool Alive{get{return core!=null&&!core.HasExited;}}
    public bool AdapterReady(){
        return NetworkInterface.GetAllNetworkInterfaces().Any(n=>n.OperationalStatus==OperationalStatus.Up &&
            n.GetIPProperties().UnicastAddresses.Any(a=>a.Address.ToString()==room.Address));
    }
    ProcessStartInfo Cmd(string name,string args){
        var p=new ProcessStartInfo(Path.Combine(dir,"easytier-"+name+".exe"),args);
        p.WorkingDirectory=dir;p.UseShellExecute=false;p.CreateNoWindow=true;
        p.RedirectStandardError=p.RedirectStandardOutput=true;p.StandardOutputEncoding=Encoding.UTF8;
        foreach(string k in p.EnvironmentVariables.Keys.Cast<string>().Where(k=>k.StartsWith("ET_",StringComparison.OrdinalIgnoreCase)).ToList())
            p.EnvironmentVariables.Remove(k);
        var sys=Environment.SystemDirectory;
        p.EnvironmentVariables["PATH"]=String.Join(";",sys,Environment.GetFolderPath(Environment.SpecialFolder.Windows),Path.Combine(sys,"Wbem"),Path.Combine(sys,@"WindowsPowerShell\v1.0"));
        return p;
    }
    public void Start(Room r,bool backup,bool enhanced,string folder){
        room=r;dir=folder;
        var port=new TcpListener(IPAddress.Loopback,0);port.Start();
        rpc="127.0.0.1:"+((IPEndPoint)port.LocalEndpoint).Port;port.Stop();
        string args="--network-name "+r.Network+" -i "+r.Address+"/24 --dev-name TongYouLAN --hostname TY-"+r.Address.Split('.')[3]+
            " --secure-mode true --private-mode true --disable-upnp --accept-dns false --manual-routes --relay-network-whitelist "+r.Network+
            " --bind-device false -l udp://0.0.0.0:0 tcp://0.0.0.0:0 -r "+rpc+" -p tcp://"+(backup?"dreamlife.indevs.in":"225284.xyz")+":11010"+
            (enhanced?" --enable-udp-broadcast-relay":"");
#if TEST
        args+=" --no-tun";
#endif
        var psi=Cmd("core",args);psi.EnvironmentVariables["ET_NETWORK_SECRET"]=r.Key;
        // x64 JOBOBJECT_EXTENDED_LIMIT_INFORMATION with KILL_ON_JOB_CLOSE.
        job=CreateJobObject(IntPtr.Zero,null);
        IntPtr limits=Marshal.AllocHGlobal(144);
        try{
            Marshal.Copy(new byte[144],0,limits,144);Marshal.WriteInt32(limits,16,0x2000);
            if(job==IntPtr.Zero||!SetInformationJobObject(job,9,limits,144))throw new IOException("无法初始化进程管理。");
        }finally{Marshal.FreeHGlobal(limits);}
        core=Process.Start(psi);
        core.BeginOutputReadLine();core.BeginErrorReadLine();
        if(!AssignProcessToJobObject(job,core.Handle))throw new IOException("无法管理联机进程，已取消启动。");
    }
    public async Task<Member[]> Read(){
        using(var cli=Process.Start(Cmd("cli","-p "+rpc+" -o json peer"))){
            cli.BeginErrorReadLine();
            var output=cli.StandardOutput.ReadToEndAsync();
            if(!await Task.Run(()=>cli.WaitForExit(3500))){try{cli.Kill();}catch{} throw new TimeoutException();}
            if(cli.ExitCode!=0)throw new IOException("正在等待组网引擎。");
            return new JavaScriptSerializer().Deserialize<Member[]>(await output);
        }
    }
    public void Dispose(){
        if(job!=IntPtr.Zero){CloseHandle(job);job=IntPtr.Zero;}
        if(core!=null){
            try{if(!core.WaitForExit(1300))core.Kill();}catch{}core.Dispose();core=null;
        }
    }
}
