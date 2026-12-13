"""One gateway owns the queue. All transitions run under Gateway.lock."""
import secrets
import sqlite3
import time
from dataclasses import dataclass, field
from pathlib import Path


class Ratings:
    def __init__(self, path):
        Path(path).parent.mkdir(exist_ok=True, parents=True)
        self.db = sqlite3.connect(path,timeout=.1)
        self.db.executescript("""
            CREATE TABLE IF NOT EXISTS ladder(id TEXT PRIMARY KEY, pts INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS scored(game TEXT PRIMARY KEY, a TEXT, b TEXT, delta INTEGER, delta_b INTEGER);
            CREATE TABLE IF NOT EXISTS match_details(
                game TEXT PRIMARY KEY, ended INTEGER, seconds INTEGER,
                name_a TEXT, name_b TEXT, race_a TEXT, race_b TEXT);
            CREATE INDEX IF NOT EXISTS scored_a ON scored(a);
            CREATE INDEX IF NOT EXISTS scored_b ON scored(b);
        """)

    def pts(self, uid):
        row = self.db.execute("SELECT pts FROM ladder WHERE id=?", (uid,)).fetchone()
        return row[0] if row else 1000

    def history(self, uid, page=0):
        # Original matches have deltas but no names, races or timestamp.
        # The opponent's delta distinguishes a loss at zero points from a draw.
        args=(uid,uid)
        games="""WITH games AS (
            SELECT rowid AS seq, game, delta AS change, delta_b AS rival, 0 AS side FROM scored WHERE a=?
            UNION ALL
            SELECT rowid, game, delta_b, delta, 1 FROM scored WHERE b=?
        ) """
        count,wins,losses=self.db.execute(games+"""
            SELECT count(*),count(*) FILTER(WHERE change>0),count(*) FILTER(WHERE rival>0)
            FROM games""",args).fetchone()
        pages=max(1,(count+4)//5)
        page=min(max(0,page),pages-1)
        rows=self.db.execute(games+"""
            SELECT change,rival,ended,seconds,
                   CASE side WHEN 0 THEN name_b ELSE name_a END,
                   CASE side WHEN 0 THEN race_a ELSE race_b END,
                   CASE side WHEN 0 THEN race_b ELSE race_a END
            FROM games LEFT JOIN match_details USING(game)
            ORDER BY seq DESC LIMIT 5 OFFSET ?""",args+(page*5,)).fetchall()
        recent=[dict(delta=delta,outcome=1 if delta>0 else -1 if rival>0 else 0,
                     ended=end,seconds=duration,opponent=name,race=race,enemy=enemy)
                for delta,rival,end,duration,name,race,enemy in rows]
        pts=self.pts(uid)
        now=int(time.time())
        daily=[0]*7
        known=0
        for bucket,delta,n in self.db.execute(games+"""
                SELECT (? - ended)/86400,sum(change),count(*) FROM games
                JOIN match_details USING(game) WHERE ended>? AND ended<=? GROUP BY 1""",
                args+(now,now-7*86400,now)):
            daily[6-bucket]=delta
            known+=n
        points=[pts-sum(daily)]
        for delta in daily:points.append(points[-1]+delta)
        return dict(pts=pts,total=count,wins=wins,losses=losses,
                    page=page,pages=pages,recent=recent,week=points if known else [])

    def settle(self, game, ids, winner, *, names=None, races=None, seconds=None):
        a,b = ids
        assert a and b and a != b
        with self.db:
            old = self.db.execute("SELECT delta,delta_b FROM scored WHERE game=?", (game,)).fetchone()
            x,y = self.pts(a),self.pts(b)
            if old:
                da,db = old
            else:
                da,db = ((25,-min(50,y)) if winner==0 else
                         (-min(50,x),25) if winner==1 else (0,0))
                self.db.execute("INSERT INTO scored VALUES(?,?,?,?,?)",(game,a,b,da,db))
                self.db.execute("INSERT INTO match_details VALUES(?,?,?,?,?,?,?)",
                    (game,int(time.time()),None if seconds is None else max(0,int(seconds)),
                     *(names or [None,None]),*(races or [None,None])))
                self.db.executemany("INSERT OR REPLACE INTO ladder VALUES(?,?)",[(a,x+da),(b,y+db)])
        return [dict(pts=self.pts(a),delta=da),dict(pts=self.pts(b),delta=db)]


@dataclass
class Draft:
    peers: list
    mode: str
    deadline: float
    key: str = field(default_factory=lambda: secrets.token_hex(8))
    ready: set = field(default_factory=set)
    bans: list = field(default_factory=list)
    picks: list = field(default_factory=list)

    @property
    def phase(self):
        if len(self.ready)<2:return 'found'
        if len(self.bans)<2:return 'ban'
        return 'pick' if len(self.picks)<2 else 'reveal'

    @property
    def turn(self):
        return len(self.bans) if self.phase=='ban' else len(self.picks) if self.phase=='pick' else -1


# Only catalogue identifiers already visible in Seat.public can leave the queue.
# Never forward uploaded portraits, avatar references, URLs or player IDs.
_PUBLIC_TEMPLATES = frozenset(("hfoo", "hrif", "ugho", "ogru", "earc", "n000", "edry", "uske"))
_PUBLIC_COSMETICS = frozenset(("avatar_pandaren", "avatar_nerubian"))


def public_ranked_portrait(profile):
    if not isinstance(profile, dict) or profile.get("avatar_ref"):
        return ""
    equipped = profile.get("equipped")
    item = equipped.get("avatar") if isinstance(equipped, dict) else None
    if item:
        return item if isinstance(item, str) and item in _PUBLIC_COSMETICS else ""
    avatar = profile.get("avatar")
    return avatar if isinstance(avatar, str) and avatar in _PUBLIC_TEMPLATES else ""


class Arena:
    def __init__(self, gateway, path, capacity):
        self.g = gateway
        self.ratings = Ratings(path)
        self.capacity = capacity
        self.queue = {}
        self.drafts = []
        self.next = 0

    def draft(self, peer):
        return next((d for d in self.drafts if peer in d.peers),None)

    def busy(self, peer):
        return peer in self.queue or self.draft(peer) is not None

    async def state(self,p,phase='idle',**data):
        await self.g.send(p,dict(type='arena',phase=phase,pts=self.ratings.pts(p.profile.get('id','')),**data))

    async def broadcast(self,d):
        extra = {}
        if d.phase == "found":
            extra["portraits"] = [public_ranked_portrait(q.profile) for q in d.peers]
        for slot,p in enumerate(d.peers):
            await self.state(p,d.phase,key=d.key,mode=d.mode,slot=slot,turn=d.turn,
                ready=sorted(d.ready),bans=d.bans,picks=d.picks,
                left=max(0,d.deadline-time.monotonic()),
                names=[q.profile.get('name','Игрок') for q in d.peers],
                scores=[self.ratings.pts(q.profile['id']) for q in d.peers], **extra)

    async def cancel(self,p):
        self.queue.pop(p,None)
        d=self.draft(p)
        if d:
            self.drafts.remove(d)
            other=d.peers[1-d.peers.index(p)]
            if other in self.g.peers:
                self.queue[other]=(d.mode,time.monotonic())
                await self.state(other,'queue',mode=d.mode,elapsed=0,count=1)
        await self.state(p)

    async def command(self,p,msg):
        if p.room:return
        action=msg.get('action')
        if action=='cancel':
            d=self.draft(p)
            if d and (d.phase!='found' or d.peers.index(p) in d.ready):return
            return await self.cancel(p)
        if action=='info' and not self.busy(p):return await self.state(p)
        if action=='search' and not self.busy(p):
            uid=p.profile.get('id')
            mode=msg.get('mode')
            if not uid or not p.token or not p.browse or p in self.g.spectators.viewers:
                return await self.state(p,message='Войдите в профиль и завершите просмотр.')
            if mode not in ('fixed','random') or len(self.g.races)<4:
                return await self.state(p,message='Режим недоступен.')
            if (any(q.profile.get('id')==uid and self.busy(q) for q in self.g.peers)
                or any(member and member.peer.profile.get('id')==uid for r in self.g.rooms.values() for member in r.seats)):
                return await self.state(p,message='Этот профиль уже участвует в матче.')
            self.queue[p]=(mode,time.monotonic())
            self.next=0
            return await self.state(p,'queue',mode=mode,elapsed=0,count=sum(m==mode for m,_ in self.queue.values()))
        d=self.draft(p)
        if not d or msg.get('key')!=d.key:return
        slot=d.peers.index(p)
        if action=='accept' and d.phase=='found':
            d.ready.add(slot)
            if len(d.ready)==2:d.deadline=time.monotonic()+20
            return await self.broadcast(d)
        if action==d.phase and slot==d.turn and msg.get('race') in self.available(d):
            await self.select(d,msg['race'])

    def available(self,d):
        return [r for r in self.g.races if r not in d.bans+d.picks]

    async def select(self,d,race):
        (d.bans if d.phase=='ban' else d.picks).append(race)
        if d.phase=='pick' and d.mode=='random':
            d.picks=secrets.SystemRandom().sample(self.available(d),2)
        d.deadline=time.monotonic()+(4 if d.phase=='reveal' else 20)
        await self.broadcast(d)

    async def tick(self,now):
        for d in list(self.drafts):
            if now<d.deadline:continue
            if d.phase=='found':
                self.drafts.remove(d)
                for i,p in enumerate(d.peers):
                    if i in d.ready:
                        self.queue[p]=(d.mode,now)
                        self.next=0
                    else:await self.state(p,message='Время подтверждения истекло.')
            elif d.phase=='reveal':
                self.drafts.remove(d)
                await self.g.launch_ranked(d)
            else:await self.select(d,secrets.choice(self.available(d)))
        if now<self.next:return
        self.next=now+1
        for mode in ('fixed','random'):
            wait=[p for p,(m,_) in self.queue.items() if m==mode]
            while len(wait)>1 and len(self.g.rooms)+len(self.drafts)<self.capacity:
                a=wait.pop(0)
                strength=self.ratings.pts(a.profile['id'])
                b=min(wait,key=lambda p:abs(strength-self.ratings.pts(p.profile['id'])))
                wait.remove(b)
                del self.queue[a],self.queue[b]
                pair=[a,b]
                secrets.SystemRandom().shuffle(pair)
                d=Draft(pair,mode,now+15)
                self.drafts.append(d)
                await self.broadcast(d)
            for p in wait:
                await self.state(p,'queue',mode=mode,count=len(wait),elapsed=int(now-self.queue[p][1]))
