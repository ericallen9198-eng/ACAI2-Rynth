"""Offline compiler. Only consumes catalog JSON and public wiki tables. No JS execution."""
import html,json,re,pathlib,sqlite3,sys,datetime,hashlib
from contextlib import closing
P=pathlib.Path
def require(ok,msg):
    if not ok: raise ValueError(msg)
def tables(src):
    w=src.split('mw-parser-output')[-1].split('<!--')[0]
    return [[' '.join(html.unescape(re.sub('<[^>]+>',' ',z)).split())
        for z in re.findall('<t[hd][^>]*>(.*?)</t[hd]>',r,re.S)]
        for r in re.findall('<tr[^>]*>(.*?)</tr>',w,re.S)]
def build(folder,out):
    docs=[(folder/('dw'+k+'.tmp')).read_text(encoding='utf-8-sig') for k in ('cat','wiki','facet')]
    cat=json.loads(docs[0].split('=',1)[1].strip(' ;\r\n'))
    wiki,facet=map(tables,docs[1:])
    trainers={re.sub('[ /]','',c): (c,n) for n,c in wiki[wiki.index(['Trainer','Class'])+1:]}
    require(len(trainers)==8 and len(facet)==11 and facet[6]==['Saved per facet','Shared by all'],'wiki format')
    require([r[0] for r in facet[1:6]]==['Slot '+str(i) for i in range(1,5)]+['PK facet'],'slots')
    require('no class abilities' in docs[2].lower() or 'class abilities' in docs[2].lower(),'facet rules missing')
    with closing(sqlite3.connect(out)) as db,db:
        db.executescript("""
        CREATE TABLE sources(source TEXT PRIMARY KEY,url TEXT,compiled TEXT,digest TEXT);
        CREATE TABLE abilities(id TEXT PRIMARY KEY,name TEXT UNIQUE,school TEXT,tier INTEGER,category TEXT,max_rank INTEGER,costs TEXT,affinity TEXT,description TEXT,active INTEGER);
        CREATE TABLE rules(topic TEXT PRIMARY KEY,detail TEXT,source TEXT);
        CREATE TABLE trainers(school TEXT PRIMARY KEY,teacher TEXT);
        """)
        for name,url,doc in zip(('planner','classes','facets'),('https://www.acdreamweave.com/assets/ca-planner/catalog.js','https://wiki.acdreamweave.com/index.php/Class_Abilities','https://wiki.acdreamweave.com/index.php/Player_Facets'),docs):
            db.execute('INSERT INTO sources VALUES(?,?,?,?)',(name,url,datetime.datetime.now(datetime.timezone.utc).isoformat(),hashlib.sha256(doc.encode()).hexdigest()))
        def rule(topic,value,source='facets'):
            db.execute('INSERT INTO rules VALUES(?,?,?)',(topic,str(value),source))
        for slot,level in facet[1:6]:rule(slot,level)
        for j,title in enumerate(facet[6]):rule(title,' | '.join(r[j] for r in facet[7:]))
        rule('PK restriction','No class abilities or speed bonuses','/facet')
        rule('Switch','Marketplace with space for worn gear. Equipment must remain available in inventory or vault.')
        rule('Planner revision',cat['publishedFrom']['ref'],'planner')
        rule('Level CAP',', '.join(map(str,cat['levelMilestones'])),'planner')
        rule('Mixing','Tier 1 can be mixed across classes. Higher tiers require lifetime CAP and investment in the specific class.','classes')
        for tier,earned,spent in wiki[1:3]:
            require([cat['tunables']['tier'+tier+k+'Required'] for k in ['Cap','Spent']]==[int(earned),int(spent)],'tier mismatch')
            rule('Tier '+tier,earned+' lifetime CAP, '+spent+' spent in this class','classes')
        db.executemany('INSERT INTO trainers VALUES(?,?)',trainers.values())
        for x in cat['abilities']:
            active=x['implemented'] and not x['retired']
            require(len(x['costPerRank'])==x['maxRank'] and (not active or x['description']),'incomplete ability')
            school= trainers[x['class']][0] if x['class']!='None' else 'Unassigned'
            skills=filter(None,[x['affinitySkill'],*x['additionalAffinitySkills']])
            db.execute('INSERT INTO abilities VALUES(?,?,?,?,?,?,?,?,?,?)',(x['id'],x['displayName'],school,x['tier'],x['category'],x['maxRank'],','.join(map(str,x['costPerRank'])),', '.join(skills),x['description'],int(active)))
        require(db.execute('SELECT count(*) FROM abilities WHERE active').fetchone()[0]>=130,'incomplete catalog')
        require(db.execute('pragma integrity_check').fetchone()==('ok',),'corrupt')
        print(db.execute('SELECT school,count(*) FROM abilities WHERE active GROUP BY school').fetchall())
if __name__=='__main__':
    dest=P(sys.argv[2])
    stage=dest.with_suffix('.building')
    require(not stage.exists(),'previous staging file')
    try:
        build(P(sys.argv[1]),stage)
        stage.replace(dest)
    finally: stage.unlink(missing_ok=True)
