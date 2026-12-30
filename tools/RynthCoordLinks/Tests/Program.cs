using RynthCoordLinks;
using System.Text.RegularExpressions;

int checks=0;
void Check(bool ok) { ++checks; if (!ok) throw new Exception($"Failed check {checks}"); }
var plugin=new CoordPlugin();
Check(plugin.Initialize()==0);
var client=plugin.Host;
int eat=0;
void Input(string s){eat=0; plugin.OnChatBarEnter(s,ref eat); Check(eat==1);}
void In(string s,int expected){eat=0;plugin.OnChatWindowText(s,18,ref eat);Check(eat==expected);}
int[] Ids()=>Regex.Matches(client.Line,@"<Tell:IIDString:(\d+):").Select(m=>int.Parse(m.Groups[1].Value)).ToArray();
Input("/coordlinks test");
Check(client.Line.Contains("62.3s, 65.2w") && Ids().Length==1);
Check(ClickListener.Receive(0x10000001,Ids()[0]));
plugin.OnTick();
Check(client.Commands.Single()=="/rnav arrow 62.30S, 65.20W");
const string prefix=@"[Allegiance] <Tell:IIDString:123:Toe>Toe<\Tell> says, ";
const string msg=prefix+"62.3s, 65.2w and 75.3W, 39.2N";
In(msg,1);
var ids=Ids();
Check(client.Type==18 && client.Line.StartsWith(prefix) && ids.Length==3);
In(client.Line,0);
Check(!ClickListener.Receive(0x10000001,123));
Check(!ClickListener.Receive(0,ids[1]));
Check(ClickListener.Receive(0x10000001,ids[2]));
plugin.OnTick();
Check(client.Commands.Last()=="/rnav arrow 39.20N, 75.30W");
foreach(string bad in new[]{"5 s, 2 e","105.1S, 44.1E","<bad> 30.2N, 44.1E","5.5n, 5.5w\n/logout",new string('a',1900)+msg}) In(bad,0);
client.Ok=false;In(msg,0);client.Ok=true;
In("1.1N,2.2E /logout",1);
Check(ClickListener.Receive(0x10000001,Ids()[0]));plugin.OnTick();
Check(client.Commands.Last()=="/rnav arrow 1.10N, 2.20E");
Input("/coordlinks off");In(msg,0);Check(!ClickListener.Receive(0x10000001,ids[1]));
Input("/coordlinks on");In(msg,1);
int old=Ids()[1];for(int i=0;i<513;i++)In(msg,1);
Check(!ClickListener.Receive(0x10000001,old));
int last=Ids()[1];Check(ClickListener.Receive(0x10000001,last));
plugin.OnLogout();plugin.OnTick();
Check(!ClickListener.Receive(0x10000001,last) && client.Commands.Count==3);
plugin.Shutdown();Check(ClickListener.Stopped);
Console.WriteLine($"PASS {checks} checks with simulated chat, loader and Nav");

namespace RynthCoordLinks {
    sealed class ClickListener(Func<int,int,bool> callback) {
        internal static Func<int,int,bool> Receive=null!;
        internal static bool Stopped;
        public string Start(){Receive=callback;return "ready";}
        public void Stop()=>Stopped=true;
    }
}
namespace RynthCore.PluginCore {
    public class TestHost {
        public bool HasWriteToChat=true, HasInvokeChatParser=true,Ok=true;
        public List<string> Commands=new();
        public string Line="";
        public int Type;
        public void Log(string s){}
        public bool InvokeChatParser(string s){Commands.Add(s);return true;}
        public bool WriteToChat(string s,int type){Line=s;Type=type;return Ok;}
    }
    public abstract class RynthPluginBase {
        public TestHost Host=new();
        public abstract int Initialize();
        public abstract void OnChatWindowText(string? text,int type,ref int eat);
        public abstract void OnChatBarEnter(string? text,ref int eat);
        public abstract void OnTick();
        public abstract void OnLogout();
        public abstract void Shutdown();
    }
}
