import json
import os
import tempfile
import time
import unittest
from unittest.mock import patch
with patch.dict(os.environ,CF_AUTHORITY_KEY="local-unit-test"):
    import gateway as gw


class Socket:
    def __init__(self):
        self.packets = []

    async def send(self,data):
        self.packets.append(json.loads(data))


class Ranked(unittest.IsolatedAsyncioTestCase):
    def setUp(self):
        tmp=tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        env=patch.dict(os.environ,CF_RANK_DB=tmp.name+"/rating.db")
        env.start()
        self.addCleanup(env.stop)
        self.over=False

        async def authority(op,room=None,**params):
            if op=="state":
                return dict(ok=True,snapshots=[dict(type="snapshot",over=self.over,winner=0,elapsed=210,
                    battle_stats=[dict(kills=3),dict(kills=0)]) for _ in range(2)])
            return dict(ok=True,ultimate_loadouts=[])
        stub=patch.multiple(gw,authority=authority,PROFILE_SECRET=None)
        stub.start()
        self.addCleanup(stub.stop)
        self.g=gw.Gateway([str(i) for i in range(18)])
        self.arena=self.g.arena
        self.addCleanup(self.arena.ratings.db.close)
        self.peers=[gw.Peer(Socket(),browse=True,profile=dict(id=str(i),name="name"+str(i)),token="t") for i in range(3)]
        self.g.peers.update(self.peers)

    async def command(self,p,action,**kw):
        await self.g.handle(p,dict(type="arena",action=action,**kw))

    async def pair(self,mode):
        for p in self.peers[:2]:await self.command(p,"search",mode=mode)
        await self.arena.tick(time.monotonic())
        self.d=self.arena.drafts[0]
        self.a,self.b=self.d.peers
        self.key=self.d.key
        await self.command(self.a,"accept",key=self.key)
        self.assertEqual(self.d.phase,"found")

    async def play(self,mode):
        await self.pair(mode)
        await self.command(self.b,"accept",key=self.key)
        await self.command(self.b,"ban",key=self.key,race="2")
        self.assertFalse(self.d.bans)
        await self.command(self.a,"ban",key=self.key,race="1")
        await self.command(self.b,"ban",key=self.key,race="1")
        self.assertEqual(self.d.bans,["1"])
        await self.command(self.b,"ban",key=self.key,race="2")
        if mode=="fixed":
            await self.command(self.a,"pick",key=self.key,race="2")
            self.assertFalse(self.d.picks)
            for i,p in enumerate(self.d.peers):
                await self.command(p,"pick",key=self.key,race=str(4+i))
            self.assertEqual(self.d.picks,["4","5"])
        self.assertEqual(self.d.phase,"reveal")
        self.assertEqual(len(set(self.d.picks+self.d.bans)),4)
        await self.arena.tick(self.d.deadline+1)
        self.room=self.a.room
        self.assertEqual(self.room.load["races"],self.d.picks)
        for p in self.d.peers:
            self.assertIn("joined",[v["type"] for v in p.socket.packets])
            await self.g.handle(p,dict(type="loaded"))
        self.assertEqual(self.room.phase,"playing")

    async def test_fixed(self):
        await self.play("fixed")
        self.over=True
        for _ in range(2):await self.g.snapshot(self.room)
        for p,delta in zip(self.d.peers,[25,-50]):
            frame=p.socket.packets[-1]
            self.assertEqual(frame["arena_score"],dict(delta=delta,pts=1000+delta))
            self.assertEqual(frame["battle_stats"][0]["kills"],3)
            self.assertEqual(self.arena.ratings.pts(p.profile["id"]),1000+delta)
        self.assertEqual(self.arena.ratings.db.execute("select count(*) from scored").fetchone()[0],1)

    async def test_random_forfeit(self):
        await self.play("random")
        await self.g.leave(self.b,True)
        self.assertEqual(self.arena.ratings.pts(self.a.profile["id"]),1025)

    async def test_expiry(self):
        await self.pair("fixed")
        await self.arena.tick(self.d.deadline+1)
        self.assertIn(self.a,self.arena.queue)
        self.assertNotIn(self.b,self.arena.queue)
        await self.g.leave(self.a)
        self.assertFalse(self.arena.queue)

    async def test_cancel(self):
        await self.pair("fixed")
        await self.command(self.b,"cancel")
        self.assertIn(self.a,self.arena.queue)
        self.assertFalse(self.arena.drafts)

    async def test_modes_and_identity(self):
        a,b,c=self.peers
        c.profile=a.profile
        await self.command(a,"search",mode="fixed")
        await self.command(b,"search",mode="random")
        await self.command(c,"search",mode="fixed")
        await self.arena.tick(time.monotonic())
        self.assertEqual(set(self.arena.queue),{a,b})
        self.assertFalse(self.arena.drafts)

    async def test_timeout_auto_pick(self):
        await self.pair("fixed")
        await self.command(self.b,"accept",key=self.key)
        for _ in range(4):await self.arena.tick(self.d.deadline+.1)
        self.assertEqual(self.d.phase,"reveal")
        self.assertEqual(len(set(self.d.picks+self.d.bans)),4)


    def test_floor_draw_and_repeated_result(self):
        ladder=self.arena.ratings
        for i in range(21):ladder.settle(str(i),["a","b"],1)
        self.assertEqual(ladder.pts("a"),0)
        self.assertEqual(ladder.pts("b"),1525)
        for _ in range(2):ladder.settle("draw",["a","b"],-1)
        for _ in range(2):ladder.settle("return",["a","b"],0)
        self.assertEqual(ladder.pts("a"),25)
        self.assertEqual(ladder.pts("b"),1475)

    async def test_decline_after_ready_cannot_abort_draft(self):
        await self.pair("fixed")
        await self.command(self.b,"accept",key=self.key)
        await self.command(self.a,"cancel")
        self.assertEqual(self.d.phase,"ban")
        self.assertIn(self.d,self.arena.drafts)

    async def test_forfeit_delivers_stats(self):
        await self.play("fixed")
        self.over=True
        await self.g.leave(self.b,True)
        packets=self.a.socket.packets
        final=next(x for x in packets if x.get("over"))
        self.assertEqual(final["arena_score"]["delta"],25)
        self.assertIn("battle_stats",final)

    async def test_shop_after_automatic_refresh(self):
        p=self.peers[0]
        p.next_profile=time.monotonic()+.5
        from unittest.mock import AsyncMock
        with patch.object(gw,"profiles",AsyncMock(return_value={"ok":True})) as store:
            result=await self.g.profile(p,{"type":"profile_cosmetic","action":"buy","item":"frame_jade"})
            self.assertTrue(result["ok"])
            store.assert_awaited_once()

    async def test_history_is_private_and_idempotent(self):
        await self.play("fixed")
        self.over=True
        for _ in range(2):await self.g.snapshot(self.room)
        for i,p in enumerate(self.d.peers):
            await self.g.handle(p,dict(type="arena_history",owner="other"))
            data=p.socket.packets[-1]
            self.assertEqual(data["owner"],p.profile["id"])
            self.assertEqual(data["total"],1)
            self.assertEqual(data["wins"],1-i)
            self.assertEqual(data["losses"],i)
            self.assertEqual(data["week"],[1000]*7+[1025 if i==0 else 950])
            row=data["recent"][0]
            self.assertEqual(row["race"],self.room.load["races"][i])
            self.assertEqual(row["seconds"],210)
            self.assertEqual(row["opponent"],self.d.peers[1-i].profile["name"])
        guest=self.peers[2]
        guest.token=""
        n=len(guest.socket.packets)
        await self.g.handle(guest,dict(type="arena_history"))
        self.assertEqual(n,len(guest.socket.packets))

    def test_legacy_rows_and_pagination(self):
        ladder=self.arena.ratings
        ladder.db.execute("INSERT INTO scored VALUES('old','a','b',0,25)")
        old=ladder.history("a")
        self.assertEqual(old["week"],[])
        self.assertIsNone(old["recent"][0]["ended"])
        self.assertEqual(old["recent"][0]["outcome"],-1)
        for n in range(6):ladder.settle("new"+str(n),["a","b"],n%3)
        latest=ladder.history("a")
        self.assertEqual(latest["pages"],2)
        self.assertEqual(len(latest["recent"]),5)
        self.assertEqual(len(ladder.history("a",8)["recent"]),2)
        self.assertEqual(latest["wins"],2)
        self.assertEqual(latest["losses"],3)
        self.assertEqual(ladder.history("unknown")["total"],0)
        self.assertEqual(ladder.history("b")["wins"],3)

    def test_week_boundary(self):
        ladder=self.arena.ratings
        with patch("time.time",return_value=2000000):
            ladder.settle("before",["a","b"],0)
        with patch("time.time",return_value=2000000+7*86400):
            self.assertEqual(ladder.history("a")["week"],[])
            ladder.settle("after",["a","b"],1)
            self.assertEqual(ladder.history("a")["week"],[1025]*7+[975])
