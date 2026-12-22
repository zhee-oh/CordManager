using System;
using System.IO;
class Test {
 static void Main(){
 string root=Path.Combine(Environment.CurrentDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
 string mods=Path.Combine(root,"mods"); Directory.CreateDirectory(mods);
 File.WriteAllText(Path.Combine(root,"r5apex.exe"),"");
 string dir=Path.Combine(root,@"platform\scripts\weapons");Directory.CreateDirectory(dir);
 string weapon=Path.Combine(dir,"melee_mc_sword.txt");
 string line="\t\"playermodel\"  \"mdl/weapons/empty_handed/w_empty_handed_human.rmdl\"\r\n";
 File.WriteAllText(weapon,line.Replace("mdl/weapons/empty_handed/w_empty_handed_human.rmdl\"","mdl/Weapons/minecraft_sword/w_minecraft_sword.rmdl\" // CordMic"));
 string v=Path.Combine(mods,"mods.vdf");
 File.WriteAllText(v,"\"ModList\"\r\n{\r\n\t\"MikuNoHUD\" \"1\"\r\n\t\"other\" \"1\"\r\n\"CordMic\" \"1\"\r\n}\r\n");
 string[] ids={"CordMiku","TwoBLifeline","CordBlade","MikuMic","CordRem"};
 for(int k=31;k>=0;k--){
 string before=File.ReadAllText(v);
 bool[] flags={ (k&1)>0,(k&2)>0,(k&4)>0,(k&8)>0,(k&16)>0 };
 string backup=Manager.Apply(root,flags);
 string text=File.ReadAllText(v);
 if(File.ReadAllText(weapon)!=line)throw new Exception("weapon");
 if(text.Contains("\"CordMic\" \"1\"")||before!=File.ReadAllText(Path.Combine(backup,"mods.vdf"))||!text.Contains("\"other\" \"1\"")||!text.Contains("\"MikuNoHUD\" \"0\""))throw new Exception("backup");
 for(int i=0;i<5;i++){
 if(!text.Contains("\""+ids[i]+"\"\t\t\""+(flags[i]?"1":"0")+"\"")||Directory.GetFiles(Path.Combine(mods,ids[i]),"*",SearchOption.AllDirectories).Length!=5)throw new Exception(ids[i]);
 }
 }
 Console.WriteLine("32 combinations OK");
 File.Move(Path.Combine(mods,"MikuMic","mod.vdf"),Path.Combine(root,"test.vdf"));
 string prev=File.ReadAllText(v);
 File.Move(Path.Combine(mods,"CordBlade","mod.vdf"),Path.Combine(root,"blade.vdf"));
 Directory.Move(Path.Combine(mods,"CordBlade"),Path.Combine(root,"blade"));
 File.WriteAllText(Path.Combine(mods,"CordBlade"),"blocked");
 File.WriteAllText(Path.Combine(mods,"CordMiku","marker"),"original");
 try{Manager.Apply(root,new[]{true,true,true,true,true});throw new Exception("no rollback");}catch(IOException){}
 if(prev!=File.ReadAllText(v)||!File.Exists(Path.Combine(mods,"CordMiku","marker")))throw new Exception("restore");
 Console.WriteLine("rollback OK");
 string pack=Path.Combine(Environment.CurrentDirectory,@"Packages\release.cord");
 byte[] upgrade=File.ReadAllBytes(pack); Manager.current.version=0;
 var flags2=new[]{true,false,false,false,false};
 Manager.Apply(root,flags2);
 var previous=File.ReadAllBytes(pack);
 string legacy=Path.Combine(Environment.CurrentDirectory,@"Packages\v3.cord");
 if(File.Exists(legacy)){
  previous=File.ReadAllBytes(legacy);
  File.WriteAllBytes(pack,previous);
  Manager.current=new Manager.Pack(previous);
  if(Manager.current.ui["Layout"]!="list")throw new Exception("legacy layout");
  // Simulate a previous catalog without Rem. Even a stale enabled flag must stay off.
  Manager.current.keys=Array.FindAll(Manager.current.keys,x=>x!="CordRem");
  File.AppendAllText(Path.Combine(mods,"CordMiku","mod.vdf"),"STALE");
 }
 var corrupt=(byte[])upgrade.Clone();corrupt[500]^=1;
 try{Manager.Upgrade(corrupt,root);throw new Exception("unsigned");}catch(InvalidDataException){}
 if(!Manager.Upgrade(upgrade,root))throw new Exception("update"); if(Manager.Upgrade(previous,root))throw new Exception("version");
 if(!File.ReadAllText(v).Contains("\"CordMiku\"\t\t\"1\""))throw new Exception("selection");
 if(File.Exists(legacy)){
  if(Manager.current.ui["Layout"]!="grid"||Manager.current.ui["Collection"]!="Skin library"||
     Array.IndexOf(Manager.current.keys,"CordRem")<0||File.ReadAllText(Path.Combine(mods,"CordMiku","mod.vdf")).Contains("STALE")||
     !File.ReadAllText(v).Contains("\"CordRem\"\t\t\"0\""))throw new Exception("collection upgrade");
  Console.WriteLine("Legacy UI, added model and active skin refresh OK");
 }
 Console.WriteLine("Signed update, selection, tamper rejection and downgrade checks OK");
 prev=File.ReadAllText(v);
 File.AppendAllText(pack,"bad");
 try{Manager.Apply(root,new[]{true,false,false,false,false});throw new Exception("accepted tampered data");}catch(InvalidDataException){}
 File.Move(pack,pack+".bad");
 try{Manager.Apply(root,new[]{true,false,false,false,false});throw new Exception("accepted missing data");}catch(IOException){}
 if(prev!=File.ReadAllText(v))throw new Exception("changed config");
 Manager.Apply(root,new bool[5]);
 Console.WriteLine("Integrity, missing files and offline disable OK");
 }
}




