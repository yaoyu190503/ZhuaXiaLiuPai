using Paws.Core;
using Paws.Party;
using Paws.Shared;
using Paws.World;
using UnityEngine;

namespace Paws.Games.Lastbell
{
    sealed class BellStand
    {
        const float Size=1.35f, W=Size*Felt21.CardW+.032f, H=Size*Felt21.CardH+.032f;
        readonly Transform card, button;
        readonly CardSheet sheet;
        readonly BellRing order;
        readonly AudioSource sound;
        readonly AudioClip chime;
        float flip=1, ring=1;

        public BellStand(Transform table, float yaw, CardSheet cards)
        {
            sheet=cards;
            var baseNode=Prim.Node("Lastbell",table,Vector3.up*SeatMetrics.TableTop,Quaternion.Euler(0,yaw,0));
            var wood=PawsMat.Lit("#632F23",.3f);
            var brass=PawsMat.Lit("#E5AA48",.55f);
            var dark=PawsMat.Lit("#30212A",.23f);
            var rack=Prim.Node("Stand",baseNode,new Vector3(0,.184f,.02f),Quaternion.Euler(-64,0,0));
            Shapes.Put("Frame",rack,Shapes.Block(W,.021f,H,.014f,.004f),wood,Vector3.down*.025f);
            Shapes.Put("Brass",rack,Shapes.Block(W-.011f,.002f,H-.011f,.011f,.0006f),brass,Vector3.down*.0039f);
            Shapes.Put("Lining",rack,Shapes.Block(W-.018f,.002f,H-.018f,.008f,.0006f),dark,Vector3.down*.0019f);
            Shapes.Put("Lip",rack,Shapes.Block(W,.037f,.012f,.004f,.001f),wood,new Vector3(0,-.015f,-H/2+.004f));
            Shapes.Put("Edge",rack,Shapes.Block(W-.009f,.002f,.004f,.001f,.0005f),brass,new Vector3(0,.022f,-H/2+.004f));
            Shapes.Put("Plinth",baseNode,Shapes.Block(.207f,.015f,.16f,.028f,.004f),wood);
            Shapes.Put("Foot",baseNode,Shapes.Block(.198f,.004f,.152f,.026f,.001f),brass,Vector3.up*.015f);
            for (int i=-1;i<=1;i+=2)
                Prim.Limb("Support",baseNode,new Vector3(i*.062f,.017f,.03f),new Vector3(i*.055f,.193f,.049f),.011f,dark);
            card=PokerLook.Make(Poker.Hidden,rack,sheet);
            card.localScale=Vector3.one*Size;
            Place();

            var bell=Prim.Node("HotelBell",baseNode,new Vector3(.170f,0,-.092f));
            bell.localScale=Vector3.one*1.45f;
            Shapes.Put("Base",bell,Shapes.Turned("BellBase",40,true,true,new Vector3(.04f,0),
                new Vector3(.046f,0,.003f),new Vector3(.046f,.007f,.003f),new Vector3(.036f,.011f,.003f),new Vector3(.03f,.011f)),dark);
            Shapes.Put("Dome",bell,Shapes.Turned("BellDome",40,true,true,new Vector3(.034f,0),
                new Vector3(.039f,0,.002f),new Vector3(.039f,.004f,.002f),new Vector3(.033f,.026f,.018f),
                new Vector3(.010f,.032f,.006f),new Vector3(.004f,.032f)),brass,Vector3.up*.013f);
            button=Shapes.Put("Button",bell,Shapes.Turned("BellButton",20,false,true,new Vector3(.0035f,0),
                new Vector3(.0035f,.006f),new Vector3(.0085f,.007f,.002f),new Vector3(.0085f,.011f,.003f),
                new Vector3(.002f,.012f)),PawsMat.Lit("#FFE4B1"),Vector3.up*.044f);
            sound=bell.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake=false;
            chime=Resources.Load<AudioClip>("Paws/TableBell");
            order=new BellRing(baseNode);
        }

        /// <summary>现在接什么颜色、往哪边轮。</summary>
        public void Point(Color colour,int way) => order.Set(colour,way);

        public void Set(int c,bool animate)
        {
            PokerLook.Show(card,c,sheet);
            // 牌斜立着，吊灯照不满，提亮一点才和手里的牌一样清楚
            var lit=new MaterialPropertyBlock();
            lit.SetColor("_BaseColor",new Color(1.45f,1.42f,1.36f));
            card.GetComponent<MeshRenderer>().SetPropertyBlock(lit,0);
            flip=animate ? 0 : 1;
            Place();
        }
        public void Ding()
        {
            ring=0;
            if (Application.isPlaying && chime!=null) sound.PlayOneShot(chime,.7f*GameSettings.Current.Volume);
        }
        void Place()
        {
            float angle=180*(1-Mathf.SmoothStep(0,1,flip));
            float lift=.51f*W*Mathf.Sin(angle*Mathf.Deg2Rad);
            card.localPosition=Vector3.up*(.0025f+lift);
            card.localRotation=Quaternion.AngleAxis(angle,Vector3.forward);
        }
        public void Step(float dt)
        {
            order.Step(dt);
            if (flip<1) { flip=Mathf.Min(1,flip+dt/.28f); Place(); }
            if (ring>=1) return;
            ring=Mathf.Min(1,ring+dt/.32f);
            button.localPosition=Vector3.up*(.044f-.005f*Mathf.Sin(ring*Mathf.PI));
        }
    }
}
