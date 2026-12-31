using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Text.Json;

internal static class Codex {
    const string Lib="winsqlite3.dll";
    [DllImport(Lib)] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)]string file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_prepare_v2(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)]string sql,int size,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib)] static extern int sqlite3_column_count(IntPtr stmt);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_text(IntPtr stmt,int i);
    [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr stmt);
    static string Root=>AppContext.BaseDirectory;
    static List<string[]> Rows(string sql){
        var result=new List<string[]>();
        int rc=sqlite3_open_v2(Path.Combine(Root,"DreamWeave.sqlite"),out var db,1,0);
        try{
            if(rc!=0||sqlite3_prepare_v2(db,sql,-1,out var stmt,0)!=0)throw new InvalidDataException("Codex unavailable");
            try{
                int n=sqlite3_column_count(stmt);
                while((rc=sqlite3_step(stmt))==100){
                    if(result.Count>=512)throw new InvalidDataException("Catalog limit");
                    result.Add(Enumerable.Range(0,n).Select(i=>Marshal.PtrToStringUTF8(sqlite3_column_text(stmt,i))??"").ToArray());
                }
                if(rc!=101)throw new InvalidDataException("Catalog read failure");
            }finally{sqlite3_finalize(stmt);}
        }finally{sqlite3_close(db);}
        return result;
    }
    static string Key(string s)=>new(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    static List<string[]> Catalog()=>Rows("SELECT id,name,school,tier,max_rank,costs,affinity,category,active FROM abilities ORDER BY school,tier,name");
    internal record Rank(string Id,int Value,string Stats);
    internal record Profile(int Active,Dictionary<int,string[]> Skills,List<Rank> Ranks,int Available,int Lifetime,DateTime Imported);
    static string Folder(string name)=>Path.Combine(Root,"Profiles",name);
    static string Who(string s)=>Key(s) switch{"samm"=>"Samm","toe"=>"Toe",_=>throw new ArgumentException("Expected Samm or Toe")};
    static Profile? Read(string who,int slot=0){
        var file=Path.Combine(Folder(who),slot==0?"latest.json":slot+".json");
        if(!File.Exists(file))return null;
        if(new FileInfo(file).Length>65536)throw new InvalidDataException("Profile size");
        return JsonSerializer.Deserialize<Profile>(File.ReadAllText(file));
    }
    static Profile Parse(string text,bool skillsOnly=false){
        var skills=new Dictionary<int,string[]>();
        var ranks=new List<Rank>();
        var index=Catalog().Where(r=>r[8]=="1").ToDictionary(r=>r[1],StringComparer.OrdinalIgnoreCase);
        int active=0,available=-1,lifetime=-1,headers=0;
        foreach(var raw in text.Split('\n')){
            string line=raw.Trim();
            if(line.Length>1000)throw new InvalidDataException("Line too long");
            var m=Regex.Match(line,@"^Facet ([1-4])( \(active\))? - ([A-Za-z ,'-]+)$");
            if(m.Success){
                int slot=int.Parse(m.Groups[1].Value);
                skills.Add(slot,m.Groups[3].Value.Split(',',StringSplitOptions.TrimEntries));
                if(m.Groups[2].Success){
                    if(active!=0)throw new InvalidDataException("Multiple active facets");
                    active=slot;
                }
                continue;
            }
            if(line.StartsWith("Your class abilities:")){headers++;continue;}
            if(headers==0||line.Length==0||line.StartsWith("limits:"))continue;
            m=Regex.Match(line,@"^Points: (\d+) available, (\d+) lifetime earned\.$");
            if(m.Success&&available<0){available=int.Parse(m.Groups[1].Value);lifetime=int.Parse(m.Groups[2].Value);continue;}
            if(available>=0)continue;
            m=Regex.Match(line,@"^(.+?) +(\d+)/(\d+)(?:\s+(.*))?$");
            if(!m.Success||!index.TryGetValue(m.Groups[1].Value,out var row)||row[4]!=m.Groups[3].Value||
               ranks.Any(x=>x.Id==row[0]))throw new InvalidDataException("Unexpected or duplicate ability. Check planner revision.");
            int rank=int.Parse(m.Groups[2].Value);
            if(rank<1||rank>int.Parse(row[4]))throw new InvalidDataException("Invalid rank");
            ranks.Add(new(row[0],rank,m.Groups[4].Value));
        }
        if(skillsOnly&&active!=0&&headers==0)return new(active,skills,[],-1,-1,DateTime.UtcNow);
        if(active==0||headers!=1||available<0||ranks.Count==0||lifetime<available)throw new InvalidDataException("Need a single paired facet and abilities report with Points");
        return new(active,skills,ranks,available,lifetime,DateTime.UtcNow);
    }
    internal static void CheckReport(string file){
        var sync=new RynthIntelligence.FacetSync();
        sync.Command("/facet",10);sync.Command("/abilities",11);
        var report=sync.Feed(File.ReadAllText(file),12)??throw new InvalidDataException("Unpaired test report");
        var p=Parse(report);
        Console.WriteLine($"Validated facet {p.Active} | {p.Skills.Count} slots | {p.Ranks.Count} abilities | {p.Lifetime} lifetime CAP");
    }
    internal static string Live(uint id,string text){
        string who=Who(RynthIntelligence.Frame.Name(id));
        bool only=!text.Contains("Your class abilities:");
        var p=Parse(text,only);
        if(only&&Read(who,p.Active) is {} previous)p=previous with{Skills=p.Skills};
        Save(who,p,only);
        return $"{who} facet {p.Active} | "+(only?"skills synced":$"{p.Ranks.Count} abilities synced")+$" | {DateTime.UtcNow:HH:mm:ss} UTC";
    }
    static void Save(string who,Profile p,bool only=false){
        Directory.CreateDirectory(Folder(who));
        foreach(var file in only?new[]{"latest.json"}:new[]{p.Active+".json","latest.json"}){
            string dest=Path.Combine(Folder(who),file);
            File.WriteAllText(dest+".new",JsonSerializer.Serialize(p));File.Move(dest+".new",dest,true);
        }
    }
    internal static string Lookup(string term){
        string q=Key(term);
        if(q is "facet" or "facets" or "rules" or "sources" or "trainers")
            return string.Join("\n",Rows(q switch{"sources"=>"SELECT * FROM sources","trainers"=>"SELECT * FROM trainers",_=>"SELECT * FROM rules"}).Select(r=>string.Join(" | ",r)));
        var rows=Catalog();
        if(q.Length==0)return string.Join("\n",rows.Where(r=>r[8]=="1").GroupBy(r=>r[2]).Select(g=>$"{g.Key} | {g.Count()}"))+
            $"\nRetired | {rows.Count(r=>r[8]=="0")}\n--codex facets | trainers | sources | retired | class or ability name | Samm or Toe [slot]";
        if(Regex.IsMatch(q,"^(samm|toe)[1-4]?$")){
            string who=q.StartsWith("samm")?"Samm":"Toe";
            int slot=char.IsDigit(q[^1])?q[^1]-'0':0;
            var p=Read(who,slot);
            if(p==null)return "No ability report for this selection.";
            return $"{who} | last reported facet {p.Active} | imported {p.Imported:u} | {(p.Available<0?"Abilities unknown":$"{p.Available}/{p.Lifetime} CAP available/lifetime")}\n"+
                string.Join("\n",p.Skills.Select(pair=>$"Facet {pair.Key} | {string.Join(", ",pair.Value)}"))+"\n"+
                string.Join("\n",p.Ranks.Select(x=>{var a=rows.Single(r=>r[0]==x.Id);return $"{a[1]} {x.Value}/{a[4]} | {a[2]} | {x.Stats}";}));
        }
        var matches=rows.Where(r=>q=="retired"?r[8]=="0":Key(r[1])==q||Key(r[0])==q).ToList();
        if(matches.Count==0)matches=rows.Where(r=>r[8]=="1"&&(Key(r[2])==q||Key(r[1]).Contains(q))).ToList();
        if(matches.Count==0)return "No matching catalog entry.";
        string result=string.Join("\n",matches.Select(r=>$"{r[1]} | {r[2]} T{r[3]} | {r[7]} | ranks {r[4]} | CAP {r[5]} | affinity {r[6]}"));
        if(matches.Count==1)result+="\n"+Rows("SELECT id,description FROM abilities").Single(r=>r[0]==matches[0][0])[1];
        return result;
    }
    public static string Preview(string name,int hp){
        string style=Who(name)=="Samm"?"caster":"archer";
        var sample=new Tactics(style,hp,100,100,0,0,1,0,15,false,0,false,false,false,false,10,0,false);
        string build=Resolve(style,Knowledge.Build(style));
        var cases=hp<90?new[]{sample}:style=="archer"?new[]{sample,sample with{Within20yd=5},sample with{Outcomes=10,Evades=4},sample with{RearDistant=1}}:
            new[]{sample,sample with{InRing=4},sample with{OwnPets=2},sample with{AvatarWatch=true}};
        return string.Join("\n",cases.Select(t=>(style=="archer"?t.BowPlan+" "+Knowledge.BowTip(t):t.AvatarWatch?"Avatar":t.InRing>0?"Ring":t.OwnPets>0?"Pets":"Single")+Prompt(t,build)));
    }
    public static void Command(string[] args){
        try{
            if(args is ["--codex","check-report",var reportFile])CheckReport(reportFile);
            else if(args is ["--codex","preview",var name])Console.WriteLine("Healthy |"+Preview(name,100)+"\nRecovery |"+Preview(name,70));
            else if(args[0]=="--import-facet"){
                if(args.Length!=3||new FileInfo(args[2]).Length>65536)throw new InvalidDataException("Expected character and report file under 64 KiB");
                var who=Who(args[1]);var p=Parse(File.ReadAllText(args[2]));
                Save(who,p);Console.WriteLine($"{who} facet {p.Active} | {p.Ranks.Count} ranks recorded");
            }else Console.WriteLine(Lookup(string.Join(" ",args.Skip(1))));
        }catch(Exception ex){Console.Error.WriteLine("Codex | "+ex.Message);Environment.ExitCode=1;}
    }
    // Use only catalog identifiers, validated ranks and numeric effect readings. No free text in prompts.
    internal static string Resolve(string style,string build){
        if(build!="auto")return build;
        try{
            var p=Read(style=="caster"?"Samm":"Toe");
            if(p==null)return build;
            var skills=p.Skills[p.Active];
            if(style=="archer")return skills.Contains("Missile Weapons")?"bow":"unknown";
            return skills.Contains("Life Magic")?"blood":skills.Contains("War Magic")?"war":"unknown";
        }catch(Exception){return "unknown";}
    }
    internal static string[] Choose(Tactics t,string build,BloodRules b){
        if(build=="unknown"||build=="rogue")return [];
        if(t.Style=="archer")return t.BowPlan switch{
            "guard"=>["hunters_echo","runic_ward","pinning_shot","adrenaline"],
            "accuracy"=>["fastaim","enhanced_missileweapons","enhanced_coordination","doublevolley"],
            "group"=>["multishot","doublevolley","hunters_echo","pinning_shot"],
            _=>["fastaim","deadeye","breakarmor","sundermark","opportunist"]
        };
        if(build=="war")return t.Pressure?["manabarrier","netherrush","enhanced_magicdefense"]:["echocast","overchannel","netherrush"];
        if(t.HpPct<b.TopUp||t.Pressure)return ["crimson_harvest","sanguine_ward","transfusion","netherrush","umbral_siphon"];
        if(!t.CaptainNearby&&(t.AvatarWatch||t.AvatarVisible))return ["transfusion","crimson_harvest","netherrush","malediction"];
        if(b.Ring&&t.InRing>=b.Targets)return ["exsanguinate","sanguine_reserve","crimson_harvest","sanguine_ward","weakened_blood"];
        if(t.OwnPets>0||t.MuleSeen)return ["transfusion","empoweredsummons","exsanguinate","malediction","weakened_blood"];
        return ["exsanguinate","sanguine_reserve","weakened_blood","malediction","blood_price","netherrush"];
    }
    internal static string Summary(Profile p,string build,Tactics t){
        if(t.Style=="caster"&&build=="war"&&!p.Skills[p.Active].Contains("War Magic"))return "";
        if(t.Style=="caster"&&build!="war"&&!p.Skills[p.Active].Contains("Life Magic"))return "";
        if(t.Style=="archer"&&build=="rogue")return "";
        var catalog=Catalog();
        var rules=t.Style=="caster"?BloodRules.Saved():BloodRules.Default;
        var wanted=Choose(t,build,rules);
        var facts=new List<string>();
        foreach(var id in wanted){
            var a=catalog.SingleOrDefault(r=>r[0]==id&&r[8]=="1");
            var r=p.Ranks.SingleOrDefault(x=>x.Id==id);
            if(a==null||r==null||r.Value<1||r.Value>int.Parse(a[4]))continue;
            string fact=$"{id} {r.Value}/{a[4]}";
            foreach(string label in new[]{"% missile dmg","% re-fire","% extra arrow","% pin proc","s echo","pp accuracy low-end lift","%/hit ward","% dmg vs marked","% next hit dmg"," skills"," attr","% pet stats","% pet duration","% pet leech","% spell dmg","% burst dmg"," charges kept","%/charge life dmg","% debuff"," drain targets","% surplus share","%/stack cast speed","% ward","% self cost","% pet self-heal","x life vuln","% proc"}){
                var m=Regex.Match(r.Stats,@"(?<![\d.])(\d{1,4}(?:\.\d{1,3})?)"+Regex.Escape(label));
                if(m.Success)fact+=" "+(label==" drain targets"?"+":"")+m.Groups[1].Value+label;
            }
            fact+=id switch{
                "crimson_harvest"=>" within 8m of target, one charge at most per cast",
                "transfusion"=>" to injured fellows and own pets within 10m",
                "sanguine_ward"=>" on sacrifices, 15s ward",
                "weakened_blood"=>" from damaging Life spells",
                _=>""
            };
            facts.Add(fact);
        }
        return facts.Count==0?"":" Last reported facet "+p.Active+" (conditional, equipment may change). Use these effective values over base examples. "+string.Join(", ",facts)+".";
    }
    internal static string Prompt(Tactics t,string build){
        if(build=="unknown")return "";
        try{
            var profile=Read(t.Style=="caster"?"Samm":"Toe");
            string known=profile==null?"":Summary(profile,build,t);
            if(known.Length>0)return known;
            if(profile!=null&&build=="auto")return $" Last reported slot {profile.Active}. No verified matching ability context. Avoid build-specific recommendations.";
            var id=t.Style=="archer"?(build=="rogue"?"parry":"hunters_echo"):build=="war"?"echocast":"crimson_harvest";
            if(!Catalog().Any(r=>r[0]==id&&r[8]=="1"))return "";
            return " Catalog only, ownership unknown. "+(id switch{
                "hunters_echo"=>"Hunter's Echo can redirect attackers for six seconds when a missile wielder procs a cloak or Aetheria surge.",
                "parry"=>"Parry can block melee damage, sharing its cap with Shield Block.",
                "echocast"=>"Echo Cast can repeat a damaging projectile without additional mana.",
                _=>"Crimson Harvest can drain extra enemies within 8m of the target, still granting at most one charge."
            });
        }catch(Exception){return "";}
    }
    public static bool Test(Tactics t){
        var sample="Facet 4 (active) - Life Magic\nYour class abilities:\nExsanguinate 1/3  155.2% burst dmg  2 charges kept PRIVATE\nlimits: blood charges 1/5\nPoints: 0 available, 43 lifetime earned.";
        var profile=Parse(sample);
        var solo=t with{HpPct=98,HpChange=0,AvatarVisible=false,AvatarWatch=false,OwnPets=0,MuleSeen=false,InRing=0};
        var advice=Summary(profile,"auto",solo);
        if(Summary(profile,"auto",solo with{AvatarWatch=true}).Contains("155.2%"))return false;
        if(!advice.Contains("155.2%")||advice.Contains("PRIVATE")||Summary(profile,"war",t)!=""||!Lookup("Blood Mage").Contains("Exsanguinate")||!Lookup("facets").Contains("Slot 4"))return false;
        foreach(var bad in new[]{sample.Replace("1/3","4/3"),sample.Split("Points:")[0],sample.Replace(" (active)","")}){
            try{Parse(bad);return false;}catch(InvalidDataException){}
        }
        return true;
    }
}
