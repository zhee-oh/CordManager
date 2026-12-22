using System;
using System.IO; using System.Linq; using System.Net;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

[assembly:System.Reflection.AssemblyVersion("5.0.0.0")]
partial class Manager : Form {
 const string PublicKey="<RSAKeyValue><Modulus>9Xe+29gAuKMvBj5vwihmzoWZW8khqefbrOokJ85d9rTGBXbv8DQUoMeCpiyw7gR4J9A9sYF5HXSfwPvhuwAKXaRokSOj63vXKEGdQ1f8PbscFf35znKUhB5VpaNjXmfI54g83X5MXxAhGjQbssQsdodD1eZ3OV9guQ+vdUvUNMwR/Zdadz5K/JA91jWJKZHg9o0ygPqZOQffH4f/PAAbaGvYR8BhJiky9c6tZ9PB4oO0mqEQ8mXYvDe42n5d2Xc+5vEQfQHRrcYSErd5SVJzEjz/1E6SKpPYf2xG22lVVQNItAn8mOk4CffpRQQAlXyrKcPxa6SXYRyofoDSCp8nhzfbgJJffrTgacjOMymg0qQLPL41kibDayUtWA0HJXJH6FM6r0JD8nCp5vG12B5w0LpB0UabYGY7uEfeMohSwraprckHZJVsSgaPtnbNt5GSB6kEotDatobE9r9O4ETqAvRN/LmbdWXIQQymCbSMdP0Zvv/ngHEiiBN3AEb+Rh49</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
 static readonly int build=System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.Major;
 static string Local(string file){return Path.Combine(home,file);}
 static byte[] ReadApp(byte[] data){
  if(data.Length<400||data.Length>16777216)throw new InvalidDataException("Invalid application size");
  using(var rsa=new RSACryptoServiceProvider(new CspParameters(24))){
   rsa.PersistKeyInCsp=false;
   rsa.FromXmlString(PublicKey);
   using(var sha=SHA256.Create()){
    if(!rsa.VerifyHash(sha.ComputeHash(data,384,data.Length-384),CryptoConfig.MapNameToOID("SHA256"),data.Take(384).ToArray()))
     throw new InvalidDataException("Application signature rejected");
   }
  }
  if(Encoding.ASCII.GetString(data,384,8)!="CORDAPP1"||data[396]!=77||data[397]!=90)
   throw new InvalidDataException("Invalid application package");
  int version=BitConverter.ToInt32(data,392);
  if(version<=build)return null;
  return data.Skip(396).ToArray();
 }
 static Process Launch(string exe,string args){
  return Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=false,WorkingDirectory=home});
 }
 static void SaveNew(string path,byte[] data){
  using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(data,0,data.Length);f.Flush(true);}
 }
 static string Prefix(string id){return Local("CordUpgrade-"+id);}
 static void StartUpgrade(byte[] signed){
  if(ReadApp(signed)==null)return;
  string exe=Application.ExecutablePath;
  if(!String.Equals(exe,Local("CordManager.exe"),StringComparison.OrdinalIgnoreCase))throw new IOException("Keep the filename CordManager.exe");
  string id=Guid.NewGuid().ToString("N"),p=Prefix(id);
  SaveNew(p+".cord",signed);
  File.Copy(exe,p+".exe");
  using(var started=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,"Local\\CordStart"+id)){
   using(var helper=Launch(p+".exe","--replace "+id+" "+Process.GetCurrentProcess().Id)){
    if(!started.WaitOne(10000))throw new IOException("Could not start the updater. Close other copies and try again.");
   }
  }
 }
 static void ReplaceApp(string id,int pid){
  string p=Prefix(id),exe=Local("CordManager.exe"),backup=Local("CordManager.previous.exe");
  if(!String.Equals(Application.ExecutablePath,p+".exe",StringComparison.OrdinalIgnoreCase))return;
  try{
   var signed=File.ReadAllBytes(p+".cord");
   var bytes=ReadApp(signed);
   if(bytes==null)return;
   SaveNew(p+".new",bytes);
   if(System.Reflection.AssemblyName.GetAssemblyName(p+".new").Version.Major!=BitConverter.ToInt32(signed,392))throw new InvalidDataException("Build mismatch");
   using(var parent=Process.GetProcessById(pid)){
    if(!String.Equals(parent.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase))return;
    using(var signal=System.Threading.EventWaitHandle.OpenExisting("Local\\CordStart"+id))signal.Set();
    if(!parent.WaitForExit(20000))return;
   }
   if(!File.ReadAllBytes(exe).SequenceEqual(File.ReadAllBytes(Application.ExecutablePath)))return;
   if(!File.ReadAllBytes(p+".new").SequenceEqual(bytes))throw new InvalidDataException("Staged update changed");
   using(var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,"Local\\CordReady"+id)){
    File.Replace(p+".new",exe,backup);
    try{
     if(!File.ReadAllBytes(exe).SequenceEqual(bytes))throw new InvalidDataException("Installed update changed");
     using(var child=Launch(exe,"--updated "+id)){
      var timer=Stopwatch.StartNew();
      while(!ready.WaitOne(150)){
       if(child.HasExited)throw new IOException("Startup failed");
       if(timer.ElapsedMilliseconds>45000){
        child.Kill();child.WaitForExit(5000);throw new IOException("Startup timed out");
       }
      }
     }
    }catch{
     File.Replace(backup,exe,null);
     Launch(exe,"--restored "+id);
    }
   }
  }finally{
   foreach(string suffix in new[]{".cord",".new"})try{File.Delete(p+suffix);}catch(IOException){}
  }
 }
 static bool Token(string s){return Regex.IsMatch(s,@"\A[0-9a-f]{32}\z");}
 static void Cleanup(string id){
  System.Threading.Tasks.Task.Run(delegate{
   for(int i=0;i<40;i++){
    try{File.Delete(Prefix(id)+".exe");return;}catch(IOException){}catch(UnauthorizedAccessException){}
    System.Threading.Thread.Sleep(250);
   }
  });
 }

 static string[] ids;
 static string[] old={"MikuNoHUD","MikuArms","MikuWraith","CordMic"};
 static string pattern="(?im)^[ \t]*\"{0}\"[ \t]+\"([01])\"";
 static string Vdf(string root){return Path.Combine(root,@"mods\mods.vdf");}
 static bool Valid(string root){return Path.IsPathRooted(root)&&File.Exists(Path.Combine(root,"r5apex.exe"))&&File.Exists(Vdf(root));}
 static bool On(string text,string id){return Regex.Match(text,String.Format(pattern,id)).Groups[1].Value=="1";}
 static string Update(string text,bool[] flags){
  Match m=Regex.Match(text,"(?im)^[ \t]*\"ModList\"\\s*\\{([^{}]*)\\}");
  if(!m.Success)throw new IOException("ModList missing in mods.vdf");
  string body=m.Groups[1].Value;
  string nl=text.Contains("\r\n")?"\r\n":"\n";

  var all=new List<string>(ids);all.AddRange(old);
  foreach(string id in all){
   int i=Array.IndexOf(ids,id);
   string val=i>=0&&flags[i]?"1":"0";
   Regex rx=new Regex(String.Format(pattern,id));
   if(rx.IsMatch(body))body=rx.Replace(body,x=>x.Value.Substring(0,x.Length-2)+val+"\"");
   else if(i>=0)body+=(body.EndsWith(nl)?"":nl)+"\t\""+id+"\"\t\t\""+val+"\""+nl;
  }
  return text.Substring(0,m.Groups[1].Index)+body+text.Substring(m.Groups[1].Index+m.Groups[1].Length);
 }
 static void SafeDir(string path){
  if(Directory.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Folder is a link: "+path);
 }
 static void RestoreWeapon(string root,string backup,Stack<Action> undo){
  var encoding=Encoding.GetEncoding(28591);
  string dir=Path.Combine(root,@"platform\scripts\weapons");
  foreach(string file in new[]{"melee_mc_sword.txt","mp_weapon_mc_sword_primary.txt"}){
   string path=Path.Combine(dir,file);
   if(!File.Exists(path))continue;
   SafeDir(Path.Combine(root,"platform"));SafeDir(Path.Combine(root,@"platform\scripts"));SafeDir(dir);
   if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException(path);
   string empty="\"mdl/weapons/empty_handed/w_empty_handed_human.rmdl\"";
   string mic="\"mdl/Weapons/minecraft_sword/w_minecraft_sword.rmdl\" // CordMic";
   string before=File.ReadAllText(path,encoding);
   string after=Regex.Replace(before,"(?m)^([ \\t]*\"playermodel\"[ \\t]+)"+Regex.Escape(mic)+"(?=[ \\t]*\\r?$)",m=>m.Groups[1].Value+empty);
   if(after==before)continue;
   if(!System.Linq.Enumerable.SequenceEqual(encoding.GetBytes(before),File.ReadAllBytes(path)))throw new IOException("Check file encoding: "+path);
   string tmp=Path.Combine(backup,file+".new"),original=Path.Combine(backup,file);
   File.WriteAllBytes(tmp,encoding.GetBytes(after));
   File.Replace(tmp,path,original);
   undo.Push(()=>File.Replace(original,path,null));
  }
 }
 public static string Apply(string root,bool[] flags){
  if(!Valid(root))throw new IOException("Choose the folder containing r5apex.exe and mods\\mods.vdf");
  if(Process.GetProcessesByName("r5apex").Length>0)throw new IOException("Close R5 Reloaded first.");
  string mods=Path.Combine(root,"mods"),v=Vdf(root);
  SafeDir(mods);
  byte[] bytes=File.ReadAllBytes(v);
  Encoding enc=new UTF8Encoding(bytes.Length>=3&&bytes[0]==239&&bytes[1]==187&&bytes[2]==191,true);
  string next=Update(File.ReadAllText(v,enc),flags);
  byte[] package=Array.Exists(flags,x=>x)?VerifiedPackage():null;
  string parent=Path.Combine(root,"CordBackups");SafeDir(parent);
  string backup=Path.Combine(parent,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
  Directory.CreateDirectory(backup);
  File.Copy(v,Path.Combine(backup,"mods.vdf"));
  string stage=Path.Combine(backup,"stage");
  if(package!=null)using(var zip=new ZipArchive(new MemoryStream(package,false),ZipArchiveMode.Read)){
   zip.ExtractToDirectory(stage);
  }
  string config=Path.Combine(backup,"new.vdf");
  File.WriteAllText(config,next,enc);
  var undo=new Stack<Action>();
  try{
   for(int i=0;i<ids.Length;i++){
    if(!flags[i])continue;
    string src=Path.Combine(stage,ids[i]),dst=Path.Combine(mods,ids[i]),prev=Path.Combine(backup,ids[i]);
    SafeDir(dst);
    if(Directory.GetFiles(src,"*",SearchOption.AllDirectories).Length<5)throw new IOException("Invalid package: "+ids[i]);
    if(Directory.Exists(dst)){
     Directory.Move(dst,prev);undo.Push(()=>Directory.Move(prev,dst));
    }
    Directory.Move(src,dst);undo.Push(()=>Directory.Move(dst,src));
   }
   if(!System.Linq.Enumerable.SequenceEqual(bytes,File.ReadAllBytes(v)))throw new IOException("mods.vdf changed. Reopen the app.");
   RestoreWeapon(root,backup,undo);
   File.Replace(config,v,null);
  }catch{
   while(undo.Count>0)undo.Pop()();
   throw;
  }
  try{Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}
  return backup;
 }

 static readonly string home=AppDomain.CurrentDomain.BaseDirectory;
 static readonly string active=Path.Combine(home,"Packages","release.cord");
 static Pack current;
 static void Use(Pack p){current=p;ids=p.keys;}
 static Manager(){Use(new Pack(File.ReadAllBytes(active)));}
 static byte[] VerifiedPackage(){
  var p=new Pack(File.ReadAllBytes(active));
  if(!System.Linq.Enumerable.SequenceEqual(p.raw,current.raw))throw new IOException("Reopen Cord Manager");
  return p.mods;
 }
 internal class Pack {
  internal byte[] raw,mods;
  internal string[][] rows;
  internal string[] keys,theme;
  internal int version;
  internal Dictionary<string,string> ui=new Dictionary<string,string>{
   {"Title","Cord Studio   /   R5 Reloaded"},
   {"Logo","CORD"},
   {"Brand","STUDIO"},
   {"Subtitle","R5 RELOADED"},
   {"Update","Update"},
   {"Checking","Checking GitHub…"},
   {"Updated","Updated to v"},
   {"Latest","Up to date"},
   {"Failed","Update failed"},
   {"Folder","GAME FOLDER"},
   {"Choose","Choose r5apex.exe"},
   {"Browse","Browse"},
   {"Collection","Collection"},
   {"Selected","SELECTED"},
   {"On","ON"},
   {"Off","OFF"},
   {"Hint","Close R5 before applying changes"},
   {"Missing","Select your LIVE folder"},
   {"Clear","Clear all"},
   {"Apply","Install / Apply"},
   {"Done","Done"},
   {"Backup","Backup"},
   {"Card","222A3A"},
   {"Muted","BAC5D8"},
   {"RowHeight","58"},
   {"Gap","7"},
   {"Layout","list"},
   {"Font","Segoe UI"},
   {"Background","solid"}
  };
  // Signed ZIP comment keeps the two-entry archive readable by earlier clients.
  void ReadStyle(byte[] data){
   int end=data.Length-22;
   while(end>=384 && end>=data.Length-65557){
    if(BitConverter.ToUInt32(data,end)==0x06054b50 && end+22+BitConverter.ToUInt16(data,end+20)==data.Length)break;
    end--;
   }
   Require(end>=384 && end>=data.Length-65557);
   if(end+22==data.Length)return;
   string style=new UTF8Encoding(false,true).GetString(data,end+22,data.Length-end-22);
   Require(style.StartsWith("CORD-UI-1\n",StringComparison.Ordinal));
   var seen=new HashSet<string>();
   foreach(string line in style.Substring(10).Split('\n')){
    if(line.Length==0)continue;
    int pos=line.IndexOf('=');
    Require(pos>0);
    string key=line.Substring(0,pos),value=line.Substring(pos+1).Trim();
    Require(ui.ContainsKey(key)&&seen.Add(key)&&value.Length>0&&value.Length<=96&&!value.Any(Char.IsControl));
    ui[key]=value;
   }
   foreach(string key in new[]{"Card","Muted"})Require(Regex.IsMatch(ui[key],"^[a-fA-F0-9]{6}$"));
   int height,gap;
   Require(int.TryParse(ui["RowHeight"],out height)&&height>=48&&height<=84);
   Require(int.TryParse(ui["Gap"],out gap)&&gap>=2&&gap<=16);
   Require(new[]{"list","grid"}.Contains(ui["Layout"]));
   Require(new[]{"Segoe UI","Arial","Tahoma"}.Contains(ui["Font"]));
   Require(new[]{"solid","gradient"}.Contains(ui["Background"]));
  }
  static void Require(bool ok){if(!ok)throw new InvalidDataException("Invalid update");}
  internal Pack(byte[] data){
   Require(data.Length>384 && data.Length<=134217728);
   raw=data;
   byte[] sig=new byte[384];Array.Copy(data,sig,384);
   using(var rsa=new RSACryptoServiceProvider(new CspParameters(24))){
    rsa.PersistKeyInCsp=false;
    rsa.FromXmlString(PublicKey);
    using(var sha=SHA256.Create())Require(rsa.VerifyHash(sha.ComputeHash(data,384,data.Length-384),CryptoConfig.MapNameToOID("SHA256"),sig));
   }
   ReadStyle(data);
   using(var z=new ZipArchive(new MemoryStream(data,384,data.Length-384),ZipArchiveMode.Read)){
    Require(z.Entries.Count==2 && z.GetEntry("catalog.txt").Length<65536 && z.GetEntry("mods.zip").Length<=134217728);
    using(var reader=new StreamReader(z.GetEntry("catalog.txt").Open())){
     theme=reader.ReadLine().Split('|');
     Require(theme.Length==5 && int.TryParse(theme[0],out version) && version>0);
     for(int i=1;i<=3;i++)Require(Regex.IsMatch(theme[i],"^[A-Fa-f0-9]{6}$"));
     var list=new List<string[]>();var names=new List<string>();
     string line;
     while((line=reader.ReadLine())!=null){
      if(line.Trim()=="")continue;
      var row=line.Split('|');
      Require(row.Length==4 && Regex.IsMatch(row[0],"^[A-Za-z][A-Za-z0-9_]{1,48}$") && !names.Exists(n=>String.Equals(n,row[0],StringComparison.OrdinalIgnoreCase)) && Array.IndexOf(old,row[0])<0);
      list.Add(row);names.Add(row[0]);
     }
     Require(names.Count>0 && names.Count<=100);
     rows=list.ToArray();keys=names.ToArray();
    }
    using(var ms=new MemoryStream()){using(var stream=z.GetEntry("mods.zip").Open())stream.CopyTo(ms);mods=ms.ToArray();}
   }
   using(var z=new ZipArchive(new MemoryStream(mods),ZipArchiveMode.Read)){
    var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    long total=0;
    foreach(var e in z.Entries){
     string name=e.FullName;
     Require(seen.Add(name) && Array.IndexOf(keys,name.Split('/')[0])>=0 && Regex.IsMatch(name,@"^[A-Za-z0-9_]+/(mod\.vdf|paks/Win64/(preload\.rson|[a-zA-Z0-9_-]+\.(rpak|starpak|starmap)))\z"));
     Require(e.Length<=268435456 && (total+=e.Length)<=536870912);
    }
    foreach(string id in keys){
     Require(seen.Contains(id+"/mod.vdf") && seen.Contains(id+"/paks/Win64/preload.rson"));
     foreach(string ext in new[]{".rpak",".starpak",".starmap"})Require(seen.Any(x=>x.StartsWith(id+"/") && x.EndsWith(ext)));
    }
   }
  }
 }
 internal static bool Upgrade(byte[] data,string root){
  var next=new Pack(data);
  if(next.version<=current.version)return false;
  foreach(string id in ids)if(Array.IndexOf(next.keys,id)<0)throw new IOException("Missing model: "+id);
  var previous=current;
  string tmp=active+Guid.NewGuid().ToString("N"),bak=active+".previous";
  File.WriteAllBytes(tmp,data);
  File.Replace(tmp,active,bak);
  try{
   Use(next);
   if(Valid(root)){
    string text=File.ReadAllText(Vdf(root));
    bool[] flags=Array.ConvertAll(ids,id=>previous.keys.Contains(id)&&On(text,id));
    if(Array.Exists(flags,x=>x))Apply(root,flags);
   }
  }catch{Use(previous);File.Replace(bak,active,null);throw;}
  return true;
 }

 const string feed="https://raw.githubusercontent.com/zhee-oh/CordManager/main/release.cord";
 static byte[] Fetch(bool app=false){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var r=(HttpWebRequest)WebRequest.Create(app?feed.Replace("release.cord","app.cord"):feed);
  r.Timeout=30000;r.ReadWriteTimeout=30000;r.AllowAutoRedirect=false;
  using(var response=(HttpWebResponse)r.GetResponse())
  using(var stream=response.GetResponseStream())
  using(var ms=new MemoryStream()){
   if(response.StatusCode!=HttpStatusCode.OK)throw new IOException("GitHub unavailable");
   var buf=new byte[65536];int n;
   while((n=stream.Read(buf,0,buf.Length))>0){
    if(ms.Length+n>(app?16777216:134217728))throw new IOException("Package too large");
    ms.Write(buf,0,n);
   }
   return ms.ToArray();
  }
 }
 string root="";
 bool busy;
 CheckBox[] checks;
 Color mint,purple,card=Color.FromArgb(34,42,58),muted=Color.FromArgb(186,197,216);
 Label count,status;
 Label LabelAt(Control c,string text,int x,int y,int w,int h,float size,Color color,bool bold=false){
  var l=new Label{BackColor=Color.Transparent,Text=text,Bounds=new Rectangle(x,y,w,h),ForeColor=color,Font=new Font(Caption("Font"),size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
  c.Controls.Add(l);return l;
 }
 void ButtonAt(string text,int x,int y,int w,EventHandler click,bool primary=false){
  var b=new Button{UseMnemonic=false,Text=text,Bounds=new Rectangle(x,y,w,42),BackColor=primary?mint:card,ForeColor=primary?Color.Black:Color.White,Font=new Font(Caption("Font"),10,FontStyle.Bold),FlatStyle=FlatStyle.Flat};
  b.FlatAppearance.BorderSize=0;b.Click+=click;Controls.Add(b);
 }
 string Caption(string key){return current.ui[key];}
 void Counter(){count.Text=checks.Count(c=>c.Checked)+" / "+ids.Length+"   "+Caption("Selected");}
 void Draw(){
  SuspendLayout();
  while(Controls.Count>0)Controls[0].Dispose();
  mint=ColorTranslator.FromHtml("#"+current.theme[1]);purple=ColorTranslator.FromHtml("#"+current.theme[3]);BackColor=ColorTranslator.FromHtml("#"+current.theme[2]);
  Text=Caption("Title");
  card=ColorTranslator.FromHtml("#"+Caption("Card"));
  muted=ColorTranslator.FromHtml("#"+Caption("Muted"));
  var oldImage=BackgroundImage;
  BackgroundImage=null;
  if(oldImage!=null)oldImage.Dispose();
  if(Caption("Background")=="gradient"){
   var bmp=new Bitmap(ClientSize.Width,ClientSize.Height);
   using(var g=Graphics.FromImage(bmp))
   using(var brush=new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle,card,BackColor,55f))
    g.FillRectangle(brush,ClientRectangle);
   BackgroundImage=bmp;
  }
  LabelAt(this,Caption("Logo"),26,11,117,51,25,mint,true);
  LabelAt(this,Caption("Brand"),145,11,165,51,25,Color.White,true);
  LabelAt(this,Caption("Subtitle")+"     /     "+current.theme[4]+"   /   v"+current.version+"   /   App "+build,31,60,460,24,10,muted);
  ButtonAt(Caption("Update"),555,25,230,async delegate{
   if(busy)return;
   busy=true;Enabled=false;status.Text=Caption("Checking");
   try{
    byte[] app=await System.Threading.Tasks.Task.Run(()=>Fetch(true));
    bool restart=ReadApp(app)!=null;
    byte[] data=await System.Threading.Tasks.Task.Run(()=>Fetch());
    if(Upgrade(data,root)){
     var pending=checks.ToDictionary(c=>(string)c.Tag,c=>c.Checked);
     Draw();
     foreach(var c in checks)c.Checked=pending.ContainsKey((string)c.Tag)&&pending[(string)c.Tag];
     status.Text=Caption("Updated")+current.version;
    }else status.Text=Caption("Latest");
    if(restart){
     status.Text="Installing the new app. Restarting…";
     await System.Threading.Tasks.Task.Run(()=>StartUpgrade(app));
     busy=false;Close();
    }
   }catch(Exception e){status.Text=Caption("Failed");MessageBox.Show(e.Message,Text);}
   finally{Enabled=true;busy=false;}
  });
  LabelAt(this,Caption("Folder"),31,96,460,22,9,purple,true);
  LabelAt(this,Valid(root)?root:Caption("Choose"),31,118,551,30,10,Color.White);
  ButtonAt(Caption("Browse"),595,103,190,delegate{
   using(var d=new OpenFileDialog{Filter="R5 Reloaded|r5apex.exe"}){
    if(d.ShowDialog()==DialogResult.OK){root=Path.GetDirectoryName(d.FileName);Draw();}
   }
  });
  LabelAt(this,Caption("Collection"),28,164,420,37,15,Color.White,true);
  count=LabelAt(this,"",542,169,244,30,10,mint,true);
  var list=new Panel{BackColor=Color.Transparent,Bounds=new Rectangle(30,212,760,325),AutoScroll=true};Controls.Add(list);
  string text="";bool valid=Valid(root);
  try{if(valid){text=File.ReadAllText(Vdf(root));Update(text,new bool[ids.Length]);}}
  catch(Exception e){valid=false;MessageBox.Show(e.Message);}
  bool fresh=valid&&!ids.Concat(old).Any(id=>Regex.IsMatch(text,String.Format(pattern,id)));
  checks=new CheckBox[ids.Length];
  for(int i=0;i<ids.Length;i++){
   var row=current.rows[i];string id=ids[i];
   bool grid=Caption("Layout")=="grid";
   int height=int.Parse(Caption("RowHeight")),gap=int.Parse(Caption("Gap"));
   int width=grid?(733-gap)/2:733;
   var p=new Panel{Bounds=new Rectangle(grid?(i%2)*(width+gap):0,(grid?i/2:i)*(height+gap),width,height),BackColor=card};list.Controls.Add(p);
   var mark=new Panel{Bounds=new Rectangle(0,0,4,height)};p.Controls.Add(mark);
   LabelAt(p,(i+1).ToString("00"),14,0,38,height,11,purple,true);
   var c=new CheckBox{Tag=id,AutoEllipsis=true,Bounds=new Rectangle(50,0,grid?width-116:247,grid?height-25:height),Text="   "+row[1],ForeColor=Color.White,Font=new Font(Caption("Font"),12,FontStyle.Bold),UseMnemonic=false};
   p.Controls.Add(c);checks[i]=c;
   c.Checked=fresh||On(text,id)||(id=="MikuMic"&&On(text,"CordMic"))||(On(text,"MikuNoHUD")&&new[]{"CordMiku","CordBlade","MikuMic"}.Contains(id));
   var desc=LabelAt(p,row[2],grid?69:304,grid?height-30:0,grid?width-75:338,grid?27:height,grid?9:10,muted);
   var badge=LabelAt(p,"",width-61,0,60,grid?height-25:height,10,mint,true);
   Action paint=()=>{badge.Text=c.Checked?Caption("On"):Caption("Off");badge.ForeColor=mark.BackColor=c.Checked?mint:muted;};
   paint();c.CheckedChanged+=delegate{paint();Counter();};
   p.Click+=delegate{c.Checked=!c.Checked;};desc.Click+=delegate{c.Checked=!c.Checked;};badge.Click+=delegate{c.Checked=!c.Checked;};
  }
  Counter();
  status=LabelAt(this,valid?Caption("Hint"):Caption("Missing"),30,541,755,31,10,muted);
  ButtonAt(Caption("Clear"),30,588,237,delegate{foreach(var c in checks)c.Checked=false;});
  ButtonAt(Caption("Apply"),288,588,497,delegate{
   try{string backup=Apply(root,checks.Select(c=>c.Checked).ToArray());MessageBox.Show(Caption("Done")+"\n"+Caption("Backup")+"\n"+backup,Text);Draw();}
   catch(Exception e){MessageBox.Show(e.Message,Text);}
  },true);
  ResumeLayout();
 }
 public Manager(){
  StartPosition=FormStartPosition.CenterScreen;
  ClientSize=new Size(816,658);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy)e.Cancel=true;};
  root=new[]{home,@"C:\Program Files\R5Reloaded\R5R Library\LIVE",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"R5Reloaded\R5R Library\LIVE")}.FirstOrDefault(Valid)??"";
  Draw();
 }
 [STAThread] static void Main(string[] args){
  System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
  Application.EnableVisualStyles();
  bool resume=args.Length==2&&Token(args[1])&&args[0]=="--updated";
  try{
   int pid;
   if(args.Length==3&&args[0]=="--replace"&&Token(args[1])&&int.TryParse(args[2],out pid)){ReplaceApp(args[1],pid);return;}
   var form=new Manager();
   if(resume){
    form.Shown+=delegate{
     using(var signal=System.Threading.EventWaitHandle.OpenExisting("Local\\CordReady"+args[1]))signal.Set();
     form.status.Text="App updated to build "+build;
     Cleanup(args[1]);
    };
   }else if(args.Length==2&&args[0]=="--restored"&&Token(args[1])){
    form.status.Text="The new app could not start. Previous build restored.";
    Cleanup(args[1]);
   }
   Application.Run(form);
  }catch(Exception e){if(!resume)MessageBox.Show(e.GetBaseException().Message,"Cord Studio");}
 }
}


