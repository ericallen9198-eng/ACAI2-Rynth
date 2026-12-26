using System.Numerics;
using System.Text.Json;
using ACAI2.Rynth.Combat.Core;
internal static class SctThemeChecks
{
    public static void Run(Action<bool,string> check)
    {
        var theme=SctTheme.Builtin();
        check(theme.Name=="Empyrean Gold"&&theme.Events.Count==13&&theme.Motion.Pattern=="fountain","uploaded Empyrean Gold JSON loads with all 13 event styles");
        var a=new Appearance();a.Validate();check(a.FloatingTheme=="Classic"&&a.ThemeMotion=="default"&&!a.ThemeShake,"old profiles default to the existing renderer with optional shake off");
        a.FloatingTheme="EmpyreanGold";a.ThemeMotion="sideways";
        var restored=JsonSerializer.Deserialize<Appearance>(JsonSerializer.Serialize(a))!;restored.Validate();check(restored.FloatingTheme==a.FloatingTheme&&restored.ThemeMotion==a.ThemeMotion,"theme selection and scrolling override round-trip in per-character preferences");
        var legacy=JsonSerializer.Deserialize<Appearance>("{\"FontSize\":27,\"AnchorX\":0.4}")!;legacy.Validate();check(legacy.FloatingTheme=="Classic"&&legacy.FontSize==27&&legacy.AnchorX==.4f,"adding themes preserves legacy size and anchor preferences");
        var invalid=new Appearance{FloatingTheme="../../escape",ThemeMotion="unknown"};invalid.Validate();check(invalid.FloatingTheme=="Classic"&&invalid.ThemeMotion=="default","invalid saved theme keys and motion overrides cannot become file paths");
        var hit=new FloatEvent(11,0,"Fire","", "Guardian",512,1,0);
        var incoming=hit with{Kind="Taken",Incoming=true,Critical=true};var heal=hit with{Kind="Healing",Incoming=true};
        check(theme.KeyFor(hit)=="fire"&&theme.KeyFor(incoming)=="incoming_crit"&&theme.KeyFor(heal)=="heal","native directions and critical metadata select the correct imported style");
        check(theme.KeyFor(hit with{Kind="Resist",Amount=0,Incoming=true})=="evade"&&theme.KeyFor(hit with{Kind="Sneak"})=="cleave","shared theme styles can color native resist and sneak events without changing their labels");
        check(theme.KeyFor(hit with{Kind="Poison"})==null&&theme.KeyFor(hit with{Kind="KineticRelease"})==null&&theme.KeyFor(hit with{Kind="VulnFire"})==null,"unmapped poison, Kinetic and debuff cues retain native semantic styling");
        var view=new Vector2(1920,1080);a=new(){FloatingTheme="EmpyreanGold"};
        foreach(string mode in SctTheme.Patterns)
        {
            a.ThemeMotion=mode;
            var p=SctVisuals.Pose(hit,.2,view,a,theme);var q=SctVisuals.Pose(hit,.2,view,a,theme);
            check(p==q&&float.IsFinite(p.Position.X)&&float.IsFinite(p.Position.Y)&&p.Alpha>0&&p.Scale>0,"theme "+mode+" motion is deterministic and finite at the same event age");
            var hp=SctVisuals.Pose(heal,.2,view,a,theme);var ip=SctVisuals.Pose(incoming,.2,view,a,theme);
            check(hp.Position.Y<view.Y*a.AnchorY&&Math.Abs(hp.Position.X-view.X*a.AnchorX)<65&&ip.Origin.X<view.X*a.AnchorX&&p.Origin.X>view.X*a.AnchorX,"theme "+mode+" retains centered upward healing and separate incoming/outgoing lanes");
        }
        check(SctVisuals.Pose(hit,-1,view,a,theme).Alpha==0&&SctVisuals.Pose(hit,5,view,a,theme).Alpha==0,"future and expired themed events do not render");
        a.Lifetime=5;theme.Motion.Duration=4;
        check(SctVisuals.Pose(incoming,.1,view,a,theme).Duration<=4.9f,"theme lifespan fits the bounded five-second native float stream");theme=SctTheme.Builtin();
        var particle=SctVisuals.Particle(hit,theme,"fire",0,.2f,out var first);
        check(particle&&float.IsFinite(first.Position.X)&&first.Alpha>=0&&first.Alpha<=1&&SctVisuals.Particle(hit,theme,"fire",0,.2f,out var again)&&first==again,"particle positions and alpha are reproducible without a mutable simulation pool");
        check(!SctVisuals.Particle(hit,theme,"fire",0,2,out _)&&!SctVisuals.Particle(hit,theme,"fire",0,float.NaN,out _),"expired or invalid particle ages cannot accumulate or emit geometry");
        theme.Particles.Density=2;theme.Particles.Style="supernova";
        check(SctVisuals.ParticleCount(incoming,theme)<=SctVisuals.MaxParticlesPerEvent&&SctVisuals.FrameParticleBudget==320,"peak critical effects have per-event and global frame budgets");
        var style=theme.Events["crit"];
        check(SctVisuals.Gradient(style,.5f,"hot_core")==style.Primary&&SctVisuals.Gradient(style,0,"hot_core")==style.Secondary,"hot-core gradient uses the supplied bright center and colored edges");
        bool Reject(string json){try{SctTheme.Load(json);return false;}catch(Exception ex) when(ex is InvalidDataException or JsonException){return true;}}
        string good=JsonSerializer.Serialize(SctTheme.Builtin());
        check(Reject(good.Replace("\"Schema\":\"rynth.sct.theme\"","\"Schema\":\"wrong\"")),"unknown theme schemas are rejected");
        check(Reject(good.Replace("\"Density\":1.15","\"Density\":1000000")),"unbounded particle density is rejected before rendering");
        check(Reject(good.Replace("\"Font\":{","\"Font\":null,\"UnusedFont\":{")),"null required theme sections cannot disable the renderer with a null dereference");
        check(Reject(good.Replace("#FFF6CC","badcolor")),"invalid colors are rejected instead of silently changing the art");
        check(Reject(new string(' ',SctTheme.MaximumBytes+1)),"oversized theme input has a strict 64 KiB limit");
        string root=Path.Combine(Path.GetTempPath(),"sct-theme-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            var catalog=new SctThemeCatalog();File.WriteAllText(Path.Combine(root,"Ocean.json"),good.Replace("Empyrean Gold","Ocean"));catalog.Reload(root);
            check(catalog.Themes.Count==2&&catalog.Themes["Ocean"].Name=="Ocean","bounded custom JSON themes are loaded alongside the bundled preset");
            File.WriteAllText(Path.Combine(root,"Ocean.json"),"{\"font\":null}");catalog.Reload(root);
            check(catalog.Themes["Ocean"].Name=="Ocean"&&catalog.Status.Contains("invalid"),"invalid hot reload retains the last valid custom theme with visible status");
            File.WriteAllText(Path.Combine(root,"EmpyreanGold.json"),good.Replace("Empyrean Gold","Personal Gold"));catalog.Reload(root);
            check(catalog.Themes["EmpyreanGold"].Name=="Personal Gold","the bundled preset can be customized without modifying program files");
            for(int i=0;i<24;i++)File.WriteAllText(Path.Combine(root,"Extra"+i+".json"),good);catalog.Reload(root);
            check(catalog.Themes.Count<=17,"theme directory enumeration is capped at 16 files plus the bundled preset");
        }
        finally{Directory.Delete(root,true);}
        var engine=new CombatEngine("DreamWeave","Toe");var utc=DateTime.UtcNow;
        engine.Observe("You burn Guardian for 500 points with Incantation of Flame Bolt.",0,utc,0);
        string before=JsonSerializer.Serialize(engine.Session);var floats=engine.Floats.Read(.2);
        foreach(var f in floats){SctVisuals.Pose(f,.2,view,a,theme);for(int i=0;i<40;i++)SctVisuals.Particle(f,theme,"fire",i,.2f,out _);}
        check(before==JsonSerializer.Serialize(engine.Session)&&engine.Session.Damage==500,"theme rendering consumes observed floats without changing combat accounting");
    }
}
