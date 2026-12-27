using System.Linq;
using Paws.Core;
using Paws.Flow;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Paws.Games.Lastbell
{
    public sealed partial class LastbellRoom
    {
        static readonly Color[] Colours={
            new Color32(31,88,176,255), new Color32(198,50,26,255),
            new Color32(30,138,84,255), new Color32(116,55,159,255)
        };
        RectTransform picker;
        Shape family;
        Text direction, suitName, effect, prompt;
        int choosing=-1, preview=-1;
        string original;
        public bool Choosing => choosing>=0;

        static string Family(int index) => index==0 ? Lang.T("蓝 · 爪印") :
            index==1 ? Lang.T("红 · 铜铃") : index==2 ? Lang.T("绿 · 茶杯") : Lang.T("紫 · 钥匙");

        string Explain(int c)
        {
            switch(LastbellTable.Type(c))
            {
                case Trick.Reverse: return t.Seats.Count(s=>s.Live)==2 ? Lang.T("双人反转，再出一张") : Lang.T("反转方向");
                case Trick.Skip: return Lang.T("跳过下家");
                case Trick.Two: return Lang.T("下家 +2 并停一手");
                case Trick.Service: return Lang.T("其他人各 +1");
                case Trick.Change: return Lang.T("彩盘换色");
                case Trick.Rush: return t.Seats.Count(s=>s.Live)==2 ? Lang.T("加急单 · 对手 +4") : Lang.T("加急单 · 下两家各 +2");
                default: return Lang.F("点数 {0}",LastbellTable.Number(c));
            }
        }

        void BuildTricks()
        {
            var strip=Panel(0,-81,588,46,1,"BellOrder");
            direction=Ui.Label(strip,"",1,0,180,45,19,FlowStyle.Cream,TextAnchor.MiddleCenter);
            family=Ui.Rect(strip,182,4,162,38,Colours[0],0,6);
            suitName=Ui.Label(strip,"",182,0,162,45,19,FlowStyle.Cream,TextAnchor.MiddleCenter);
            effect=Ui.Label(strip,"",345,0,240,45,19,FlowStyle.LampLight,TextAnchor.MiddleCenter);

            picker=Panel(0,0,810,151,.5f,"BellColour");
            prompt=Ui.Label(picker,"",20,7,580,55,23,FlowStyle.LampLight,TextAnchor.MiddleLeft);
            Ui.Button(picker,"C   "+Lang.T("取消"),609,10,183,47,Look.Night,CancelChoice,20);
            for (int i=0;i<4;i++)
            {
                int index=i;
                var b=Ui.Button(picker,null,11+i*198,66,192,71,Look.Night,
                    ()=>SendColour(index),20,"BellSuit"+i);
                Ui.Rect(b.Body,6,6,180,59,Colours[i],0,6,"Colour");
                KeyCap(b.Body,(i+1).ToString(),14,20,32);
                Ui.Label(b.Body,Family(i),52,6,132,59,20,FlowStyle.Cream,TextAnchor.MiddleCenter);
            }
            picker.gameObject.SetActive(false);
        }

        /// <summary>键盘上的一个键：奶白方块，下面一道厚边。和牌上的圆灯数字分得开。</summary>
        static void KeyCap(Transform on,string key,float x,float y,float size)
        {
            Ui.Rect(on,x,y,size,size,new Color(.62f,.55f,.45f),0,6,"KeySide");
            var top=Ui.Rect(on,x+1.5f,y,size-3,size-5,FlowStyle.Cream,0,5,"KeyTop");
            Ui.Label(top.transform,key,0,0,size-3,size-5,(int)(size*.62f),FlowStyle.Ink,TextAnchor.MiddleCenter);
        }

        void UpdateTricks()
        {
            stand.Point(Colours[t.Active],t.Direction);
            direction.text=t.Direction>0 ? Lang.T("顺时针") : Lang.T("逆时针");
            family.Paint(Colours[t.Active],FlowStyle.Ink);
            suitName.text=Family(t.Active);
            effect.text=Explain(t.Top);
        }

        void Preview(int c)
        {
            if (preview==c || !MyTurn || Choosing) return;
            preview=c;
            string text=c<0 ? original : LastbellTable.Wild(c) ? Explain(c) :
                Family(LastbellTable.Colour(c))+"    "+Explain(c);
            Bar.Set(text,true);
        }

        void AskColour(int c)
        {
            choosing=c;
            prompt.text=Explain(c);
            preview=-1;
            Bar.Set(Lang.T("选下一张的颜色"),true);
            foreach(var slot in slots) slot.gameObject.SetActive(false);
            back.gameObject.SetActive(false);
            next.gameObject.SetActive(false);
            picker.gameObject.SetActive(true);
        }

        void CancelChoice()
        {
            if (!Choosing) return;
            choosing=-1;
            if (MyTurn)
            {
                Bar.Set(original,true);
                for(int i=0;i<visible;i++) slots[i].gameObject.SetActive(t.Fits(keys[i]));
                back.gameObject.SetActive(page>0);
                next.gameObject.SetActive((page+1)*PerPage<hand.Count);
            }
            picker.gameObject.SetActive(false);
        }
        void SendColour(int suit)
        {
            if (!Choosing || !CanInput || !MyTurn) return;
            int n=LastbellTable.Paint(choosing,suit);
            CancelChoice();
            Setup.Do(LastbellGame.Play,n);
        }
        void HandleColour(Keyboard k)
        {
            if (k.cKey.wasPressedThisFrame) { CancelChoice(); return; }
            for(int i=0;i<4;i++)
                if (k[Key.Digit1+i].wasPressedThisFrame || k[Key.Numpad1+i].wasPressedThisFrame)
                { SendColour(i); return; }
        }
    }
}
