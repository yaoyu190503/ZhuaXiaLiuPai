using System.Collections.Generic;
using System.Linq;
using Paws.Core;
using Paws.Party;
using Paws.Flow;
using Paws.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Paws.Games.Lastbell
{
    public sealed class LastbellMaker : IPartyMaker
    {
        public string Id => "lastbell";
        public IPartyRoom Build(PartySetup s) => new LastbellRoom(s);
    }

    public sealed partial class LastbellRoom : PartyRoom
    {
        const int PerPage=9;
        readonly Dictionary<int,LastbellSmoke> smoke=new Dictionary<int,LastbellSmoke>();
        readonly BellStand stand;
        readonly Text round, amount, balance, remaining;
        readonly PawsButton[] slots=new PawsButton[PerPage];
        readonly Transform fan;
        readonly MaterialPropertyBlock shade=new MaterialPropertyBlock();
        static readonly int Tint=Shader.PropertyToID("_BaseColor");
        int visible;
        readonly PawsButton action, next, back, smokeButton;
        readonly RectTransform barArea;
        readonly int[] keys=new int[PerPage];
        readonly List<int> hand=new List<int>();
        static readonly Color Ink=new Color(.074f,.065f,.104f,.95f);
        LastbellTable t;
        Seat mine;
        int page, special;
        bool align;
        bool MyTurn => t.Phase==Phase.Play && t.Actor==Me.Peer;

        RectTransform Panel(float x,float y,float w,float h,float anchor,string name)
        {
            var r=Ui.Rect(Screen,0,0,w,h,Ink,0,12,name).rectTransform;
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,anchor);
            r.anchoredPosition=new Vector2(x,y);
            return r;
        }

        public LastbellRoom(PartySetup setup) : base(setup)
        {
            stand=new BellStand(Table.Root,Yaw(Me.Peer),Cards);
            foreach(var p in setup.People)
            {
                var body=Body(p.Peer);
                var puff=body.Rig.Root.gameObject.AddComponent<LastbellSmoke>();
                puff.Init(body);
                smoke[p.Peer]=puff;
            }
            var top=Panel(0,-15,588,64,1,"LastbellHeader");
            Ui.Rect(top,7,6,210,52,FlowStyle.BrickDeep,0,9);
            Ui.Label(top,Lang.T("最后一铃"),8,4,208,55,26,FlowStyle.Cream,TextAnchor.MiddleCenter);
            round=Ui.Label(top,"",222,5,170,54,24,FlowStyle.Cream,TextAnchor.MiddleCenter);
            amount=Ui.Label(top,"",393,5,185,54,24,FlowStyle.LampLight,TextAnchor.MiddleCenter);

            var stats=Panel(-662,19,238,98,0,"LastbellPurse");
            balance=Ui.Label(stats,"",14,6,210,43,23,FlowStyle.LampLight);
            remaining=Ui.Label(stats,"",14,49,210,40,22,FlowStyle.Cream);
            var side=Panel(670,19,212,68,0,"LastbellSmoke");
            barArea=(RectTransform)Screen.Find("PartyBar");
            smokeButton=Ui.Button(side,"Q    "+Lang.T("抽烟"),6,5,200,58,Look.Night,Puff,22,"LastbellQ");
            var hot=Panel(670,104,212,76,0,"LastbellAction");
            action=Ui.Button(hot," ",5,5,202,66,Look.Lamp,Special,23,"LastbellSpecial");
            hot.gameObject.SetActive(false);

            fan=Body(Me.Peer).Rig.Root.Find("Hand");
            var row=Ui.Box(Screen,"Cards",0,0,0,0);
            row.anchorMin=row.anchorMax=new Vector2(.5f,0);
            row.anchoredPosition=Vector2.zero;
            back=Ui.Button(row,Lang.T("A 上一页"),-508,-57,149,48,Look.Cream,()=>Page(-1),19);
            next=Ui.Button(row,Lang.T("D 下一页"),359,-57,149,48,Look.Cream,()=>Page(1),19);
            for (int i=0;i<PerPage;i++)
            {
                int slot=i;
                var b=slots[i]=Ui.Button(Screen,null,0,0,38,38,Look.Night,()=>Choose(slot),20,"LastbellCard"+(i+1));
                KeyCap(b.Body,(i+1).ToString(),5,5,28);
                b.gameObject.SetActive(false);
            }
            BuildTricks();
        }

        bool CanInput => !InputBlocked && Now?.Stage==PartyStage.Play && t.Phase!=Phase.End;
        void Puff()
        {
            if (CanInput && !smoke[Me.Peer].Busy) Setup.Do(LastbellGame.Smoke,0);
        }
        void Special()
        {
            if (CanInput && special!=0) Setup.Do(special,0);
        }
        void Choose(int slot)
        {
            int c=keys[slot];
            if (Choosing || !CanInput || !MyTurn || !t.Fits(c) || !mine.Cards.Contains(c)) return;
            if (LastbellTable.Wild(c)) AskColour(c);
            else Setup.Do(LastbellGame.Play,c);
        }
        void Page(int delta)
        {
            if (Choosing || !CanInput || page+delta<0 || (page+delta)*PerPage>=hand.Count) return;
            page+=delta;
            Layout();
        }

        void Layout()
        {
            visible=Mathf.Min(PerPage,hand.Count-page*PerPage);
            back.gameObject.SetActive(page>0);
            next.gameObject.SetActive((page+1)*PerPage<hand.Count);
            Hold(Me.Peer,hand.Skip(page*PerPage).Take(visible).ToArray());
            for (int i=0;i<PerPage;i++)
            {
                int c=keys[i]=i<visible ? hand[page*PerPage+i] : -1;
                bool playable=MyTurn && t.Fits(c);
                slots[i].gameObject.SetActive(playable);
                if (i>=visible) continue;
                var card=fan.GetChild(i);
                // 每张牌沿扇面径向抬起，露出左上角的数字与花纹。
                float angle=(i-(visible-1)*.5f)*Mathf.Min(.18f,1.12f/Mathf.Max(1,visible-1));
                var up=new Vector3(Mathf.Sin(angle),Mathf.Cos(angle),0);
                card.localScale=Vector3.one*.76f;
                card.localRotation=Quaternion.LookRotation(up,Vector3.back);
                card.localPosition=up*(playable ? .24f : .217f)-Vector3.up*.249f-Vector3.forward*i*.0022f;
                shade.SetColor(Tint,MyTurn && !playable ? new Color(.59f,.59f,.59f,1) : Color.white);
                card.GetComponent<MeshRenderer>().SetPropertyBlock(shade,0);
            }
        }

        // 用与实际牌面同一平面做点击检测。最靠近玩家的牌先判断，压住的部分不能误点。
        void Aim()
        {
            if (t==null || !MyTurn) return;
            var cam=Eyes.Camera;
            for (int i=0;i<visible;i++)
            {
                if (!slots[i].gameObject.activeSelf) continue;
                var card=fan.GetChild(i);
                var cap=(RectTransform)slots[i].transform;
                var point=cam.WorldToViewportPoint(card.TransformPoint(new Vector3(-.036f,0,.098f)));
                cap.anchorMin=cap.anchorMax=new Vector2(point.x,point.y);
                cap.anchoredPosition=Vector2.zero;
            }
            var m=Mouse.current;
            if (!CanInput || Choosing || m==null) return;
            Vector2 cursor=m.position.ReadValue();
            for(int i=0;i<visible;i++)
                if (Over(slots[i])) { Preview(keys[i]); return; }
            if (barArea!=null && RectTransformUtility.RectangleContainsScreenPoint(barArea,cursor,cam) ||
                Over(action) || Over(back) || Over(next) || Over(smokeButton)) { Preview(-1); return; }
            bool Over(PawsButton b) => b.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform,cursor,cam);
            var ray=cam.ScreenPointToRay(cursor);
            for (int i=visible-1;i>=0;i--)
            {
                var card=fan.GetChild(i);
                var plane=new Plane(card.up,card.position);
                if (!plane.Raycast(ray,out float depth)) continue;
                var hit=card.InverseTransformPoint(ray.GetPoint(depth));
                if (Mathf.Abs(hit.x)>Felt21.CardW*.5f || Mathf.Abs(hit.z)>Felt21.CardH*.5f) continue;
                Preview(keys[i]);
                if (m.leftButton.wasPressedThisFrame) Choose(i);
                return;
            }
            Preview(-1);
        }

        bool Far(int id) => Mathf.Abs(Mathf.DeltaAngle(Yaw(id),Yaw(Me.Peer)))>=110;
        protected override void Draw(PartyState was)
        {
            var old=was?.Table as LastbellTable;
            t=(LastbellTable)Now.Table;
            mine=t.Of(Me.Peer);
            bool playing=t.Phase<Phase.Result;
            bool ringing=t.Phase==Phase.Ring || t.Phase==Phase.Catch;
            bool newRound=old==null || old.Round!=t.Round;
            bool played=!newRound && old.Moves!=t.Moves && old.Actor>=0 &&
                old.Of(old.Actor).Cards.Count>t.Of(old.Actor).Cards.Count;
            if (newRound || played || old.Top!=t.Top) stand.Set(t.Top,old!=null);
            if (played)
            {
                Gesture(old.Actor,PartyGesture.Push);
                Play(PartySound.CardDown);
            }
            if (old?.Phase==Phase.Ring && t.Phase==Phase.Play && t.Of(old.Actor).Live)
            {
                stand.Ding();
                Gesture(old.Actor,PartyGesture.Tap);
            }
            Turn(t.Actor);
            align=true;
            round.text=Lang.F("第 {0} / 3 轮",t.Round);
            amount.text=playing ? Lang.F("桌上 {0}",Chips.Say(t.Pot)) : Lang.F("本轮 {0}",Chips.Net(mine.Net));
            balance.text=Lang.F("余额 {0}",Chips.Say(Now.Purses.First(p=>p.Peer==Me.Peer).Chips));
            remaining.text=mine.Live ? Lang.F("剩 {0} 张",mine.Cards.Count) : Lang.T("本轮观战");
            foreach (var s in t.Seats)
            {
                int id=s.Peer;
                if (s.Smokes!=(old?.Of(id)?.Smokes ?? 0)) smoke[id].StartPuff();
                int count=playing && s.Live ? Mathf.Min(s.Cards.Count,12) : 0;
                if (id!=Me.Peer && Body(id).Held.Count!=count) Hold(id,Enumerable.Repeat(Poker.Hidden,count).ToArray());
                if (s.Bet>0) On.Chips("pay"+id,s.Bet,Front(id,.148f,.14f),Front(id,.148f,-.09f));
                if (id==Me.Peer || !s.Live) continue;
                string label=playing ? Lang.F("剩 {0} 张",s.Cards.Count) : Chips.Net(s.Net);
                Tag("left"+id,label,Far(id)?Front(id,0,-.215f,.202f):Front(id,0,-.065f,.143f),
                    id==t.Actor ? TagLook.Active : s.Net>0 ? TagLook.Win : TagLook.Money,.83f);
            }
            if (t.Phase==Phase.Result && t.Winner>=0)
            {
                On.ChipsTo=Front(t.Seats[t.Winner].Peer,0,-.09f);
                if (old?.Phase!=Phase.Result && mine.Net>0) Play(PartySound.Win);
            }
            if (newRound || old.Phase!=t.Phase || old.Moves!=t.Moves || old.Actor!=t.Actor)
            {
                CancelChoice();
                page=0;
                hand.Clear();
                if (playing && mine.Live) hand.AddRange(mine.Cards.OrderByDescending(c=>t.Fits(c)));
                Layout();
            }
            special=0;
            string status;
            if (t.Phase==Phase.End) status=Lang.T("牌局结束");
            else if (t.Phase==Phase.Result) status=Lang.F("{0} 赢下本轮",Name(t.Seats[t.Winner].Peer));
            else if (!mine.Live) status=Lang.T("本轮观战");
            else if (t.Phase==Phase.Deal) status=Lang.T("发牌中");
            else if (t.Phase==Phase.Ring)
            {
                status=t.Actor==Me.Peer ? Lang.T("只剩一张，快敲铃！") : Lang.F("{0} 只剩一张",Name(t.Actor));
                if (t.Actor==Me.Peer) special=LastbellGame.Ring;
            }
            else if (t.Phase==Phase.Catch)
            {
                status=t.Actor==Me.Peer ? Lang.T("你漏敲了，小心被抓！") : Lang.F("{0} 没敲铃！",Name(t.Actor));
                if (t.Actor!=Me.Peer) special=LastbellGame.Catch;
            }
            else if (!MyTurn) status=Lang.F("等待 {0} 接牌",Name(t.Actor));
            else if (mine.Cards.Any(t.Fits)) status=Lang.T("亮起的牌可以接");
            else { status=Lang.T("没牌能接，摸一张"); special=LastbellGame.Draw; }
            action.transform.parent.gameObject.SetActive(special!=0);
            if (special!=0) action.Label.text=special==LastbellGame.Ring ? "F    "+Lang.T("敲铃") :
                special==LastbellGame.Catch ? "R    "+Lang.T("抓漏铃") : "E    "+Lang.T("摸牌");
            original=status;
            preview=-1;
            UpdateTricks();
            Bar.Set(Choosing ? Lang.T("选下一张的颜色") : status,MyTurn || ringing);
        }

        public override void Step(float dt)
        {
            if (align)
            {
                align=false;
                foreach(var s in t.Seats)
                {
                    if (s.Peer==Me.Peer) continue;
                    string key="purse"+s.Peer;
                    var text=Tags.Say(key);
                    if (text!=null) Tag(key,text,Far(s.Peer)?Front(s.Peer,0,-.215f,.27f):
                        Front(s.Peer,0,-.065f,.201f),TagLook.Plain,.79f);
                }
            }
            base.Step(dt);
            stand.Step(dt);
            Aim();
            foreach (var puff in smoke.Values) puff.Step(dt);
            var k=Keyboard.current;
            if (k==null || !CanInput) return;
            if (k.qKey.wasPressedThisFrame) Puff();
            if (Choosing) { HandleColour(k); return; }
            if (k.aKey.wasPressedThisFrame) Page(-1);
            if (k.dKey.wasPressedThisFrame) Page(1);
            if (special==LastbellGame.Draw && k.eKey.wasPressedThisFrame ||
                special==LastbellGame.Ring && k.fKey.wasPressedThisFrame ||
                special==LastbellGame.Catch && k.rKey.wasPressedThisFrame) { Special(); return; }
            if (!MyTurn) return;
            for(int i=0;i<PerPage;i++)
                if (k[Key.Digit1+i].wasPressedThisFrame || k[Key.Numpad1+i].wasPressedThisFrame)
                { Choose(i); return; }
        }
    }
}
