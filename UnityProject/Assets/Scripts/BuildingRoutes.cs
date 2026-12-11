using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleFight {
public sealed partial class HumanMatch {
    // A rally order chooses the exit face. The order never moves an army across a wall.
    public bool SetRally(int owner,int id,Vector2 point){
        if(Finished||NetworkReplica||!ValidOwner(owner)||!InsideBase(owner,point))return false;
        foreach(var h in Huts)if(h.id==id&&h.team==owner&&h.paid&&h.hp>0&&Lines[h.kind].Producer){
            var delta=point-h.position;
            if(delta.sqrMagnitude<2.25f){h.rally=null;return true;}
            var axis=Mathf.Abs(delta.x)>Mathf.Abs(delta.y)?Vector2.right*Mathf.Sign(delta.x):Vector2.up*Mathf.Sign(delta.y);
            var exit=h.position+axis*(Cell*.75f);
            if(!FreeExit(h,exit))return false;
            h.rally=exit;
            return true;
        }
        return false;
    }

    bool FreeExit(Hut source,Vector2 point){
        if(!InsideBase(source.team,point)||Mathf.Abs(point.y)>1920f/30)return false;
        foreach(var other in Huts){
            if(other==source||!SolidBuilding(other))continue;
            var d=point-other.position;
            if(Mathf.Abs(d.x)<Cell*.5f&&Mathf.Abs(d.y)<Cell*.5f)return false;
        }
        return true;
    }

    static bool SolidBuilding(Hut hut)=>hut.hp>0&&(hut.paid||hut.started);
    public bool ProductionExit(Hut h,out Vector2 point){
        if(h.rally.HasValue){
            point=h.rally.Value;
            return FreeExit(h,point);
        }
        var road=Vector2.up*(h.position.y>0?-1:1);
        var forward=SideOf(h.team)==0?Vector2.right:Vector2.left;
        for(int i=0;i<4;i++){
            point=h.position+(i==0?road:i==1?forward:i==2?-forward:-road)*(Cell*.75f);
            if(FreeExit(h,point))return true;
        }
        point=h.position;
        return false;
    }

    // Fill the adjacent plot in rows when the previous wave is still in the pen.
    Vector2 SpreadExit(Hut h,Vector2 exit,Vector2 across){
        if(exit==h.position||UnitConfig035(h.kind).flying)return exit;
        var forward=(exit-h.position).normalized;
        int least=int.MaxValue;
        Vector2 best=exit;
        for(int i=0;i<9;i++){
            int lane=i%3;
            var point=exit+forward*(1.1f*(i/3))+across*(lane==0?0:lane==1?1.15f:-1.15f);
            if(i!=0&&!FreeExit(h,point))continue;
            int crowd=0;
            foreach(var u in Units)
                if(u.hp>0&&(u.position-point).sqrMagnitude<1f&&!Flying(u))crowd++;
            if(crowd==0)return point;
            if(crowd<least){least=crowd;best=point;}
        }
        return best;
    }

    bool SpawnExit(Hut h,out Vector2 point){
        if(ProductionExit(h,out point))return true;
        // A completely surrounded flying producer can still launch vertically.
        point=h.position;
        var roster=ProdKinds033(h.kind);
        if(roster==null||roster.Length==0)return UnitConfig035(h.kind).flying;
        foreach(int kind in roster)if(kind>=0&&!UnitConfig035(kind).flying)return false;
        return true;
    }

    // Half-plot cells align both with the road verges and with the offset rear pockets.
    // Flood fields are shared by troops heading to the same gate. A topology change
    // invalidates all fields, including cached "no exit" results for closed pens.
    sealed class BuildingRoutes {
        const float Size=Cell*.5f;
        const int W=192,H=62,Count=W*H;
        readonly Hut[] solid=new Hut[Count];
        readonly List<Hut> live=new List<Hut>();
        readonly int[] queue=new int[Count];
        readonly int[][] fields=new int[6][];
        readonly int[] goals=new int[6];
        int used,next;
        static int X(Vector2 p)=>Mathf.Clamp(Mathf.FloorToInt(p.x/Size+W/2),0,W-1);
        static int Y(Vector2 p)=>Mathf.Clamp(Mathf.FloorToInt(p.y/Size+H/2),0,H-1);
        static int Index(Vector2 p)=>X(p)+Y(p)*W;
        static Vector2 Center(int index)=>new Vector2((index%W-W/2+.5f)*Size,(index/W-H/2+.5f)*Size);
        public void Sync(List<Hut> huts){
            int n=0;
            foreach(var h in huts){
                if(!SolidBuilding(h))continue;
                if(n>=live.Count||live[n]!=h){Rebuild(huts);return;}
                n++;
            }
            if(n!=live.Count)Rebuild(huts);
        }
        void Rebuild(List<Hut> huts){
            live.Clear();
            Array.Clear(solid,0,solid.Length);
            used=next=0;
            foreach(var h in huts){
                if(!SolidBuilding(h))continue;
                live.Add(h);
                int x=Mathf.RoundToInt(h.position.x/Size)+W/2,y=Mathf.RoundToInt(h.position.y/Size)+H/2;
                for(int j=y-1;j<=y;j++)for(int i=x-1;i<=x;i++)
                    if(i>=0&&j>=0&&i<W&&j<H)solid[j*W+i]=h;
            }
        }
        // Supercover traversal, including both neighbours at an exact corner.
        public bool Clear(Vector2 a,Vector2 b){
            if(live.Count==0)return true;
            int x=X(a),y=Y(a),tx=X(b),ty=Y(b);
            var origin=solid[x+y*W];
            if(origin!=null){
                // A foundation may have just appeared under a moving unit.
                if((b-origin.position).sqrMagnitude<(a-origin.position).sqrMagnitude)return false;
            }
            int dx=x<tx?1:-1,dy=y<ty?1:-1;
            float ax=Mathf.Abs(b.x-a.x),ay=Mathf.Abs(b.y-a.y);
            float nx=Mathf.Abs((x-W/2+(dx>0?1:0))*Size-a.x)*ay;
            float ny=Mathf.Abs((y-H/2+(dy>0?1:0))*Size-a.y)*ax;
            while(x!=tx||y!=ty){
                bool across=x!=tx&&(y==ty||nx<=ny+.00001f);
                bool up=y!=ty&&(x==tx||ny<=nx+.00001f);
                if(across&&up&&(solid[x+dx+y*W]!=null||solid[x+(y+dy)*W]!=null))return false;
                if(across){x+=dx;nx+=Size*ay;}
                if(up){y+=dy;ny+=Size*ax;}
                var hit=solid[x+y*W];
                if(hit!=null&&hit!=origin)return false;
            }
            return true;
        }
        int[] Field(int goal){
            for(int i=0;i<used;i++)if(goals[i]==goal)return fields[i];
            int slot=next;
            next=(next+1)%fields.Length;
            used=Math.Min(used+1,fields.Length);
            goals[slot]=goal;
            var link=fields[slot]??=new int[Count];
            Array.Fill(link,-1);
            var target=solid[goal];
            int tail=0;
            void Visit(int cell,int parent){
                if(link[cell]!=-1||solid[cell]!=null)return;
                link[cell]=parent;
                queue[tail++]=cell;
            }
            if(target==null)Visit(goal,goal);
            else {
                // Reach any open edge of an attacked structure, never its centre.
                int cx=Mathf.RoundToInt(target.position.x/Size)+W/2,cy=Mathf.RoundToInt(target.position.y/Size)+H/2;
                for(int y=cy-2;y<=cy+1;y++)for(int x=cx-2;x<=cx+1;x++){
                    if(x<0||y<0||x>=W||y>=H)continue;
                    if((x==cx-2||x==cx+1)==(y==cy-2||y==cy+1))continue;
                    Visit(y*W+x,y*W+x);
                }
            }
            for(int head=0;head<tail;head++){
                int cell=queue[head];
                if(cell%W>0)Visit(cell-1,cell);
                if(cell%W<W-1)Visit(cell+1,cell);
                if(cell>=W)Visit(cell-W,cell);
                if(cell<Count-W)Visit(cell+W,cell);
            }
            return link;
        }
        public Vector2 Route(Vector2 a,Vector2 goal){
            if(Clear(a,goal))return goal;
            int start=Index(a);
            if(solid[start]!=null){
                var away=a-solid[start].position;
                return a+(away.sqrMagnitude<.00001f?(goal-a).normalized:away.normalized)*Size;
            }
            var link=Field(Index(goal));
            if(link[start]<0)return a;
            if(link[start]==start)return goal;
            Vector2 result=Center(start);
            for(int i=0,cell=start;i<10&&link[cell]!=cell;i++){
                cell=link[cell];
                Vector2 candidate=Center(cell);
                if(!Clear(a,candidate))break;
                result=candidate;
            }
            return result;
        }
    }

    readonly BuildingRoutes buildingRoutes=new BuildingRoutes();
    Vector2 GroundWaypoint(Unit u,Vector2 goal)=>Flying(u)?goal:buildingRoutes.Route(u.position,goal);
}
}
